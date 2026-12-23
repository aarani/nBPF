using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Room reserved in a user ring buffer: fill <see cref="Data"/>, then submit or discard it, once.</summary>
public readonly ref struct BpfUserRecord
{
    private readonly ref uint _header;

    internal BpfUserRecord(ref uint header, Span<byte> data)
    {
        _header = ref header;
        Data = data;
    }

    public Span<byte> Data { get; }

    /// <summary>Hands the record to the kernel, for a program to drain.</summary>
    public void Submit() => Commit(discard: 0);

    /// <summary>Gives the room back; a drain skips it.</summary>
    public void Discard() => Commit(BpfUserRingBuf.DiscardBit);

    private void Commit(uint discard)
    {
        var header = _header;
        if ((header & BpfUserRingBuf.BusyBit) == 0)
            throw new InvalidOperationException("The record has been submitted or discarded already.");
        Interlocked.Exchange(ref _header, (header & ~BpfUserRingBuf.BusyBit) | discard);
    }
}

/// <summary>
/// The producer of a user ring buffer (<c>BPF_MAP_TYPE_USER_RINGBUF</c>, 6.1): records this process writes and a program reads with
/// <c>bpf_user_ringbuf_drain</c>, in order. The kernel reads nothing until a program drains. One producer for a map at a time; this object's methods can be
/// called from several threads.
/// </summary>
public sealed unsafe class BpfUserRingBuf : IDisposable
{
    internal const uint BusyBit = 1u << 31;
    internal const uint DiscardBit = 1u << 30;
    private const int HeaderSize = 8;
    private const uint EPOLLOUT = 0x4;

    public BpfMapHandle Handle { get; }

    /// <summary>Data area size in bytes.</summary>
    public uint Size { get; }

    private readonly byte* _consumerPage;  // RO; consumer_pos at offset 0
    private readonly byte* _producerPages; // RW; producer_pos at offset 0, the data one page in, mapped twice
    private readonly nuint _page, _producerLength;
    private readonly Epoll _epoll;
    private readonly object _gate = new();
    private bool _disposed;

    internal BpfUserRingBuf(BpfMapHandle handle, uint size)
    {
        Handle = handle;
        Size = size;
        _page = (nuint)Environment.SystemPageSize;
        _producerLength = _page + 2 * (nuint)size;
        try
        {
            _consumerPage = (byte*)Libc.Mmap(_page, Libc.PROT_READ, handle.Fd, offset: 0);
            _producerPages = (byte*)Libc.Mmap(_producerLength, Libc.PROT_READ | Libc.PROT_WRITE, handle.Fd, offset: (long)_page);
            _epoll = new Epoll();
            _epoll.Add(handle.Fd, 0, EPOLLOUT);
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>Room for a record of <paramref name="size"/> bytes; false when the buffer has not that much left.</summary>
    public bool TryReserve(int size, out BpfUserRecord record)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        var total = ((ulong)size + HeaderSize + 7) & ~7ul;
        if (total > Size)
            throw new ArgumentOutOfRangeException(nameof(size), $"A record of {size} bytes does not fit a ring of {Size}.");

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var consumed = Volatile.Read(ref *(ulong*)_consumerPage);
            var produced = Volatile.Read(ref *(ulong*)_producerPages);
            if (Size - (produced - consumed) < total)
            {
                record = default;
                return false;
            }

            var at = _producerPages + _page + (produced & (Size - 1));
            *(uint*)at = (uint)size | BusyBit;
            *(uint*)(at + 4) = 0;
            Volatile.Write(ref *(ulong*)_producerPages, produced + total);
            record = new BpfUserRecord(ref Unsafe.AsRef<uint>(at), new Span<byte>(at + HeaderSize, size));
            return true;
        }
    }

    /// <summary>Writes one record; false when the buffer is full.</summary>
    public bool TryWrite(ReadOnlySpan<byte> data)
    {
        if (!TryReserve(data.Length, out var record))
            return false;
        data.CopyTo(record.Data);
        record.Submit();
        return true;
    }

    /// <inheritdoc cref="TryWrite(ReadOnlySpan{byte})"/>
    public bool TryWrite<T>(in T value) where T : unmanaged
    {
        if (!TryReserve(sizeof(T), out var record))
            return false;
        Unsafe.WriteUnaligned(ref record.Data[0], value);
        record.Submit();
        return true;
    }

    /// <summary>Writes one record, waiting up to <paramref name="timeout"/> for a program to drain enough when the buffer is full.</summary>
    public bool Write<T>(in T value, TimeSpan timeout) where T : unmanaged
    {
        var waited = Stopwatch.StartNew();
        Span<ulong> tokens = stackalloc ulong[1];
        while (!TryWrite(in value))
        {
            var left = timeout - waited.Elapsed;
            if (left <= TimeSpan.Zero)
                return false;
            // The kernel says when a drain has made room. It says so only then, so also look now and again.
            _epoll.Wait(tokens, (int)Math.Min(left.TotalMilliseconds + 1, 10));
        }

        return true;
    }

    private void Release()
    {
        if (_consumerPage != null) Libc.Munmap(_consumerPage, _page);
        if (_producerPages != null) Libc.Munmap(_producerPages, _producerLength);
        _epoll?.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            Release();
        }
    }
}
