using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// One record from a perf buffer: the CPU it was written on, the <typeparamref name="T"/> at its start, and the bytes after it, such as the packet bytes
/// <c>bpf_skb_output</c> appends. The kernel pads a record to a multiple of 8 bytes less 4, so <paramref name="rest"/> can end in up to 7 bytes that no
/// program wrote; a program that appends data of varying length says how long it is in the event. Valid only during the call.
/// </summary>
public delegate void PerfBufferHandler<T>(int cpu, scoped ref readonly T record, ReadOnlySpan<byte> rest) where T : unmanaged;

/// <summary>
/// The consumer of a perf event array that programs write to with <c>bpf_perf_event_output</c> (4.4): one buffer for each CPU. A program that writes faster
/// than this reads loses records, which <see cref="LostCount"/> counts. Records of different CPUs come in no particular order. From
/// <see cref="ObjectFile.BpfObjectMap.AsPerfBuffer{TEvent}"/>; one consumer at a time.
/// </summary>
public sealed unsafe class BpfPerfBuffer<TEvent> : IDisposable where TEvent : unmanaged
{
    // struct perf_event_mmap_page: data_head and data_tail; the data starts a page in.
    private const int DataHead = 1024, DataTail = 1032;
    private const uint RecordLost = 2, RecordSample = 9;
    private const int HeaderSize = 8;
    private const ulong WakeupToken = ulong.MaxValue;

    private sealed class Ring
    {
        public required PerfEventHandle Event;
        public required int Cpu;
        public byte* Page;
    }

    private readonly BpfMapHandle _map;
    private readonly List<Ring> _rings = [];
    private readonly nuint _pageSize, _dataSize;
    private readonly Epoll _epoll;
    private readonly int _eventFd;
    private byte[] _wrapped = [];
    private long _lost;
    private int _consuming;
    private bool _disposed;

    /// <summary>How many records the kernel dropped because a buffer was full, as far as it has said.</summary>
    public long LostCount => Interlocked.Read(ref _lost);

    internal static BpfPerfBuffer<TEvent> Open(BpfMapHandle map, uint maxEntries, int pagesPerCpu)
    {
        if (pagesPerCpu <= 0 || (pagesPerCpu & (pagesPerCpu - 1)) != 0)
            throw new ArgumentException($"A perf buffer is a power of two of pages; got {pagesPerCpu}.", nameof(pagesPerCpu));
        return new BpfPerfBuffer<TEvent>(map, maxEntries, pagesPerCpu);
    }

    private BpfPerfBuffer(BpfMapHandle map, uint maxEntries, int pagesPerCpu)
    {
        _map = map;
        _pageSize = (nuint)Environment.SystemPageSize;
        _dataSize = (nuint)pagesPerCpu * _pageSize;
        _eventFd = Libc.EventFd();
        _epoll = new Epoll();
        try
        {
            _epoll.Add(_eventFd, WakeupToken);
            foreach (var cpu in PerfEvent.OnlineCpus())
            {
                if ((uint)cpu >= maxEntries)
                    continue;
                var ring = new Ring { Event = PerfEvent.OpenOutput(cpu), Cpu = cpu };
                _rings.Add(ring);
                ring.Page = (byte*)Libc.Mmap(_pageSize + _dataSize, Libc.PROT_READ | Libc.PROT_WRITE, ring.Event.Fd, offset: 0);
                var result = PerfEvent.TryIoctl(ring.Event, PerfEvent.PERF_EVENT_IOC_ENABLE, 0);
                if (result < 0)
                    throw BpfSyscall.TranslateError(-result, "PERF_EVENT_IOC_ENABLE");
                _epoll.Add(ring.Event.Fd, (ulong)(_rings.Count - 1));

                uint key = (uint)cpu;
                int fd = ring.Event.Fd;
                BpfSyscall.UpdateElem(map, &key, &fd, MapUpdateFlags.Any);
            }
        }
        catch
        {
            ReleaseNative();
            throw;
        }
    }

    /// <summary>Waits up to <paramref name="timeout"/> for records, hands those there are to <paramref name="handler"/>, and says how many they were.</summary>
    public int Poll(PerfBufferHandler<TEvent> handler, TimeSpan timeout)
    {
        Enter();
        try
        {
            var count = Drain(handler, CancellationToken.None);
            if (count > 0)
                return count;
            Wait((int)timeout.TotalMilliseconds);
            return Drain(handler, CancellationToken.None);
        }
        finally
        {
            Volatile.Write(ref _consuming, 0);
        }
    }

    /// <summary>Consumes records on the calling thread until the token is cancelled.</summary>
    public void Consume(PerfBufferHandler<TEvent> handler, CancellationToken ct)
    {
        Enter();
        try
        {
            using var registration = ct.Register(SignalWakeup);
            while (!ct.IsCancellationRequested)
            {
                Drain(handler, ct);
                if (ct.IsCancellationRequested)
                    break;
                Wait(-1);
            }
        }
        finally
        {
            Volatile.Write(ref _consuming, 0);
        }
    }

