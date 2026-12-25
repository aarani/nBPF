using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Nbpf.Core.Tests;

/// <summary>
/// A raw AF_PACKET socket bound to one interface, for the native-XDP tests: it sends whole
/// Ethernet frames out of that interface and receives every frame the interface sees.
/// Sending out of one veth end lands the frame on the other end's receive path, where
/// native XDP runs. A frame XDP drops never reaches a packet socket, because XDP runs
/// before the kernel hands frames to them; one XDP passes does.
/// </summary>
internal sealed partial class TestPacketSocket : IDisposable
{
    private const int AF_PACKET = 17, SOCK_RAW = 3, MSG_DONTWAIT = 0x40, EAGAIN = 11, ENOBUFS = 105;
    private const ushort ETH_P_ALL = 0x0003;

    private readonly int _fd;

    public TestPacketSocket(int interfaceIndex)
    {
        ushort allProtocols = BinaryPrimitives.ReverseEndianness(ETH_P_ALL); // network order
        _fd = socket(AF_PACKET, SOCK_RAW, allProtocols);
        if (_fd < 0)
            throw new IOException($"socket(AF_PACKET) failed with errno {Marshal.GetLastPInvokeError()}.");

        // struct sockaddr_ll { u16 family; u16 protocol (BE); s32 ifindex; u16 hatype;
        //                      u8 pkttype; u8 halen; u8 addr[8]; }
        var address = new byte[20];
        BinaryPrimitives.WriteUInt16LittleEndian(address, AF_PACKET);
        BinaryPrimitives.WriteUInt16BigEndian(address.AsSpan(2), ETH_P_ALL);
        BinaryPrimitives.WriteInt32LittleEndian(address.AsSpan(4), interfaceIndex);
        if (bind(_fd, address, address.Length) < 0)
        {
            int errno = Marshal.GetLastPInvokeError();
            close(_fd);
            throw new IOException($"bind(AF_PACKET, ifindex {interfaceIndex}) failed with errno {errno}.");
        }
    }

    /// <summary>Sends <paramref name="frame"/>, Ethernet header included, out of the interface.</summary>
    public void Send(byte[] frame)
    {
        if (send(_fd, frame, frame.Length, 0) != frame.Length)
            throw new IOException($"send(AF_PACKET) failed with errno {Marshal.GetLastPInvokeError()}.");
    }

    /// <summary>
    /// Sends <paramref name="frame"/> out of a device that may drop it on the way and say so: netkit tells the sender of a frame its program
    /// dropped (ENOBUFS). Whether the frame arrived is the receiver's to say.
    /// </summary>
    public void SendThatMayBeDropped(byte[] frame)
    {
        if (send(_fd, frame, frame.Length, 0) != frame.Length && Marshal.GetLastPInvokeError() is var errno && errno != ENOBUFS)
            throw new IOException($"send(AF_PACKET) failed with errno {errno}.");
    }

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for a frame equal to <paramref name="frame"/>,
    /// skipping every other frame (an interface that just came up sends IPv6 neighbour
    /// discovery, for one). True if it arrived.
    /// </summary>
    public bool WaitFor(byte[] frame, TimeSpan timeout)
    {
        var buffer = new byte[2048];
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            long received = recv(_fd, buffer, buffer.Length, MSG_DONTWAIT);
            if (received < 0)
            {
                int errno = Marshal.GetLastPInvokeError();
                if (errno != EAGAIN)
                    throw new IOException($"recv(AF_PACKET) failed with errno {errno}.");
                Thread.Sleep(5);
                continue;
            }
            if (buffer.AsSpan(0, (int)received).SequenceEqual(frame))
                return true;
        }
        return false;
    }

    /// <summary>Everything received so far, without waiting: the frames still queued.</summary>
    public List<byte[]> Drain()
    {
        var frames = new List<byte[]>();
        var buffer = new byte[2048];
        long received;
        while ((received = recv(_fd, buffer, buffer.Length, MSG_DONTWAIT)) >= 0)
            frames.Add(buffer.AsSpan(0, (int)received).ToArray());
        return frames;
    }

    public void Dispose() => close(_fd);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int socket(int domain, int type, int protocol);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int bind(int fd, byte[] address, int length);

    [LibraryImport("libc", SetLastError = true)]
    private static partial long send(int fd, byte[] buffer, long length, int flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial long recv(int fd, byte[] buffer, long length, int flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int close(int fd);
}
