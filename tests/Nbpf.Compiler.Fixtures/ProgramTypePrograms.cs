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
        if (!ctx.OptionValue.TryRead(0, out uint mark))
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
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    /// <summary>Leaves the choice to the kernel, counts the times it was asked, and writes down the family of the connection that is moving.</summary>
    [SkReuseport(Migrate = true)]
    public static SkAction Move(SkReuseportContext ctx)
    {
        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value += 1;

        // Null where a new connection is choosing its listener, which is no migration.
        var migrating = ctx.MigratingSk;
        if (!migrating.IsNull)
        {
            var family = seen.Lookup(1);
            if (!family.IsNull)
                family.Value = migrating.Family;
        }

        return SkAction.Pass;
    }
}

/// <summary>The socket maps' verdicts: an <c>sk_skb</c> program sends what a socket receives to a socket of a sockmap, or of a sockhash.</summary>
[BpfObject]
public static partial class SocketVerdicts
{
    [MaxEntries(4)] static SockMap socks;
    [MaxEntries(4)] static SockHash<ulong> named;

    [SkSkb(SkSkbHook.StreamVerdict)]
    public static SkAction Verdict(SkBuffContext ctx)
    {
        ulong name = 42;
        if (socks.Redirect(ctx, 0, RedirectFlags.Ingress) == SkAction.Pass)
            return named.Redirect(ctx, in name);
        return SkAction.Pass;
    }
}

/// <summary>
/// The sockets, addresses and bytes that contexts give: each program writes down in <c>seen</c> what it read, at a slot of its own, for the test to compare with
/// what it did.
/// </summary>
[BpfObject]
public static partial class ContextAccessorPrograms
{
    [MaxEntries(16)] static ArrayMap<uint, ulong> seen;

    /// <summary>The sockets the message program is attached to.</summary>
#pragma warning disable CS0169 // the program is attached to the map; nothing reads it
    [MaxEntries(2)] static SockMap sockets;
#pragma warning restore CS0169

    private static void Set(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    /// <summary>The last words of the addresses of the connected IPv6 socket a packet is sent on.</summary>
    [CgroupSkb(CgroupSkbHook.Egress)]
    public static int Addresses(SkBuffContext ctx)
    {
        if (ctx.Family == 10) // AF_INET6
        {
            Set(0, ctx.RemoteIp6(3));
            Set(1, ctx.LocalIp6(3));
        }

        return 1;
    }

    /// <summary>A connect to <c>::2</c>, which no interface has, goes to <c>::1</c> instead.</summary>
    [CgroupSockAddr(CgroupSockAddrHook.Connect6)]
    public static int Connect6(SockAddrContext ctx)
    {
        var sk = ctx.Sk;
        if (!sk.IsNull)
        {
            Set(2, sk.Family);
            Set(3, sk.Protocol);
        }

        if (ctx.UserIp6(0) == 0 && ctx.UserIp6(1) == 0 && ctx.UserIp6(2) == 0 && ctx.UserIp6(3) == NetworkOrder.ToNetwork(2u))
            ctx.SetUserIp6(3, NetworkOrder.ToNetwork(1u));
        return 1;
    }

    /// <summary>
    /// At the connection's establishment: the source port in the header of the peer's SYN-ACK, its socket, and the union that <c>args</c>, <c>reply</c> and
    /// <c>replylong</c> are, read back through each of its names.
    /// </summary>
    [SockOps]
    public static int Established(SockOpsContext ctx)
    {
        if ((SockOpsOp)ctx.Op != SockOpsOp.ActiveEstablishedCb)
            return 1;

        if (ctx.Headers.TryRead(0, out ushort source))
            Set(4, NetworkOrder.ToHost(source));
        var sk = ctx.Sk;
        if (!sk.IsNull)
            Set(5, sk.Family);

        ctx.Reply = 0x1234;
        Set(6, ctx.Args(0));
        Set(7, ctx.Replylong(0));
        Set(8, ctx.Args(3) + ctx.Replylong(1));
        return 1;
    }

    [SkMsg]
    public static SkAction Message(SkMsgContext ctx)
    {
        var sk = ctx.Sk;
        if (!sk.IsNull)
            Set(9, sk.Family);
        return SkAction.Pass;
    }

    /// <summary>No socket is selected before a program assigns one.</summary>
    [SkLookup]
    public static SkAction Selected(SkLookupContext ctx)
    {
        var sk = ctx.Sk;
        if (sk.IsNull)
            Set(10, 1);
        else
            Set(11, sk.Family);
        return SkAction.Pass;
    }

    /// <summary>The socket of a <c>setsockopt</c> of <c>SO_MARK</c>, and the value through the raw pointers.</summary>
    [CgroupSockopt(CgroupSockoptHook.Set)]
    public static unsafe int Option(SockoptContext ctx)
    {
        if (ctx.Level != 1 || ctx.Optname != 36)
            return 1;

        var sk = ctx.Sk;
        if (!sk.IsNull)
            Set(12, sk.Family);
        byte* value = ctx.Optval;
        if (value + sizeof(uint) <= ctx.OptvalEnd)
            Set(13, *(uint*)value);
        return 1;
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
