using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>An IPv4 socket address, <c>struct sockaddr_in</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SocketAddress4
{
    public ushort Family;
    public ushort Port;
    public uint Address;
    public ulong Zero;
}

[InlineArray(32)]
public struct SysctlText
{
    private byte _first;
}

/// <summary>One byte of text, for a write of a single digit.</summary>
[InlineArray(1)]
public struct SysctlDigit
{
    private byte _first;
}

/// <summary>A TCP option of a kind nobody has been assigned: kind, length and two bytes of data.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TcpOption
{
    public byte Kind;
    public byte Length;
    public ushort Data;
}

/// <summary>An IPv4 header with no options and a UDP header, for a lightweight tunnel to push.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Ipv4Header
{
    public byte VersionAndLength;
    public byte Tos;
    public ushort TotalLength;
    public ushort Id;
    public ushort Fragment;
    public byte Ttl;
    public byte Protocol;
    public ushort Checksum;
    public uint Source;
    public uint Destination;
    public ushort SourcePort;
    public ushort DestinationPort;
    public ushort UdpLength;
    public ushort UdpChecksum;
}

/// <summary>The helpers of the cgroup programs: socket options and addresses from inside a connect, and the text of a sysctl.</summary>
[BpfObject]
public static partial class CgroupHelpers
{
    [MaxEntries(8)] static ArrayMap<uint, long> seen;

    private static void Set(uint slot, long value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    /// <summary>Binds a connecting socket to 127.0.0.2, gives it priority 5 and reads the priority back.</summary>
    [CgroupSockAddr(CgroupSockAddrHook.Connect4)]
    public static int Connect(SockAddrContext ctx)
    {
        SocketAddress4 source = default;
        source.Family = 2;
        source.Address = NetworkOrder.ToNetwork(0x7F000002u);
        Set(0, Bpf.Bind(ctx, in source));
        int priority = 5;
        Set(1, Bpf.Setsockopt(ctx, SockOptLevel.Socket, SocketOption.Priority, in priority));
        int read = 0;
        Set(2, Bpf.Getsockopt(ctx, SockOptLevel.Socket, SocketOption.Priority, ref read));
        Set(3, read);
        return 1;
    }

    /// <summary>Notes the name and the value of a sysctl, and turns every write of one into a write of 7.</summary>
    [CgroupSysctl]
    public static int Sysctl(SysctlContext ctx)
    {
        SysctlText name = default;
        Set(4, Bpf.SysctlGetName(ctx, ref name, SysctlGetNameFlags.SysctlBaseName));
        SysctlText current = default;
        Set(5, Bpf.SysctlGetCurrentValue(ctx, ref current));
        if (ctx.Write != 0)
        {
            SysctlText written = default;
            Set(6, Bpf.SysctlGetNewValue(ctx, ref written));
            SysctlDigit seven = default; // the new value is as long as the buffer
            seven[0] = (byte)'7';
            Set(7, Bpf.SysctlSetNewValue(ctx, in seven));
        }

        return 1;
    }
}

/// <summary>Socket options set and read back by a sockops program and by a cgroup/setsockopt one, whose helpers take the context's socket.</summary>
[BpfObject]
public static partial class SocketOptionHelpers
{
    [MaxEntries(6)] static ArrayMap<uint, long> seen;

    private static void Set(uint slot, long value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    /// <summary>Gives each connection its cgroup makes priority 4, and reads it back.</summary>
    [SockOps]
    public static int Prioritize(SockOpsContext ctx)
    {
        if ((SockOpsOp)ctx.Op != SockOpsOp.ActiveEstablishedCb)
            return 1;
        int priority = 4;
        Set(0, Bpf.Setsockopt(ctx, SockOptLevel.Socket, SocketOption.Priority, in priority));
        int read = 0;
        Set(1, Bpf.Getsockopt(ctx, SockOptLevel.Socket, SocketOption.Priority, ref read));
        Set(2, read);
        return 1;
    }

    /// <summary>When a process turns keepalive on, gives that socket priority 6 as well, and reads it back.</summary>
    [CgroupSockopt(CgroupSockoptHook.Set)]
    public static int OnKeepalive(SockoptContext ctx)
    {
        if (ctx.Level != SockOptLevel.Socket || ctx.Optname != SocketOption.Keepalive)
            return 1;
        var socket = ctx.Sk;
        if (socket.IsNull)
            return 1;
        int priority = 6;
        Set(3, Bpf.Setsockopt(socket, SockOptLevel.Socket, SocketOption.Priority, in priority));
        int read = 0;
        Set(4, Bpf.Getsockopt(socket, SockOptLevel.Socket, SocketOption.Priority, ref read));
        Set(5, read);
        return 1;
    }
}

/// <summary>A sockops program that writes a TCP option into what its connections send and reads it from what they receive.</summary>
[BpfObject]
public static partial class SockOpsHelpers
{
    [MaxEntries(1)] static ArrayMap<uint, long> seen;

