using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The structures a helper takes on the program's stack (<c>Nbpf.Kernel.Structs</c>, generated from the UAPI header): a tunnel's key, a route lookup's
/// parameters, a next hop, a socket's addresses, an IPsec state, and the ids of a thread in its namespace; each with the helper it is for, with the whole
/// type and with the size the program gives.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class HelperStructures
{
    [MaxEntries(32)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction SetTunnel(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        key.TunnelId = 42;
        key.RemoteIpv4 = 0x0A000002; // 10.0.0.2: the helper takes these two in host order
        key.LocalIpv4 = 0x0A000001;
        key.TunnelTtl = 64;
        Store(0, (ulong)Bpf.SkbSetTunnelKey(skb, in key, SkbSetTunnelKeyFlags.ZeroCsumTx));
        // What a kernel before 5.19 takes: the key up to the local address.
        Store(1, (ulong)Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, SkbSetTunnelKeyFlags.ZeroCsumTx));
        key.RemoteIpv6[3] = 1;
        Store(2, (ulong)Bpf.SkbSetTunnelKey(skb, in key, SkbSetTunnelKeyFlags.TuninfoIpv6));
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction GetTunnel(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        if (Bpf.SkbGetTunnelKey(skb, ref key, default) == 0)
            Store(3, key.LocalIpv4);
        if (Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, default) == 0)
        {
            Store(4, key.TunnelId);
            Store(5, key.RemoteIpv4);
        }

        return TcAction.Ok;
    }

    [Tc]
    public static TcAction Route(SkBuffContext skb)
    {
        BpfFibLookup route = default;
        route.Family = 2; // AF_INET
        route.L4Protocol = IpProto.Udp;
        route.Sport = 1000;
        route.Dport = 4789;
        route.TotLen = 100;
        route.Ifindex = skb.IngressIfindex;
        route.Ipv4Src = 0x0A000001;
        route.Ipv4Dst = 0x0A000002;
        if (Bpf.FibLookup(skb, ref route, 0) != 0)
            return TcAction.Ok;

        Store(6, route.Ifindex);
        Store(7, route.Ipv4Dst);
        Store(8, route.Smac[5]);
        Store(9, route.Dmac[0]);

        BpfRedirNeigh hop = default;
        hop.NhFamily = 2;
        hop.Ipv4Nh = route.Ipv4Dst;
        return (TcAction)Bpf.RedirectNeigh(route.Ifindex, in hop, default);
    }

    [Tc]
    public static TcAction Neighbour(SkBuffContext skb)
    {
        // A size of 0: no next hop is given, and the kernel takes the packet's.
        BpfRedirNeigh none = default;
        return (TcAction)Bpf.RedirectNeigh(skb.Ifindex, in none, 0, default);
    }

    [Xdp]
    public static XdpAction RouteFrame(XdpContext ctx)
    {
        BpfFibLookup route = default;
        route.Family = 10; // AF_INET6
        route.Ifindex = ctx.IngressIfindex;
        route.Ipv6Src[3] = 1;
        route.Ipv6Dst[3] = 2;
        if (Bpf.FibLookup(ctx, ref route, 64, 0) == 0)
            Store(10, route.Ifindex);
        return XdpAction.Pass;
    }

    [Tc]
    public static TcAction Sockets(SkBuffContext skb)
    {
        BpfSockTuple tuple = default;
        tuple.Ipv4.Saddr = 0x7F000001;
        tuple.Ipv4.Daddr = 0x7F000001;
        tuple.Ipv4.Sport = 1000;
        tuple.Ipv4.Dport = 80;

        // The member says the family: 12 bytes are an IPv4 tuple, 36 an IPv6 one.
        var tcp = Bpf.SkLookupTcp(skb, in tuple.Ipv4, ulong.MaxValue /* BPF_F_CURRENT_NETNS */, 0);
        if (!tcp.IsNull)
        {
            Store(11, tcp.SrcPort);
            Bpf.SkRelease(tcp);
        }

        var common = Bpf.SkcLookupTcp(skb, in tuple, 12, ulong.MaxValue, 0);
        if (!common.IsNull)
        {
            Store(12, common.State);
            Bpf.SkRelease(common);
        }

        BpfSockTuple other = default;
        other.Ipv6.Saddr[3].Value = 1;
        other.Ipv6.Daddr[3].Value = 1;
        other.Ipv6.Dport = 53;
        var udp = Bpf.SkLookupUdp(skb, in other.Ipv6, ulong.MaxValue, 0);
        if (!udp.IsNull)
        {
            Store(13, udp.SrcPort);
            Bpf.SkRelease(udp);
        }

        return TcAction.Ok;
    }

    [Tc]
    public static TcAction Ipsec(SkBuffContext skb)
    {
        BpfXfrmState state = default;
        if (Bpf.SkbGetXfrmState(skb, 0, ref state, 0) == 0)
        {
            Store(14, state.Spi);
            Store(15, state.RemoteIpv4);
        }

        return TcAction.Ok;
    }

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Namespaced(TracepointContext ctx)
    {
        BpfPidnsInfo ids = default;
        if (Bpf.GetNsCurrentPidTgid(0, 0, ref ids) == 0)
        {
            Store(16, ids.Pid);
            Store(17, ids.Tgid);
        }

        return 0;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }
}