    /// <summary>
    /// The events (not what follows them in their records) as an async stream, read on a thread of its own until the token is cancelled or the enumerator
    /// is disposed.
    /// </summary>
    public async IAsyncEnumerable<TEvent> ReadAllAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var channel = Channel.CreateUnbounded<TEvent>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var thread = new Thread(() =>
        {
            try
            {
                Consume((int _, scoped ref readonly TEvent e, ReadOnlySpan<byte> _) => channel.Writer.TryWrite(e), linked.Token);
                channel.Writer.TryComplete();
            }
            catch (Exception ex)
            {
                channel.Writer.TryComplete(ex);
            }
        })
        { IsBackground = true, Name = "nbpf-perfbuf-consumer" };
        thread.Start();

        try
        {
            while (await channel.Reader.WaitToReadAsync(CancellationToken.None).ConfigureAwait(false))
            {
                while (channel.Reader.TryRead(out var e))
                    yield return e;
            }
        }
        finally
        {
            linked.Cancel();
            thread.Join();
        }
    }

    private void Enter()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Interlocked.Exchange(ref _consuming, 1) != 0)
            throw new InvalidOperationException("BpfPerfBuffer supports one concurrent consumer.");
    }

    private int Drain(PerfBufferHandler<TEvent> handler, CancellationToken ct)
    {
        var count = 0;
        foreach (var ring in _rings)
        {
            var data = ring.Page + _pageSize;
            var head = Volatile.Read(ref *(ulong*)(ring.Page + DataHead));
            var tail = *(ulong*)(ring.Page + DataTail);
            while (tail < head && !ct.IsCancellationRequested)
            {
                // Records are 8-byte aligned, so a header never wraps; the rest of one can.
                var at = (nuint)tail & (_dataSize - 1);
                var type = *(uint*)(data + at);
                var size = *(ushort*)(data + at + 6);
                ReadOnlySpan<byte> record;
                if (at + size <= _dataSize)
                {
                    record = new ReadOnlySpan<byte>(data + at, size);
                }
                else
                {
                    if (_wrapped.Length < size)
                        _wrapped = new byte[ushort.MaxValue];
                    var first = (int)(_dataSize - at);
                    new ReadOnlySpan<byte>(data + at, first).CopyTo(_wrapped);
                    new ReadOnlySpan<byte>(data, size - first).CopyTo(_wrapped.AsSpan(first));
                    record = _wrapped.AsSpan(0, size);
                }

                if (type == RecordSample)
                {
                    // struct { header; u32 size; char data[size]; }
                    var length = (int)Unsafe.ReadUnaligned<uint>(in record[HeaderSize]);
                    var raw = record.Slice(HeaderSize + sizeof(uint), length);
                    if (length < sizeof(TEvent))
                        throw new InvalidOperationException(
                            $"A perf buffer record has {length} bytes and {typeof(TEvent).Name} is {sizeof(TEvent)}: the program and the host disagree on the event type.");
                    var sample = Unsafe.ReadUnaligned<TEvent>(in raw[0]);
                    handler(ring.Cpu, in sample, raw[sizeof(TEvent)..]);
                    count++;
                }
                else if (type == RecordLost)
                {
                    // struct { header; u64 id; u64 lost; }
                    Interlocked.Add(ref _lost, (long)Unsafe.ReadUnaligned<ulong>(in record[HeaderSize + sizeof(ulong)]));
                }

                tail += size;
                Volatile.Write(ref *(ulong*)(ring.Page + DataTail), tail); // the space is the kernel's again
            }
        }

        return count;
    }

    private void Wait(int timeoutMs)
    {
        Span<ulong> tokens = stackalloc ulong[8];
        var ready = _epoll.Wait(tokens, timeoutMs);
        for (var i = 0; i < ready; i++)
        {
            if (tokens[i] != WakeupToken)
                continue;
            ulong counter;
            Libc.read(_eventFd, &counter, sizeof(ulong));
        }
    }

    private void SignalWakeup()
    {
        ulong one = 1;
        Libc.write(_eventFd, &one, sizeof(ulong));
    }

    private void ReleaseNative()
    {
        foreach (var ring in _rings)
        {
            if (!_map.IsClosed)
            {
                uint key = (uint)ring.Cpu;
                BpfSyscall.DeleteElem(_map, &key);
            }
            if (ring.Page != null)
                Libc.Munmap(ring.Page, _pageSize + _dataSize);
            ring.Event.Dispose();
        }

        _rings.Clear();
        _epoll.Dispose();
        Libc.close(_eventFd);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseNative();
    }
}
