using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// Zero-copy record handler. The ref points directly into the mmap'd ring;
/// <c>scoped</c> makes escaping it past the callback a compile error.
/// </summary>
public delegate void RingBufferHandler<T>(scoped ref readonly T record) where T : unmanaged;

/// <summary>
/// A BPF_MAP_TYPE_RINGBUF map plus its user-space consumer (single shared MPSC
/// ring, kernel 5.8+). Single consumer at a time.
/// </summary>
public sealed class BpfRingBuf<TEvent> : IDisposable where TEvent : unmanaged
{
    private const uint BusyBit = 1u << 31;
    private const uint DiscardBit = 1u << 30;
    private const uint LenMask = (1u << 30) - 1;
    private const int HeaderSize = 8;
    private const ulong DataToken = 0, WakeupToken = 1;

    public BpfMapHandle Handle { get; }

    /// <summary>Data area size in bytes.</summary>
    public uint Size { get; }

    private readonly unsafe byte* _consumerPage;  // RW; consumer_pos lives at offset 0
    private readonly unsafe byte* _producerPages; // RO; producer_pos at offset 0, data area one page in
    private readonly unsafe byte* _data;
    private readonly nuint _consumerLen, _producerLen;
    private readonly ulong _mask;
    private readonly Epoll _epoll;
    private readonly int _eventFd;
    // _gate guards the three fields below it; Drain only reads _disposed.
    private readonly object _gate = new();
    private Thread? _consumer;
    private volatile bool _disposed;
    private bool _released;

    public static BpfRingBuf<TEvent> Create(uint sizeBytes, string? name = null)
    {
        int page = Environment.SystemPageSize;
        if (sizeBytes == 0 || (sizeBytes & (sizeBytes - 1)) != 0 || sizeBytes % (uint)page != 0)
            throw new ArgumentException(
                $"Ring buffer size must be a power-of-two multiple of the page size ({page}); got {sizeBytes}.",
                nameof(sizeBytes));

        var handle = BpfSyscall.CreateMap(BpfMapType.RingBuf, keySize: 0, valueSize: 0, sizeBytes, flags: 0, name);
        try
        {
            return new BpfRingBuf<TEvent>(handle, sizeBytes);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>A consumer over a ring buffer map somebody else owns (an object's map).</summary>
    internal static BpfRingBuf<TEvent> Wrap(BpfMapHandle handle, uint size) => new(handle, size, ownsHandle: false);

    private readonly bool _ownsHandle;

    private unsafe BpfRingBuf(BpfMapHandle handle, uint size, bool ownsHandle = true)
    {
        _ownsHandle = ownsHandle;
        Handle = handle;
        Size = size;
        _mask = size - 1;

        nuint page = (nuint)Environment.SystemPageSize;
        _consumerLen = page;
        // The kernel maps the data area twice back-to-back here, so a record
        // that wraps the ring end is still contiguous in our address space.
        _producerLen = page + 2 * (nuint)size;

        try
        {
            _consumerPage = (byte*)Libc.Mmap(_consumerLen, Libc.PROT_READ | Libc.PROT_WRITE, handle.Fd, offset: 0);
            _producerPages = (byte*)Libc.Mmap(_producerLen, Libc.PROT_READ, handle.Fd, offset: (long)page);
            _data = _producerPages + page;

            _eventFd = Libc.EventFd();
            _epoll = new Epoll();
            _epoll.Add(handle.Fd, DataToken);
            _epoll.Add(_eventFd, WakeupToken);
        }
        catch
        {
            ReleaseNative();
            throw;
        }
    }

    /// <summary>
    /// Consumes records zero-copy on the calling thread until the token is
    /// cancelled or the buffer is disposed. Blocks in epoll_wait while the ring is empty.
    /// </summary>
    public void Consume(RingBufferHandler<TEvent> handler, CancellationToken ct)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_consumer is not null)
                throw new InvalidOperationException("BpfRingBuf supports one concurrent consumer.");
            _consumer = Thread.CurrentThread;
        }
        try
        {
            using var reg = ct.Register(SignalWakeup);
            while (!ct.IsCancellationRequested && !_disposed)
            {
                Drain(handler, ct);
                if (ct.IsCancellationRequested || _disposed) break;
                WaitForData();
            }
        }
        finally
        {
            lock (_gate)
            {
                _consumer = null;
                if (_disposed) Release(); // Dispose left it to us
            }
        }
    }

