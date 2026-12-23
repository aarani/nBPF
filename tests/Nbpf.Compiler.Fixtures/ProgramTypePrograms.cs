using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The programs on a cgroup's sockets and calls, one per hook family. Each does something a test can see from user space, or writes down in <c>seen</c> what it was told.
/// </summary>
[BpfObject]
public static partial class CgroupPrograms
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    private static void Count(uint slot)
    {
        var count = seen.Lookup(slot);
        if (!count.IsNull)
            count.Value += 1;
    }

    /// <summary>Drops the UDP packets sent to port 9 (discard), and counts what it saw.</summary>
    [CgroupSkb(CgroupSkbHook.Egress)]
    public static int Egress(SkBuffContext ctx)
    {
        Count(0);
        byte protocol = 0;
        ushort port = 0;
        Bpf.SkbLoadBytes(ctx, 9, ref protocol);
        Bpf.SkbLoadBytes(ctx, 22, ref port);
        return protocol == 17 && NetworkOrder.ToHost(port) == 9 ? 0 : 1;
    }

    [CgroupSock(CgroupSockHook.Create)]
    public static int Create(SockContext ctx)
    {
        Count(1);
        // AF_INET sockets get a priority, which SO_PRIORITY shows.
        if (ctx.Family == 2)
            ctx.Priority = 6;
        return 1;
    }

    /// <summary>A connect to port 4000 goes to 4001 instead; a connect to port 4002 is refused.</summary>
    [CgroupSockAddr(CgroupSockAddrHook.Connect4)]
    public static int Connect(SockAddrContext ctx)
    {
        Count(2);
        var port = NetworkOrder.ToHost((ushort)ctx.UserPort);
        if (port == 4000)
            ctx.UserPort = NetworkOrder.ToNetwork((ushort)4001);
        return port == 4002 ? 0 : 1;
    }

    /// <summary>Refuses <c>/dev/urandom</c> (the character device 1, 9) and allows every other node.</summary>
    [CgroupDevice]
    public static int Device(CgroupDevContext ctx)
    {
        var type = (DeviceType)(ctx.AccessType & 0xFFFF);
        return type == DeviceType.Char && ctx.Major == 1 && ctx.Minor == 9 ? 0 : 1;
    }

    /// <summary>Refuses writes to sysctls and counts the reads.</summary>
    [CgroupSysctl]
    public static int Sysctl(SysctlContext ctx)
    {
        if (ctx.Write != 0)
            return 0;
        Count(3);
        return 1;
    }

    /// <summary>Reads the option a process sets: a mark (SOL_SOCKET, SO_MARK) of 0xBAD is refused.</summary>
    [CgroupSockopt(CgroupSockoptHook.Set)]
    public static int SetOption(SockoptContext ctx)
    {
        if (ctx.Level != 1 || ctx.Optname != 36)
            return 1;
        if (!ctx.Packet.TryRead(0, out uint mark))
            return 1;
        return mark == 0xBAD ? 0 : 1;
    }
}

/// <summary>The programs of the TCP stack and of sockets: what they are told, and their verdicts.</summary>
[BpfObject]
public static partial class SocketPrograms
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    /// <summary>The sockets the message and verdict programs are attached to.</summary>
#pragma warning disable CS0169 // the programs are attached to the map; none reads it
    [MaxEntries(2)] static SockMap sockets;
#pragma warning restore CS0169

    private static void Set(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [SockOps]
    public static int Events(SockOpsContext ctx)
    {
        if ((SockOpsOp)ctx.Op == SockOpsOp.ActiveEstablishedCb)
            Set(0, ctx.RemotePort);
        return 1;
    }

    [SkMsg]
    public static SkAction Message(SkMsgContext ctx)
    {
        Set(1, ctx.Size);
        return SkAction.Pass;
    }

    [SkSkb(SkSkbHook.StreamParser)]
    public static int Parse(SkBuffContext ctx) => (int)ctx.Len;

    [SkSkb(SkSkbHook.StreamVerdict)]
    public static SkAction Verdict(SkBuffContext ctx)
    {
        Set(3, ctx.Len);
        return ctx.Len > 1024 ? SkAction.Drop : SkAction.Pass;
    }

    [SkReuseport]
    public static SkAction Choose(SkReuseportContext ctx)
    {
        Set(2, ctx.IpProtocol);
        return SkAction.Pass;
    }

    [SkLookup]
    public static SkAction Lookup(SkLookupContext ctx)
    {
        if (ctx.LocalPort == 4100)
            return SkAction.Drop;
        return SkAction.Pass;
    }
}

/// <summary>A reuseport program that also says where the connections of a closing listener go: an object of its own, as kernels before 5.14 refuse it.</summary>
[BpfObject]
public static partial class MigratePrograms
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    /// <summary>Leaves the choice to the kernel, and counts the times it was asked.</summary>
    [SkReuseport(Migrate = true)]
    public static SkAction Move(SkReuseportContext ctx)
    {
        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value += 1;
        return SkAction.Pass;
    }
}

/// <summary>The programs on packets outside XDP and tc.</summary>
[BpfObject]
public static partial class PacketProgramTypes
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    [SocketFilter]
    public static int Filter(SkBuffContext ctx)
    {
        byte first = 0;
        Bpf.SkbLoadBytes(ctx, 0, ref first);
        return first == 0xFF ? 0 : (int)ctx.Len;
    }

    [FlowDissector]
    public static BpfRetCode Dissect(SkBuffContext ctx)
    {
        var keys = ctx.FlowKeys;
        keys.Nhoff = 14;
        keys.Thoff = 34;
        keys.AddrProto = EtherType.Ip;
        keys.IpProto = (byte)IpProto.Udp;
        keys.Sport = NetworkOrder.ToNetwork((ushort)1234);
        return BpfRetCode.Ok;
    }

    [Lwt(LwtHook.Xmit)]
    public static BpfRetCode Transmit(SkBuffContext ctx)
    {
        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value += 1;
        return ctx.Len > 2000 ? BpfRetCode.Drop : BpfRetCode.Ok;
    }
}

/// <summary>The infrared decoder, an object of its own: kernels without <c>CONFIG_BPF_LIRC_MODE2</c> refuse it.</summary>
[BpfObject]
public static partial class LircPrograms
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    /// <summary>Counts the pulses.</summary>
    [LircMode2]
    public static int Decode(LircContext ctx)
    {
        var count = seen.Lookup(0);
        if (!count.IsNull && (LircMode2)(ctx.Sample & (uint)LircMode2.Mask) == LircMode2.Pulse)
            count.Value += 1;
        return 0;
    }
}

/// <summary>A netfilter program: it reads the hook's state and the packet through the pointers it is given.</summary>
[BpfObject]
public static partial class NetfilterPrograms
{
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [Netfilter]
    public static NfVerdict Filter(KPtr<Vmlinux.NfHookState> state, KPtr<Vmlinux.SkBuff> skb)
    {
        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value += skb.Len;

        // The datagram the defragmentation test sends in pieces, whole: 20 bytes of IPv4 header, 8 of UDP and 4000 of data.
        if (skb.Len == 4028)
        {
            var whole = seen.Lookup(1);
            if (!whole.IsNull)
                whole.Value += 1;
        }

        // Drops what is sent (the local output hook), and accepts at the others.
        return state.Hook == 3 ? NfVerdict.Drop : NfVerdict.Accept;
    }
}