    [SockOps]
    public static int Options(SockOpsContext ctx)
    {
        var op = (SockOpsOp)ctx.Op;
        if (op == SockOpsOp.ActiveEstablishedCb || op == SockOpsOp.PassiveEstablishedCb)
            Bpf.SockOpsCbFlagsSet(ctx, SockOpsCbFlags.WriteHdrOptCbFlag | SockOpsCbFlags.ParseAllHdrOptCbFlag);
        else if (op == SockOpsOp.HdrOptLenCb)
            Bpf.ReserveHdrOpt(ctx, 4, 0);
        else if (op == SockOpsOp.WriteHdrOptCb)
        {
            TcpOption option = default;
            option.Kind = 200;
            option.Length = 4;
            option.Data = 0x1234;
            Bpf.StoreHdrOpt(ctx, in option, 0);
        }
        else if (op == SockOpsOp.ParseHdrOptCb)
        {
            TcpOption option = default;
            option.Kind = 200; // searched by its kind, with no length
            var length = Bpf.LoadHdrOpt(ctx, ref option, 0);
            var found = seen.Lookup(0);
            if (!found.IsNull && length == 4)
                found.Value = option.Data;
        }

        return 1;
    }
}

/// <summary>
/// The helpers of a sk_msg program, each program with something the receiving end can see: what a send of <c>abcdefgh</c> becomes, how many times the
/// program ran for it, and what it was given each time.
/// </summary>
[BpfObject]
public static partial class MessageHelpers
{
#pragma warning disable CS0169 // the host fills it, and the programs are attached to it
    [MaxEntries(1)] static SockMap socks;
#pragma warning restore CS0169

    /// <summary>How many times a program ran, then the size of the message each of the first three times.</summary>
    [MaxEntries(4)] static ArrayMap<uint, long> seen;

    private static void Note(uint size)
    {
        var runs = seen.Lookup(0);
        if (runs.IsNull)
            return;
        var run = (uint)runs.Value;
        runs.Value = run + 1;
        var entry = seen.Lookup(run + 1);
        if (!entry.IsNull)
            entry.Value = size;
    }

    /// <summary>Takes two bytes off the front, puts two in their place and writes into them, and into the fifth: <c>&gt;&gt;cd!fgh</c>.</summary>
    [SkMsg]
    public static SkAction Reshape(SkMsgContext ctx)
    {
        if (Bpf.MsgPopData(ctx, 0, 2, 0) != 0)
            return SkAction.Drop;
        if (Bpf.MsgPushData(ctx, 0, 2, 0) != 0)
            return SkAction.Drop;
        // The two new bytes and two old ones, in one piece.
        if (Bpf.MsgPullData(ctx, 0, 4, 0) != 0)
            return SkAction.Drop;
        var front = ctx.Packet;
        if (!front.Has<ushort>(0))
            return SkAction.Drop;
        front.RefAt<ushort>(0) = 0x3E3E; // ">>"
        if (Bpf.MsgPullData(ctx, 4, 5, 0) != 0)
            return SkAction.Drop;
        var fifth = ctx.Packet;
        if (!fifth.Has<byte>(0))
            return SkAction.Drop;
        fifth.RefAt<byte>(0) = (byte)'!';
        return SkAction.Pass;
    }

    /// <summary>Gives its verdict for four bytes at a time.</summary>
    [SkMsg]
    public static SkAction FourAtATime(SkMsgContext ctx)
    {
        Note(ctx.Size);
        Bpf.MsgApplyBytes(ctx, 4);
        return SkAction.Pass;
    }

    /// <summary>Holds what is sent until there are eight bytes of it.</summary>
    [SkMsg]
    public static SkAction WaitForEight(SkMsgContext ctx)
    {
        Note(ctx.Size);
        if (ctx.Size < 8)
            Bpf.MsgCorkBytes(ctx, 8);
        return SkAction.Pass;
    }
}

/// <summary>The helpers of the lightweight tunnel programs.</summary>
[BpfObject]
public static partial class TunnelHelpers
{
    [MaxEntries(4)] static ArrayMap<uint, long> seen;

