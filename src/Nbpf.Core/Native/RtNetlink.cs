using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Nbpf.Core.Native;

/// <summary>
/// Just enough rtnetlink to attach and detach XDP programs the pre-bpf_link way: an
/// RTM_SETLINK request carrying a nested IFLA_XDP attribute (docs/attach/how-attaching-works.md). This is
/// the only XDP attach a 5.4 kernel has, and unlike a link it outlives the process.
/// </summary>
/// <remarks>
/// Netlink messages are in host byte order, not network order; every kernel nBPF
/// runs on is little-endian (the linker already refuses anything else), so the
/// encoding is little-endian throughout. Every header and attribute is padded to a
/// multiple of 4 bytes (NLMSG_ALIGN / NLA_ALIGN).
/// </remarks>
internal static unsafe class RtNetlink
{
    // linux/netlink.h, linux/rtnetlink.h, linux/if_link.h
    internal const ushort NLMSG_ERROR = 2;
    internal const ushort RTM_NEWLINK = 16, RTM_GETLINK = 18, RTM_SETLINK = 19;
    internal const ushort NLM_F_REQUEST = 0x1, NLM_F_ACK = 0x4;
    internal const ushort NLM_F_CAPPED = 0x100, NLM_F_ACK_TLVS = 0x200;
    internal const ushort NLA_F_NESTED = 0x8000, NLA_TYPE_MASK = 0x3FFF;
    internal const ushort IFLA_XDP = 43, IFLA_XDP_FD = 1, IFLA_XDP_FLAGS = 3;
    internal const ushort IFLA_XDP_DRV_PROG_ID = 5, IFLA_XDP_SKB_PROG_ID = 6, IFLA_XDP_HW_PROG_ID = 7;
    internal const ushort IFLA_XDP_EXPECTED_FD = 8;
    internal const ushort NLMSGERR_ATTR_MSG = 1;

    internal const int NlMsgHdrLength = 16, IfInfoMsgLength = 16, NlAttrHdrLength = 4;

    /// <summary>An IFLA_XDP_FD of -1 detaches whatever program is attached in the
    /// mode the flags name.</summary>
    internal const int DetachFd = -1;

    private const int EINTR = 4, EAGAIN = 11, ENODEV = 19;
    private static int _sequence;

    /// <summary>The kernel's answer to one request: 0 or a positive errno, plus the
    /// human-readable reason when the kernel sent one (extended ack, 4.12+).</summary>
    internal readonly record struct Ack(int Errno, string? Message);

