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
        Set(1, Bpf.Setsockopt(ctx, 1, 12, in priority)); // SOL_SOCKET, SO_PRIORITY
        int read = 0;
        Set(2, Bpf.Getsockopt(ctx, 1, 12, ref read));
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

/// <summary>The helpers of a sk_msg program, which shape what a send gives to the verdict.</summary>
[BpfObject]
public static partial class MessageHelpers
{
    [SkMsg]
    public static SkAction Shape(SkMsgContext ctx)
    {
        Bpf.MsgApplyBytes(ctx, 8);
        Bpf.MsgCorkBytes(ctx, 0);
        if (Bpf.MsgPullData(ctx, 0, 4, 0) != 0)
            return SkAction.Drop;
        Bpf.MsgPushData(ctx, 0, 2, 0);
        Bpf.MsgPopData(ctx, 0, 2, 0);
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
        var pushed = Bpf.LwtPushEncap(ctx, 2, in outer); // BPF_LWT_ENCAP_IP
        Set(0, pushed);
        return pushed == 0 ? BpfRetCode.LwtReroute : BpfRetCode.Drop;
    }

    [Lwt(LwtHook.Seg6Local)]
    public static BpfRetCode SegmentRouting(SkBuffContext ctx)
    {
        uint word = 0;
        Bpf.LwtSeg6StoreBytes(ctx, 40, in word);
        Bpf.LwtSeg6Action(ctx, 1, in word);
        return BpfRetCode.Ok;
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
        Set(1, Bpf.RcKeydown(ctx, 1, 0x42, 0) + 1);
        Set(2, Bpf.RcRepeat(ctx) + 1);
        Set(3, Bpf.RcPointerRel(ctx, 1, 1) + 1);
        return 0;
    }
}