    /// <summary>
    /// Copies records out as an async stream. The epoll loop runs on a
    /// dedicated thread (a pool thread blocked in epoll_wait is a stolen pool
    /// thread); the enumeration ends when the token is cancelled, or the
    /// enumerator or the buffer is disposed.
    /// </summary>
    /// <remarks>
    /// A record is taken from the ring only when the caller asks for the next one, so
    /// stopping early leaves the rest in the ring, and a slow caller fills the ring
    /// (the producer's reserve fails) rather than the heap. Each record is a round
    /// trip between two threads; use <see cref="Consume"/> for throughput.
    /// </remarks>
    public async IAsyncEnumerable<TEvent> ReadAllAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var channel = Channel.CreateUnbounded<TEvent>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var demand = new AutoResetEvent(initialState: true); // set when the caller wants a record
        var thread = new Thread(() =>
        {
            try
            {
                WaitHandle[] wake = [demand, linked.Token.WaitHandle];
                while (WaitHandle.WaitAny(wake) == 0)
                {
                    // One record per Consume: cancelling in the handler stops Drain after it.
                    using var one = CancellationTokenSource.CreateLinkedTokenSource(linked.Token);
                    Consume((scoped ref readonly TEvent e) =>
                    {
                        channel.Writer.TryWrite(e);
                        one.Cancel();
                    }, one.Token);
                    if (!one.IsCancellationRequested) break; // disposed with nothing delivered
                }
                channel.Writer.TryComplete();
            }
            catch (ObjectDisposedException) when (_disposed)
            {
                channel.Writer.TryComplete(); // disposed before the next Consume
            }
            catch (Exception ex)
            {
                channel.Writer.TryComplete(ex);
            }
        })
        { IsBackground = true, Name = "nbpf-ringbuf-consumer" };
        thread.Start();

        try
        {
            while (await channel.Reader.WaitToReadAsync(CancellationToken.None).ConfigureAwait(false))
            {
                while (channel.Reader.TryRead(out var e))
                {
                    yield return e;
                    demand.Set();
                }
            }
        }
        finally
        {
            linked.Cancel();
            thread.Join();
        }
    }

    /// <summary>libbpf's ring__process loop: drain until empty or a producer is mid-write.</summary>
    private unsafe void Drain(RingBufferHandler<TEvent> handler, CancellationToken ct)
    {
        ref ulong consumerPos = ref Unsafe.AsRef<ulong>(_consumerPage);
        ref ulong producerPos = ref Unsafe.AsRef<ulong>(_producerPages);

        ulong cons = Volatile.Read(ref consumerPos);
        for (;;)
        {
            ulong prod = Volatile.Read(ref producerPos);
            if (cons >= prod) return;

            while (cons < prod)
            {
                if (ct.IsCancellationRequested || _disposed) return;

                byte* record = _data + (cons & _mask);
                uint header = Volatile.Read(ref Unsafe.AsRef<uint>(record));
                if ((header & BusyBit) != 0)
                    return; // producer reserved but not yet submitted; epoll fires on submit

                uint sampleLen = header & LenMask;
                cons += (HeaderSize + sampleLen + 7ul) & ~7ul;

                if ((header & DiscardBit) == 0)
                {
                    if (sampleLen != (uint)sizeof(TEvent))
                        throw new InvalidOperationException(
                            $"Ring buffer record is {sampleLen} bytes but {typeof(TEvent).Name} is {sizeof(TEvent)} — " +
                            "the producer and consumer disagree on the event type.");
                    handler(in Unsafe.AsRef<TEvent>(record + HeaderSize));
                }

                // Publish our progress; this is what lets the kernel reuse the space.
                Volatile.Write(ref consumerPos, cons);
            }
        }
    }

    private void WaitForData()
    {
        Span<ulong> tokens = stackalloc ulong[2];
        int n = _epoll.Wait(tokens, timeoutMs: -1);
        for (int i = 0; i < n; i++)
        {
            if (tokens[i] == WakeupToken)
                DrainWakeupFd();
        }
    }

    private unsafe void SignalWakeup()
    {
        ulong one = 1;
        Libc.write(_eventFd, &one, sizeof(ulong));
    }

    private unsafe void DrainWakeupFd()
    {
        ulong counter;
        Libc.read(_eventFd, &counter, sizeof(ulong)); // EFD_NONBLOCK: EAGAIN is fine
    }

    private unsafe void ReleaseNative()
    {
        if (_consumerPage != null) Libc.Munmap(_consumerPage, _consumerLen);
        if (_producerPages != null) Libc.Munmap(_producerPages, _producerLen);
        _epoll?.Dispose();
        if (_eventFd > 0) Libc.close(_eventFd);
    }

    /// <summary>
    /// Stops the consumer, waits for it to leave, then unmaps the ring. Called from the
    /// handler, it returns at once and the ring is released when <see cref="Consume"/>
    /// returns. The handler must not wait on a thread that is in this method.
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
        if (_ownsHandle)
            Handle.Dispose();
        _released = true;
        Monitor.PulseAll(_gate);
    }
}