    /// <summary>
    /// The RTM_SETLINK request that attaches <paramref name="progFd"/> to interface
    /// <paramref name="ifindex"/> (or detaches, with <see cref="DetachFd"/>):
    /// <code>
    /// nlmsghdr   len, RTM_SETLINK, NLM_F_REQUEST | NLM_F_ACK, seq, pid 0   16 bytes
    /// ifinfomsg  AF_UNSPEC, ifindex, no flag changes                       16 bytes
    /// IFLA_XDP | NLA_F_NESTED                                               4 bytes
    ///   IFLA_XDP_FD     s32 program fd                                      8 bytes
    ///   IFLA_XDP_FLAGS  u32 XDP_FLAGS_*                                     8 bytes
    ///   IFLA_XDP_EXPECTED_FD  s32 program fd, only if given                 8 bytes
    /// </code>
    /// </summary>
    internal static byte[] EncodeSetXdp(uint sequence, int ifindex, int progFd, uint xdpFlags, int? expectedFd = null)
    {
        const int fdAttrLength = NlAttrHdrLength + sizeof(int);
        const int flagsAttrLength = NlAttrHdrLength + sizeof(uint);
        int xdpAttrLength = NlAttrHdrLength + fdAttrLength + flagsAttrLength + (expectedFd is null ? 0 : fdAttrLength);
        int totalLength = NlMsgHdrLength + IfInfoMsgLength + xdpAttrLength;

        var message = new byte[totalLength];
        var span = message.AsSpan();

        // nlmsghdr; the kernel fills in the sender pid, so 0 is fine.
        BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)totalLength);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], RTM_SETLINK);
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], NLM_F_REQUEST | NLM_F_ACK);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..], sequence);

        // ifinfomsg: family AF_UNSPEC (0) and the pad, type, flags and change fields
        // all stay zero; only the interface index matters.
        var ifinfo = span[NlMsgHdrLength..];
        BinaryPrimitives.WriteInt32LittleEndian(ifinfo[4..], ifindex);

        var xdp = span[(NlMsgHdrLength + IfInfoMsgLength)..];
        WriteAttrHeader(xdp, xdpAttrLength, IFLA_XDP | NLA_F_NESTED);

        var fd = xdp[NlAttrHdrLength..];
        WriteAttrHeader(fd, fdAttrLength, IFLA_XDP_FD);
        BinaryPrimitives.WriteInt32LittleEndian(fd[NlAttrHdrLength..], progFd);

        var flags = fd[fdAttrLength..];
        WriteAttrHeader(flags, flagsAttrLength, IFLA_XDP_FLAGS);
        BinaryPrimitives.WriteUInt32LittleEndian(flags[NlAttrHdrLength..], xdpFlags);

        if (expectedFd is { } expected)
        {
            var attr = flags[flagsAttrLength..];
            WriteAttrHeader(attr, fdAttrLength, IFLA_XDP_EXPECTED_FD);
            BinaryPrimitives.WriteInt32LittleEndian(attr[NlAttrHdrLength..], expected);
        }

        return message;
    }

    /// <summary>
    /// Finds the acknowledgement for request <paramref name="sequence"/> among the
    /// messages in one datagram. Returns null if none of them is that ack (the caller
    /// keeps reading).
    /// </summary>
    /// <remarks>
    /// An ack is an NLMSG_ERROR message whose payload is
    /// <c>struct nlmsgerr { int error; struct nlmsghdr msg; }</c> followed by the rest
    /// of the original request, unless the ack is a success or NLM_F_CAPPED is set
    /// (then only its header is echoed). With NLM_F_ACK_TLVS, attributes follow,
    /// among them NLMSGERR_ATTR_MSG: the kernel's reason as a NUL-terminated string.
    /// </remarks>
    internal static Ack? ParseAck(ReadOnlySpan<byte> datagram, uint sequence)
    {
        int offset = 0;
        while (datagram.Length - offset >= NlMsgHdrLength)
        {
            var header = datagram[offset..];
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(header);
            ushort type = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
            ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
            uint messageSequence = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);
            if (length < NlMsgHdrLength || length > datagram.Length - offset)
                throw new InvalidDataException(
                    $"Malformed netlink message: length {length} at offset {offset} of a " +
                    $"{datagram.Length}-byte reply.");

            if (type == NLMSG_ERROR && messageSequence == sequence)
                return DecodeAck(header[NlMsgHdrLength..(int)length], flags);

            offset += Align4((int)length);
        }
        return null;
    }

    private static Ack DecodeAck(ReadOnlySpan<byte> payload, ushort flags)
    {
        if (payload.Length < sizeof(int) + NlMsgHdrLength)
            throw new InvalidDataException(
                $"Malformed netlink ack: {payload.Length} bytes, too short for nlmsgerr.");

        int error = BinaryPrimitives.ReadInt32LittleEndian(payload);
        int echoedLength = error == 0 || (flags & NLM_F_CAPPED) != 0
            ? NlMsgHdrLength
            : (int)BinaryPrimitives.ReadUInt32LittleEndian(payload[sizeof(int)..]);

        string? message = null;
        int attrs = sizeof(int) + Align4(echoedLength);
        if ((flags & NLM_F_ACK_TLVS) != 0 && attrs <= payload.Length)
            message = FindStringAttr(payload[attrs..], NLMSGERR_ATTR_MSG);

        return new Ack(-error, message);
    }

    private static string? FindStringAttr(ReadOnlySpan<byte> attrs, ushort wanted)
    {
        var value = FindAttr(attrs, wanted);
        if (value.IsEmpty)
            return null;
        int nul = value.IndexOf((byte)0);
        return Encoding.UTF8.GetString(nul < 0 ? value : value[..nul]);
    }

    /// <summary>The value of the first attribute of type <paramref name="wanted"/>, or empty.</summary>
    internal static ReadOnlySpan<byte> FindAttr(ReadOnlySpan<byte> attrs, ushort wanted)
    {
        while (attrs.Length >= NlAttrHdrLength)
        {
            ushort length = BinaryPrimitives.ReadUInt16LittleEndian(attrs);
            ushort type = BinaryPrimitives.ReadUInt16LittleEndian(attrs[2..]);
            if (length < NlAttrHdrLength || length > attrs.Length)
                return default; // a truncated attribute; an ack's errno still stands on its own

            if ((type & NLA_TYPE_MASK) == wanted)
                return attrs[NlAttrHdrLength..length];

            attrs = attrs[Math.Min(Align4(length), attrs.Length)..];
        }
        return default;
    }

    /// <summary>The next request sequence number; acks and echoes carry it back.</summary>
    internal static uint NextSequence() => unchecked((uint)Interlocked.Increment(ref _sequence));

    /// <summary>
    /// Sends one RTM_SETLINK IFLA_XDP request to the kernel and waits for its ack.
    /// <paramref name="progFd"/> is the program to attach, or <see cref="DetachFd"/>.
    /// </summary>
    internal static Ack SetXdp(int ifindex, int progFd, uint xdpFlags, int? expectedFd = null)
    {
        uint sequence = NextSequence();
        return Request(EncodeSetXdp(sequence, ifindex, progFd, xdpFlags, expectedFd), sequence, "RTM_SETLINK").Ack;
    }

    /// <summary>The ids of the XDP programs on an interface, per mode; 0 where there is none.</summary>
    internal readonly record struct XdpProgramIds(uint Driver, uint Generic, uint Offload);

    /// <summary>Asks for the interface with RTM_GETLINK and returns the XDP programs on it,
    /// or null if there is no such interface.</summary>
    internal static XdpProgramIds? GetXdpProgramIds(int ifindex) => GetLink(ifindex) is { } link ? ParseXdpProgramIds(link) : null;

    /// <summary>The RTM_NEWLINK message that describes an interface, or null if there is no such interface.</summary>
    internal static byte[]? GetLink(int ifindex)
    {
        uint sequence = NextSequence();
        var request = new NetlinkMessageBuilder(RTM_GETLINK, NLM_F_REQUEST | NLM_F_ACK, sequence);
        BinaryPrimitives.WriteInt32LittleEndian(request.Reserve(IfInfoMsgLength)[4..], ifindex);

        var (ack, link) = Request(request.Build(), sequence, "RTM_GETLINK", RTM_NEWLINK);
        if (ack.Errno == ENODEV)
            return null;
        if (ack.Errno != 0 || link is null)
            throw new BpfException(
                $"RTM_GETLINK for interface {ifindex} failed with errno {ack.Errno}" +
                (ack.Message is null ? "." : $": {ack.Message}."),
                ack.Errno);
        return link;
    }

    /// <summary>Reads the program ids out of an RTM_NEWLINK message's IFLA_XDP attribute.</summary>
    internal static XdpProgramIds ParseXdpProgramIds(ReadOnlySpan<byte> link)
    {
        var xdp = FindAttr(link[(NlMsgHdrLength + IfInfoMsgLength)..], IFLA_XDP);
        return new XdpProgramIds(
            ReadId(xdp, IFLA_XDP_DRV_PROG_ID),
            ReadId(xdp, IFLA_XDP_SKB_PROG_ID),
            ReadId(xdp, IFLA_XDP_HW_PROG_ID));

        static uint ReadId(ReadOnlySpan<byte> attrs, ushort type)
        {
            var value = FindAttr(attrs, type);
            return value.Length < sizeof(uint) ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(value);
        }
    }

    /// <summary>
    /// Sends <paramref name="request"/> (sequence number <paramref name="sequence"/>) on a
    /// fresh rtnetlink socket and waits for its ack. With <paramref name="echoType"/> set,
    /// the first message of that type with the same sequence number that arrives before
    /// the ack is returned too: the kernel's echo of what it created, for requests sent
    /// with NLM_F_ECHO.
    /// </summary>
    internal static (Ack Ack, byte[]? Echo) Request(byte[] request, uint sequence, string what, ushort echoType = 0)
    {
        int fd = Libc.socket(Libc.AF_NETLINK, Libc.SOCK_RAW | Libc.SOCK_CLOEXEC, Libc.NETLINK_ROUTE);
        if (fd < 0)
            throw new IOException($"socket(AF_NETLINK) failed with errno {Marshal.GetLastPInvokeError()}.");
        try
        {
            Configure(fd);

            fixed (byte* p = request)
            {
                if (Libc.send(fd, p, (nuint)request.Length, 0) < 0)
                    throw new IOException($"send({what}) failed with errno {Marshal.GetLastPInvokeError()}.");
            }

            byte[]? echo = null;
            var reply = new byte[32768]; // an RTM_GETLINK reply describes the whole interface
            while (true)
            {
                nint received;
                fixed (byte* p = reply)
                    received = Libc.recv(fd, p, (nuint)reply.Length, 0);
                if (received < 0)
                {
                    int errno = Marshal.GetLastPInvokeError();
                    if (errno == EINTR) continue;
                    throw new IOException(errno == EAGAIN
                        ? $"Timed out waiting for the kernel to acknowledge {what}."
                        : $"recv(netlink) failed with errno {errno}.");
                }

                var datagram = reply.AsSpan(0, (int)received);
                if (echoType != 0 && echo is null && FindMessage(datagram, sequence, echoType) is { } found)
                    echo = datagram[found].ToArray();
                if (ParseAck(datagram, sequence) is { } ack)
                    return (ack, echo);
            }
        }
        finally
        {
            Libc.close(fd);
        }
    }

    /// <summary>
    /// Sends a dump request (NLM_F_DUMP) and reads the answer to its end: every message of it, header included. A dump that the table changed under
    /// (NLM_F_DUMP_INTR) may have missed an entry, so it is asked for again, a few times.
    /// </summary>
    internal static List<byte[]> Dump(byte[] request, uint sequence, string what)
    {
        for (var attempt = 1; ; attempt++)
        {
            var messages = DumpOnce(request, sequence, what, out var interrupted);
            if (!interrupted || attempt == 5)
                return messages;
        }
    }

    private static List<byte[]> DumpOnce(byte[] request, uint sequence, string what, out bool interrupted)
    {
        int fd = Libc.socket(Libc.AF_NETLINK, Libc.SOCK_RAW | Libc.SOCK_CLOEXEC, Libc.NETLINK_ROUTE);
        if (fd < 0)
            throw new IOException($"socket(AF_NETLINK) failed with errno {Marshal.GetLastPInvokeError()}.");
        try
        {
            Configure(fd);

            fixed (byte* p = request)
            {
                if (Libc.send(fd, p, (nuint)request.Length, 0) < 0)
                    throw new IOException($"send({what}) failed with errno {Marshal.GetLastPInvokeError()}.");
            }

            interrupted = false;
            var messages = new List<byte[]>();
            // The kernel fills a dump's datagrams to what recv offers, up to 32 KiB.
            var reply = new byte[65536];
            while (true)
            {
                nint received;
                fixed (byte* p = reply)
                    received = Libc.recv(fd, p, (nuint)reply.Length, 0);
                if (received < 0)
                {
                    int errno = Marshal.GetLastPInvokeError();
                    if (errno == EINTR) continue;
                    throw new IOException($"recv(netlink) of {what} failed with errno {errno}.");
                }

                var datagram = reply.AsSpan(0, (int)received);
                for (int offset = 0; datagram.Length - offset >= NlMsgHdrLength;)
                {
                    var header = datagram[offset..];
                    uint length = BinaryPrimitives.ReadUInt32LittleEndian(header);
                    if (length < NlMsgHdrLength || length > datagram.Length - offset)
                        throw new InvalidDataException($"Malformed netlink message: length {length} at offset {offset} of a {datagram.Length}-byte reply.");

                    if (BinaryPrimitives.ReadUInt32LittleEndian(header[8..]) == sequence)
                    {
                        ushort type = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
                        interrupted |= (BinaryPrimitives.ReadUInt16LittleEndian(header[6..]) & NetUapi.NLM_F_DUMP_INTR) != 0;
                        if (type == NetUapi.NLMSG_DONE)
                            return messages;
                        if (type == NLMSG_ERROR && ParseAck(header[..(int)length], sequence) is { Errno: not 0 } error)
                            throw new BpfException($"{what} failed with errno {error.Errno}" + (error.Message is null ? "." : $": {error.Message}."), error.Errno);
                        messages.Add(header[..(int)length].ToArray());
                    }

                    offset += Align4((int)length);
                }
            }
        }
        finally
        {
            Libc.close(fd);
        }
    }

    /// <summary>The first message of <paramref name="type"/> with sequence number
    /// <paramref name="sequence"/> in a datagram, header included, or null.</summary>
    internal static ReadOnlySpan<byte> FindMessageOrEmpty(ReadOnlySpan<byte> datagram, uint sequence, ushort type)
        => FindMessage(datagram, sequence, type) is { } range ? datagram[range] : default;

    private static Range? FindMessage(ReadOnlySpan<byte> datagram, uint sequence, ushort type)
    {
        int offset = 0;
        while (datagram.Length - offset >= NlMsgHdrLength)
        {
            var header = datagram[offset..];
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(header);
            if (length < NlMsgHdrLength || length > datagram.Length - offset)
                return null;
            if (BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) == type &&
                BinaryPrimitives.ReadUInt32LittleEndian(header[8..]) == sequence)
                return offset..(offset + (int)length);
            offset += Align4((int)length);
        }
        return null;
    }

    /// <summary>Binds the socket to the kernel and asks for the acks to carry the
    /// kernel's error text. Both options are best effort: without them (pre-4.3 /
    /// pre-4.12) acks still arrive, just echoing more and explaining less.</summary>
    private static void Configure(int fd)
    {
        // struct sockaddr_nl { u16 family; u16 pad; u32 pid; u32 groups; }, pid 0 = let
        // the kernel assign one.
        byte* address = stackalloc byte[12];
        new Span<byte>(address, 12).Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(new Span<byte>(address, 2), Libc.AF_NETLINK);
        if (Libc.bind(fd, address, 12) < 0)
            throw new IOException($"bind(AF_NETLINK) failed with errno {Marshal.GetLastPInvokeError()}.");

        int on = 1;
        Libc.setsockopt(fd, Libc.SOL_NETLINK, Libc.NETLINK_EXT_ACK, &on, sizeof(int));
        Libc.setsockopt(fd, Libc.SOL_NETLINK, Libc.NETLINK_CAP_ACK, &on, sizeof(int));

        // rtnetlink answers synchronously, so this only guards against a hang that
        // would otherwise be silent: struct timeval { long sec; long usec; }.
        long* timeout = stackalloc long[2] { 10, 0 };
        Libc.setsockopt(fd, Libc.SOL_SOCKET, Libc.SO_RCVTIMEO, timeout, 2 * sizeof(long));
    }

    private static void WriteAttrHeader(Span<byte> destination, int length, int type)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(destination, (ushort)length);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[2..], (ushort)type);
    }

    internal static int Align4(int length) => (length + 3) & ~3;
}
