using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks.Sources;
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
    // _gate guards the four fields below it (Drain and the waiter read _disposed without it). Nothing blocks
    // and no caller's code runs while it is held. The mapping and the two descriptors are touched only under
    // it, after a check, or by whoever set _inUse, which postpones Release until it clears it.
    private readonly object _gate = new();
    private bool _hasConsumer; // a Consume call or an enumeration is running
    private bool _inUse;       // Consume, or an enumeration's waiter thread, is inside the ring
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
    internal static BpfRingBuf<TEvent> Wrap(BpfMapHandle handle, uint size, bool ownsHandle = false, Action? onReleased = null) =>
        new(handle, size, ownsHandle) { _onReleased = onReleased };

    /// <summary>Pins the map at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it and what it holds.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>
    /// Opens the ring buffer pinned at <paramref name="path"/> to consume it: a ring buffer has one consumer at a time, which may be another process
    /// than the one that loaded the programs, or the next run of it, and it goes on where the last one stopped.
    /// </summary>
    public static BpfRingBuf<TEvent> Open(string path) => ObjectFile.BpfObjectMap.Open(path, BpfMapAccess.ReadWrite, map => map.AsRingBuf<TEvent>(ownsHandle: true));

    /// <summary>
    /// Opens the ring buffer <paramref name="map"/> is a descriptor of, to consume it, as <see cref="ObjectFile.BpfObjectMap.Open(SafeHandle)"/> does: the result
    /// owns a duplicate of it, and the caller keeps <paramref name="map"/>. A consumer writes its position, so the descriptor has to be one for reading and writing.
    /// </summary>
    /// <exception cref="BpfPermissionException">The descriptor is read-only or write-only.</exception>
    public static BpfRingBuf<TEvent> Open(SafeHandle map) => ObjectFile.BpfObjectMap.Open(map, opened =>
    {
        if (opened.Type == BpfMapType.RingBuf && opened.Handle.Access != BpfMapAccess.ReadWrite)
        {
            const int EPERM = 1;
            throw new BpfPermissionException("Consuming a ring buffer", EPERM,
                $"The descriptor is {(opened.Handle.Access == BpfMapAccess.ReadOnly ? "read" : "write")}-only; a consumer writes its position, so it needs one for both.");
        }

        return opened.AsRingBuf<TEvent>(ownsHandle: true);
    });

    private readonly bool _ownsHandle;
    private Action? _onReleased; // tells the map it may be consumed again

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
    /// <remarks>
    /// <para>This is the fast path: <see cref="ReadAllAsync"/> copies and locks for each record, and costs several times as much.</para>
    /// <para>A record counts as consumed when the handler returns; one whose handler throws is delivered again.</para>
    /// <para>The handler may call <see cref="Dispose"/>, or wait on a thread that does: Dispose waits for nothing.
    /// The record stays valid until the handler returns. A record picked up just as another thread calls Dispose can
    /// still reach the handler after Dispose has returned.</para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">Another Consume call or enumeration is running, or a record is not the size of <typeparamref name="TEvent"/>.</exception>
    /// <exception cref="ObjectDisposedException">The buffer is already disposed.</exception>
    public void Consume(RingBufferHandler<TEvent> handler, CancellationToken ct)
    {
        lock (_gate)
        {
            TakeConsumerRole();
            _inUse = true;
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
                _hasConsumer = false;
                Leave();
            }
        }
    }

    /// <summary>
    /// Copies records out as an async stream. The enumeration ends, without an exception, when the token is
    /// cancelled or the buffer is disposed.
    /// </summary>
    /// <remarks>
    /// <para>Nothing is read ahead. A record is taken from the ring by the <c>MoveNextAsync</c> that returns it, and
    /// counts as consumed from then on: if the loop body throws, it is not delivered again. Stopping early leaves the
    /// later records in the ring, and a slow loop fills the ring (the producer's reserve fails) rather than the heap.</para>
    /// <para>While the ring has records, <c>MoveNextAsync</c> completes synchronously on the calling thread, so a loop
    /// over a ring that never runs empty does not yield. When it is empty, a dedicated thread waits in epoll_wait and the
    /// loop resumes on the thread pool; that hand-over costs some tens of microseconds. <see cref="Consume"/> is the
    /// faster path, with no copy and no lock per record: for 8-byte events about 3 ns a record against 24 ns here, and
    /// about 8 microseconds from submit to delivery on an empty ring against 23.</para>
    /// <para>The enumeration is the buffer's one consumer from its first <c>MoveNextAsync</c> until it ends or is
    /// disposed (<c>await foreach</c> disposes it). The loop body may call <see cref="Dispose"/>. One enumerator is, as
    /// usual, not for use from two threads at once.</para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">From <c>MoveNextAsync</c>: another Consume call or enumeration is running, or a record is not the size of <typeparamref name="TEvent"/>.</exception>
    /// <exception cref="ObjectDisposedException">From the first <c>MoveNextAsync</c>: the buffer is already disposed.</exception>
    public async IAsyncEnumerable<TEvent> ReadAllAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        lock (_gate)
            TakeConsumerRole();
        Waiter? waiter = null; // started the first time the ring has nothing to give
        CancellationTokenRegistration reg = default;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                RingState state = TryTake(out TEvent record);
                if (state == RingState.Disposed) break;
                if (state == RingState.Record)
                {
                    yield return record;
                }
                else if (state != RingState.Discarded)
                {
                    if (waiter is null)
                    {
                        waiter = new Waiter(this, ct);
                        reg = ct.Register(SignalWakeup);
                    }
                    await waiter.WaitAsync().ConfigureAwait(false);
                }
            }
        }
        finally
        {
            reg.Dispose();
            waiter?.Dispose();
            lock (_gate)
                _hasConsumer = false;
        }
    }

    /// <summary>Under _gate.</summary>
    private void TakeConsumerRole()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_hasConsumer)
            throw new InvalidOperationException("BpfRingBuf supports one concurrent consumer.");
        _hasConsumer = true;
    }

    /// <summary>Under _gate, by whoever set _inUse.</summary>
    private void Leave()
    {
        _inUse = false;
        if (_disposed) Release(); // Dispose left it to us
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

                if (!TryReadRecord(cons, out byte* payload, out ulong next))
                    return; // producer reserved but not yet submitted; epoll fires on submit
                cons = next;

                if (payload != null)
                    handler(in Unsafe.AsRef<TEvent>(payload));

                // Publish our progress; this is what lets the kernel reuse the space.
                Volatile.Write(ref consumerPos, cons);
            }
        }
    }

    private enum RingState { Record, Discarded, Empty, Busy, Disposed }

    /// <summary>Copies the record at the head out and consumes it.</summary>
    private unsafe RingState TryTake(out TEvent record)
    {
        record = default;
        lock (_gate)
        {
            if (_disposed) return RingState.Disposed;

            ref ulong consumerPos = ref Unsafe.AsRef<ulong>(_consumerPage);
            ulong cons = Volatile.Read(ref consumerPos);
            if (cons >= Volatile.Read(ref Unsafe.AsRef<ulong>(_producerPages))) return RingState.Empty;
            if (!TryReadRecord(cons, out byte* payload, out ulong next)) return RingState.Busy;

            if (payload != null)
                record = *(TEvent*)payload;
            Volatile.Write(ref consumerPos, next);
            return payload != null ? RingState.Record : RingState.Discarded;
        }
    }

    /// <summary>
    /// Parses the record at <paramref name="cons"/>: false while its producer has not submitted it.
    /// <paramref name="payload"/> is null for a discarded record.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private unsafe bool TryReadRecord(ulong cons, out byte* payload, out ulong next)
    {
        byte* record = _data + (cons & _mask);
        uint header = Volatile.Read(ref Unsafe.AsRef<uint>(record));
        payload = null;
        next = cons;
        if ((header & BusyBit) != 0) return false;

        uint sampleLen = header & LenMask;
        next = cons + ((HeaderSize + sampleLen + 7ul) & ~7ul);
        if ((header & DiscardBit) == 0)
        {
            if (sampleLen != (uint)sizeof(TEvent)) ThrowWrongSize(sampleLen);
            payload = record + HeaderSize;
        }
        return true;
    }

    private static unsafe void ThrowWrongSize(uint sampleLen) =>
        throw new InvalidOperationException(
            $"Ring buffer record is {sampleLen} bytes but {typeof(TEvent).Name} is {sizeof(TEvent)} — " +
            "the producer and consumer disagree on the event type.");

    /// <summary>Empty, Busy, or Record when there is something for <see cref="TryTake"/> to step over.</summary>
    private unsafe RingState Peek()
    {
        ulong cons = Volatile.Read(ref Unsafe.AsRef<ulong>(_consumerPage));
        if (cons >= Volatile.Read(ref Unsafe.AsRef<ulong>(_producerPages))) return RingState.Empty;
        uint header = Volatile.Read(ref Unsafe.AsRef<uint>(_data + (cons & _mask)));
        return (header & BusyBit) != 0 ? RingState.Busy : RingState.Record;
    }

    /// <summary>Blocks until the head record can be taken, the token is cancelled or the buffer is disposed.</summary>
    private void WaitForRecord(CancellationToken ct)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _inUse = true;
        }
        try
        {
            var spin = new SpinWait();
            while (!ct.IsCancellationRequested && !_disposed)
            {
                switch (Peek())
                {
                    case RingState.Empty:
                        WaitForData();
                        spin.Reset();
                        break;
                    case RingState.Busy:
                        // Reserved, not yet submitted. The map fd polls readable all the same, so
                        // epoll_wait would return at once: spin briefly, then sleep between looks.
                        if (spin.Count < 32) spin.SpinOnce(sleep1Threshold: -1);
                        else Thread.Sleep(1);
                        break;
                    default:
                        return;
                }
            }
        }
        finally
        {
            lock (_gate)
                Leave();
        }
    }

    /// <summary>
    /// The thread an enumeration blocks in epoll_wait on (a pool thread blocked there is a stolen pool
    /// thread), and the awaitable it completes. One wait at a time, no allocation per wait.
    /// </summary>
    private sealed class Waiter : IValueTaskSource, IDisposable
    {
        private readonly BpfRingBuf<TEvent> _ring;
        private readonly CancellationToken _ct;
        private readonly SemaphoreSlim _requested = new(0);
        private readonly Thread _thread;
        private volatile bool _stop;
        // Asynchronous continuations: the caller's loop must never run on this thread, which Dispose joins.
        private ManualResetValueTaskSourceCore<bool> _done = new() { RunContinuationsAsynchronously = true };

        public Waiter(BpfRingBuf<TEvent> ring, CancellationToken ct)
        {
            _ring = ring;
            _ct = ct;
            _thread = new Thread(Run) { IsBackground = true, Name = "nbpf-ringbuf-consumer" };
            _thread.Start();
        }

        public ValueTask WaitAsync()
        {
            _done.Reset();
            var wait = new ValueTask(this, _done.Version);
            _requested.Release();
            return wait;
        }

        private void Run()
        {
            for (;;)
            {
                _requested.Wait();
                if (_stop) return;
                try
                {
                    _ring.WaitForRecord(_ct);
                    _done.SetResult(true);
                }
                catch (Exception ex)
                {
                    _done.SetException(ex);
                }
            }
        }

        /// <summary>Only between waits (an iterator cannot be disposed while it awaits), so the join is short.</summary>
        public void Dispose()
        {
            _stop = true;
            _requested.Release();
            _thread.Join();
            _requested.Dispose();
        }

        void IValueTaskSource.GetResult(short token) => _done.GetResult(token);
        ValueTaskSourceStatus IValueTaskSource.GetStatus(short token) => _done.GetStatus(token);
        void IValueTaskSource.OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
            => _done.OnCompleted(continuation, state, token, flags);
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
        lock (_gate)
        {
            if (!_released) // the descriptor's number may be someone else's by now
                Libc.write(_eventFd, &one, sizeof(ulong));
        }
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
    /// Disposes the buffer without waiting for anything, so it is safe to call from any thread at any time,
    /// including from a <see cref="Consume"/> handler or a <see cref="ReadAllAsync"/> loop body.
    /// </summary>
    /// <remarks>
    /// <para>A blocked Consume or enumeration is woken and ends. No enumeration returns a record from a
    /// <c>MoveNextAsync</c> started after this call returns.</para>
    /// <para>The ring is unmapped and the descriptors closed here if nothing is using them. Otherwise that happens
    /// shortly after, when the running handler returns or the wait ends; this call (a second one too) does not wait
    /// for it. To know that a handler has finished, wait for the Consume call itself to return.</para>
    /// </remarks>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_inUse) SignalWakeup(); // whoever is inside releases on the way out
            else Release();
        }
    }

    /// <summary>Called once, under _gate, when disposed and nothing is inside the ring.</summary>
    private void Release()
    {
        ReleaseNative();
        if (_ownsHandle)
            Handle.Dispose();
        _released = true;
        _onReleased?.Invoke();
    }
}
