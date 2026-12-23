using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nbpf.Core.Tests;

/// <summary>
/// The smallest AF_XDP socket that can receive, for the XSK map test: a UMEM of a few frames, its fill and completion rings, an RX ring, bound in copy
/// mode to one queue of an interface. <see cref="TryReceive"/> takes one frame off the RX ring.
/// </summary>
internal sealed unsafe partial class TestXskSocket : IDisposable
{
    // linux/if_xdp.h
    private const int AF_XDP = 44, SOCK_RAW = 3, SOL_XDP = 283;
    private const int XDP_MMAP_OFFSETS = 1, XDP_RX_RING = 2, XDP_UMEM_REG = 4, XDP_UMEM_FILL_RING = 5, XDP_UMEM_COMPLETION_RING = 6;
    private const long XDP_PGOFF_RX_RING = 0, XDP_UMEM_PGOFF_FILL_RING = 0x100000000;
    private const ushort XDP_COPY = 1 << 1;
    private const int Frames = 16, FrameSize = 4096, RingSize = 16;

    public SafeFileHandle Handle { get; }

    private readonly byte* _umem;
    private readonly byte* _fill;
    private readonly byte* _rx;
    private readonly nuint _fillLength, _rxLength;
    private readonly ulong _rxProducer, _rxConsumer, _rxDescriptors;

    public TestXskSocket(int interfaceIndex, uint queue)
    {
        var fd = socket(AF_XDP, SOCK_RAW, 0);
        Check(fd, "socket(AF_XDP)");
        Handle = new SafeFileHandle(fd, ownsHandle: true);

        _umem = (byte*)NativeMemory.AlignedAlloc(Frames * FrameSize, FrameSize);
        var registration = stackalloc byte[24]; // struct xdp_umem_reg: addr, len, chunk_size, headroom
        new Span<byte>(registration, 24).Clear();
        *(ulong*)registration = (ulong)_umem;
        *(ulong*)(registration + 8) = Frames * FrameSize;
        *(uint*)(registration + 16) = FrameSize;
        Check(setsockopt(fd, SOL_XDP, XDP_UMEM_REG, registration, 24), "XDP_UMEM_REG");

        int size = RingSize;
        Check(setsockopt(fd, SOL_XDP, XDP_UMEM_FILL_RING, &size, sizeof(int)), "XDP_UMEM_FILL_RING");
        Check(setsockopt(fd, SOL_XDP, XDP_UMEM_COMPLETION_RING, &size, sizeof(int)), "XDP_UMEM_COMPLETION_RING");
        Check(setsockopt(fd, SOL_XDP, XDP_RX_RING, &size, sizeof(int)), "XDP_RX_RING");

        // struct xdp_mmap_offsets: rx, tx, fr, cr, each { producer, consumer, desc, flags (5.4) }.
        var offsets = stackalloc ulong[16];
        uint length = 16 * sizeof(ulong);
        Check(getsockopt(fd, SOL_XDP, XDP_MMAP_OFFSETS, offsets, &length), "XDP_MMAP_OFFSETS");
        var fields = (int)length / (4 * sizeof(ulong));
        ulong fillProducer = offsets[2 * fields], fillDescriptors = offsets[2 * fields + 2];
        _rxProducer = offsets[0];
        _rxConsumer = offsets[1];
        _rxDescriptors = offsets[2];

        _fillLength = (nuint)(fillDescriptors + RingSize * sizeof(ulong));
        _fill = Map(fd, _fillLength, XDP_UMEM_PGOFF_FILL_RING);
        _rxLength = (nuint)(_rxDescriptors + RingSize * 16);
        _rx = Map(fd, _rxLength, XDP_PGOFF_RX_RING);

        // Every frame is offered for receiving.
        for (var i = 0; i < Frames; i++)
            ((ulong*)(_fill + fillDescriptors))[i] = (ulong)(i * FrameSize);
        Volatile.Write(ref *(uint*)(_fill + fillProducer), Frames);

        var address = stackalloc byte[16]; // struct sockaddr_xdp: family, flags, ifindex, queue_id, shared_umem_fd
        new Span<byte>(address, 16).Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(new Span<byte>(address, 2), AF_XDP);
        BinaryPrimitives.WriteUInt16LittleEndian(new Span<byte>(address + 2, 2), XDP_COPY);
        BinaryPrimitives.WriteInt32LittleEndian(new Span<byte>(address + 4, 4), interfaceIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(new Span<byte>(address + 8, 4), queue);
        Check(bind(fd, address, 16), "bind(AF_XDP)");
    }

    /// <summary>The next received frame, waiting up to <paramref name="timeout"/>; null when none came.</summary>
    public byte[]? TryReceive(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var consumer = *(uint*)(_rx + _rxConsumer);
            if (Volatile.Read(ref *(uint*)(_rx + _rxProducer)) != consumer)
            {
                var descriptor = _rx + _rxDescriptors + (consumer % RingSize) * 16; // { u64 addr; u32 len; u32 options }
                var frame = new ReadOnlySpan<byte>(_umem + *(ulong*)descriptor, (int)*(uint*)(descriptor + 8)).ToArray();
                Volatile.Write(ref *(uint*)(_rx + _rxConsumer), consumer + 1);
                return frame;
            }

            Thread.Sleep(5);
        }

        return null;
    }

    private static byte* Map(int fd, nuint length, long offset)
    {
        var at = mmap(null, length, 0x1 | 0x2, 0x01, fd, offset); // read, write, shared
        if (at == (void*)-1)
            throw new IOException($"mmap of an AF_XDP ring failed with errno {Marshal.GetLastPInvokeError()}.");
        return (byte*)at;
    }

    private static void Check(int result, string what)
    {
        if (result < 0)
            throw new IOException($"{what} failed with errno {Marshal.GetLastPInvokeError()}.");
    }

    public void Dispose()
    {
        if (_fill != null) munmap(_fill, _fillLength);
        if (_rx != null) munmap(_rx, _rxLength);
        Handle.Dispose();
        NativeMemory.AlignedFree(_umem);
    }

    [LibraryImport("libc", SetLastError = true)]
    private static partial int socket(int domain, int type, int protocol);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int setsockopt(int fd, int level, int name, void* value, uint length);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int getsockopt(int fd, int level, int name, void* value, uint* length);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int bind(int fd, void* address, uint length);

    [LibraryImport("libc", SetLastError = true)]
    private static partial void* mmap(void* address, nuint length, int prot, int flags, int fd, long offset);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int munmap(void* address, nuint length);
}
