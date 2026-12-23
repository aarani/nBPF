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
/// <see cref="ObjectFile.BpfObjectMap.AsPerfBuffer{TEvent}"/>, and the caller's to dispose; one consumer at a time.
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
    // _gate guards the three fields below it; Drain only reads _disposed.
    private readonly object _gate = new();
    private Thread? _consumer;
    private volatile bool _disposed;
    private bool _released;
    private readonly Action? _onReleased;

    /// <summary>How many records the kernel dropped because a buffer was full, as far as it has said.</summary>
    public long LostCount => Interlocked.Read(ref _lost);

    // onReleased is called once, when the buffers are out of the map and unmapped.
    internal static BpfPerfBuffer<TEvent> Open(BpfMapHandle map, uint maxEntries, int pagesPerCpu, Action? onReleased = null)
    {
        if (pagesPerCpu <= 0 || (pagesPerCpu & (pagesPerCpu - 1)) != 0)
            throw new ArgumentException($"A perf buffer is a power of two of pages; got {pagesPerCpu}.", nameof(pagesPerCpu));
        return new BpfPerfBuffer<TEvent>(map, maxEntries, pagesPerCpu, onReleased);
    }

    private BpfPerfBuffer(BpfMapHandle map, uint maxEntries, int pagesPerCpu, Action? onReleased)
    {
        _onReleased = onReleased;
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

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for records, hands those there are to <paramref name="handler"/>, and says how many they were.
    /// <see cref="Dispose"/> ends the wait. A record whose handler throws is consumed all the same.
    /// </summary>
    public int Poll(PerfBufferHandler<TEvent> handler, TimeSpan timeout)
    {
        Enter();
        try
        {
            var count = Drain(handler, CancellationToken.None);
            if (count > 0 || _disposed)
                return count;
            Wait((int)timeout.TotalMilliseconds);
            return Drain(handler, CancellationToken.None);
        }
        finally
        {
            Leave();
        }
    }

    /// <summary>
    /// Consumes records on the calling thread until the token is cancelled or the buffer is disposed. A record whose handler throws is consumed all the
    /// same: the exception comes out of here, and the next call goes on with the record after it.
    /// </summary>
    public void Consume(PerfBufferHandler<TEvent> handler, CancellationToken ct)
    {
        Enter();
        try
        {
            using var registration = ct.Register(SignalWakeup);
            while (!ct.IsCancellationRequested && !_disposed)
            {
                Drain(handler, ct);
                if (ct.IsCancellationRequested || _disposed)
                    break;
                Wait(-1);
            }
        }
        finally
        {
            Leave();
        }
    }

    /// <summary>
    /// The events (not what follows them in their records) as an async stream, read on a thread of its own until the token is cancelled, or the enumerator
    /// or the buffer is disposed.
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
            catch (ObjectDisposedException) when (_disposed)
            {
                channel.Writer.TryComplete(); // disposed before this thread got going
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
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_consumer is not null)
                throw new InvalidOperationException("BpfPerfBuffer supports one concurrent consumer.");
            _consumer = Thread.CurrentThread;
        }
    }

    private void Leave()
    {
        lock (_gate)
        {
            _consumer = null;
            if (_disposed) Release(); // Dispose left it to us
        }
    }

    private int Drain(PerfBufferHandler<TEvent> handler, CancellationToken ct)
    {
        var count = 0;
        foreach (var ring in _rings)
        {
            var data = ring.Page + _pageSize;
            var head = Volatile.Read(ref *(ulong*)(ring.Page + DataHead));
            var tail = *(ulong*)(ring.Page + DataTail);
            while (tail < head && !ct.IsCancellationRequested && !_disposed)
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

                try
                {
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
                }
                finally
                {
                    // Consumed even when the handler throws: the next call would otherwise get the same record, for good.
                    tail += size;
                    Volatile.Write(ref *(ulong*)(ring.Page + DataTail), tail); // the space is the kernel's again
                }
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

    /// <summary>
    /// Stops the consumer, waits for it to leave, then takes the buffers out of the map and unmaps them. Called from the
    /// handler, it returns at once and they are released when <see cref="Poll"/> or <see cref="Consume"/> returns. The
    /// handler must not wait on a thread that is in this method.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_consumer is null) Release();
                else SignalWakeup();
            }
            while (!_released && _consumer != Thread.CurrentThread)
                Monitor.Wait(_gate);
        }
    }

    /// <summary>Called once, under _gate, when disposed and no consumer is left.</summary>
    private void Release()
    {
        ReleaseNative();
        _released = true;
        _onReleased?.Invoke();
        Monitor.PulseAll(_gate);
    }
}