    private static void Set(uint slot, long value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    /// <summary>Wraps what is sent in UDP to 127.0.0.1, port 4545, and has the packet routed again.</summary>
    [Lwt(LwtHook.Xmit)]
    public static BpfRetCode Encapsulate(SkBuffContext ctx)
    {
        Ipv4Header outer = default;
        outer.VersionAndLength = 0x45;
        outer.TotalLength = NetworkOrder.ToNetwork((ushort)(ctx.Len + 28));
        outer.SourcePort = NetworkOrder.ToNetwork((ushort)4545);
        outer.DestinationPort = NetworkOrder.ToNetwork((ushort)4545);
        outer.UdpLength = NetworkOrder.ToNetwork((ushort)(ctx.Len + 8));
        outer.Ttl = 64;
        outer.Protocol = 17; // UDP, whose checksum IPv4 lets be 0
        outer.Source = NetworkOrder.ToNetwork(0x7F000001u);
        outer.Destination = NetworkOrder.ToNetwork(0x7F000001u);
        var pushed = Bpf.LwtPushEncap(ctx, LwtEncapMode.Ip, in outer);
        Set(0, pushed);
        return pushed == 0 ? BpfRetCode.LwtReroute : BpfRetCode.Drop;
    }
}

/// <summary>A TLV of a segment routing header that only pads (PadN, type 4): six bytes of zeros after its type and length.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PaddingTlv
{
    public byte Type;
    public byte Length;
    public ushort First;
    public uint Rest;
}

/// <summary>An IPv6 address, as <c>struct in6_addr</c> holds it.</summary>
[InlineArray(16)]
public struct Address6
{
    private byte _first;
}

/// <summary>
/// The helpers of the SRv6 End.BPF behaviour. Offsets are from the IPv6 header: the segment routing header starts at 40, and with two segments its TLVs
/// would start at 80. What the helper answered is kept, plus one.
/// </summary>
[BpfObject]
public static partial class SegmentRoutingHelpers
{
    [MaxEntries(1)] static ArrayMap<uint, long> seen;

    private static void Note(long answer)
    {
        var entry = seen.Lookup(0);
        if (!entry.IsNull)
            entry.Value = answer + 1;
    }

    /// <summary>Writes the header's tag.</summary>
    [Lwt(LwtHook.Seg6Local)]
    public static BpfRetCode Tag(SkBuffContext ctx)
    {
        ushort tag = 0x1234;
        Note(Bpf.LwtSeg6StoreBytes(ctx, 46, in tag));
        return BpfRetCode.Ok;
    }

    /// <summary>Makes room for a TLV of eight bytes after the segments and fills it.</summary>
    [Lwt(LwtHook.Seg6Local)]
    public static BpfRetCode Pad(SkBuffContext ctx)
    {
        var grown = Bpf.LwtSeg6AdjustSrh(ctx, 80, 8);
        if (grown != 0)
        {
            Note(grown);
            return BpfRetCode.Drop;
        }

        PaddingTlv padding = default;
        padding.Type = 4;
        padding.Length = 6;
        Note(Bpf.LwtSeg6StoreBytes(ctx, 80, in padding));
        return BpfRetCode.Ok;
    }

    /// <summary>Sends the packet to the next hop of fd00:214:3::3, whatever its destination (the End.X behaviour).</summary>
    [Lwt(LwtHook.Seg6Local)]
    public static BpfRetCode CrossConnect(SkBuffContext ctx)
    {
        Address6 next = default;
        next[0] = 0xfd;
        next[2] = 0x02;
        next[3] = 0x14;
        next[5] = 0x03;
        next[15] = 0x03;
        var answer = Bpf.LwtSeg6Action(ctx, Seg6LocalAction.EndX, in next);
        Note(answer);
        return answer == 0 ? BpfRetCode.Redirect : BpfRetCode.Drop;
    }
}

/// <summary>The helpers of the infrared programs, an object of their own: kernels without <c>CONFIG_BPF_LIRC_MODE2</c> refuse it.</summary>
[BpfObject]
public static partial class LircHelpers
{
    [MaxEntries(4)] static ArrayMap<uint, long> seen;

    private static void Set(uint slot, long value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [LircMode2]
    public static int Keys(LircContext ctx)
    {
        if ((LircMode2)(ctx.Sample & (uint)LircMode2.Mask) != LircMode2.Pulse)
            return 0;
        Set(1, Bpf.RcKeydown(ctx, RcProtocol.Other, 0x42, 0) + 1);
        Set(2, Bpf.RcRepeat(ctx) + 1);
        Set(3, Bpf.RcPointerRel(ctx, 1, 1) + 1);
        return 0;
    }
}
