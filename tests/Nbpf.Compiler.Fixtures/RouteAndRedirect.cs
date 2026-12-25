using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What the host asks of the programs of <see cref="RouteAndRedirect"/>: slot 0 of <c>request</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct RouteRequest
{
    /// <summary>The interface the lookup is for; 0 is the one the packet arrived on.</summary>
    public uint Ifindex;

    public FibLookupFlags Flags;
    public uint Table;
    public uint Mark;

    /// <summary>Not 0: the lookup is given no length, so the kernel checks the packet's own against the MTU.</summary>
    public uint NoLength;

    /// <summary>The interface a redirect sends to.</summary>
    public uint Target;

    /// <summary>Not 0: <see cref="Hop"/> is the next hop of <c>bpf_redirect_neigh</c>. 0 passes none.</summary>
    public uint GiveHop;

    public BpfRedirNeigh Hop;

    /// <summary>The flags of the redirect helper, which the kernel has none of for these two.</summary>
    public uint RedirectFlags;
}

/// <summary>What the last packet's program got: slot 0 of <c>report</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct RouteReport
{
    /// <summary>What <c>bpf_fib_lookup</c> returned.</summary>
    public long Result;

    /// <summary>What the redirect helper returned.</summary>
    public long Verdict;

    /// <summary>How many of the test's packets the program has seen.</summary>
    public ulong Seen;

    // What the kernel left of the lookup's structure. The addresses are as the structure holds them: an IPv4 one is the first word.
    public uint Family;
    public uint Ifindex;
    public uint Mtu;
    public uint Metric;
    public Array4<uint> Source;
    public Array4<uint> Destination;
    public Array6<byte> SourceMac;
    public Array6<byte> DestinationMac;
    public ushort VlanProtocol;
    public ushort VlanTci;
}

/// <summary>
/// Routing and redirection from traffic control and XDP: a route lookup for the packet (<c>bpf_fib_lookup</c>), a redirect the kernel fills the layer 2 header
/// of (<c>bpf_redirect_neigh</c>), the two together as a datapath uses them, and a redirect into the namespace of a veth's peer
/// (<c>bpf_redirect_peer</c>). Only UDP to port <see cref="Port"/> is the test's: everything else passes, such as the neighbour discovery an interface
/// sends of its own.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class RouteAndRedirect
{
    public const ushort Port = 5005;

    // AF_INET and AF_INET6, which no UAPI header defines.
    private const byte Inet = 2, Inet6 = 10;

    [MaxEntries(1)] static ArrayMap<uint, RouteRequest> request;
    [MaxEntries(1)] static ArrayMap<uint, RouteReport> report;
    [MaxEntries(1)] static ArrayMap<uint, ulong> left;

    [Tc]
    public static TcAction Lookup(SkBuffContext skb)
    {
        BpfFibLookup route = default;
        if (!Read(skb.Packet, ref route))
            return TcAction.Ok;

        var ask = request.Lookup(0);
        var answer = report.Lookup(0);
        if (ask.IsNull || answer.IsNull)
            return TcAction.Shot;

        route.Ifindex = ask.Value.Ifindex != 0 ? ask.Value.Ifindex : skb.IngressIfindex;
        if ((ask.Value.Flags & FibLookupFlags.Tbid) != 0)
            route.Tbid = ask.Value.Table;
        if ((ask.Value.Flags & FibLookupFlags.Mark) != 0)
            route.Mark = ask.Value.Mark;
        if (ask.Value.NoLength != 0)
            route.TotLen = 0;

        answer.Value.Result = Bpf.FibLookup(skb, ref route, ask.Value.Flags);
        Record(ref route, ref answer.Value);
        answer.Value.Seen += 1;
        return TcAction.Shot;
    }

    [Xdp]
    public static XdpAction LookupXdp(XdpContext ctx)
    {
        BpfFibLookup route = default;
        if (!Read(ctx.Packet, ref route))
            return XdpAction.Pass;

        var ask = request.Lookup(0);
        var answer = report.Lookup(0);
        if (ask.IsNull || answer.IsNull)
            return XdpAction.Drop;

        route.Ifindex = ask.Value.Ifindex != 0 ? ask.Value.Ifindex : ctx.IngressIfindex;
        if ((ask.Value.Flags & FibLookupFlags.Tbid) != 0)
            route.Tbid = ask.Value.Table;
        if ((ask.Value.Flags & FibLookupFlags.Mark) != 0)
            route.Mark = ask.Value.Mark;
        if (ask.Value.NoLength != 0)
            route.TotLen = 0;

        answer.Value.Result = Bpf.FibLookup(ctx, ref route, ask.Value.Flags);
        Record(ref route, ref answer.Value);
        answer.Value.Seen += 1;
        return XdpAction.Drop;
    }

    [Tc]
    public static TcAction Neighbour(SkBuffContext skb)
    {
        BpfFibLookup packet = default;
        if (!Read(skb.Packet, ref packet))
            return TcAction.Ok;

        var ask = request.Lookup(0);
        var answer = report.Lookup(0);
        if (ask.IsNull || answer.IsNull)
            return TcAction.Shot;

        long verdict = ask.Value.GiveHop != 0
            ? Bpf.RedirectNeigh(ask.Value.Target, in ask.Value.Hop, ask.Value.RedirectFlags)
            : Bpf.RedirectNeigh(ask.Value.Target, in ask.Value.Hop, 0, ask.Value.RedirectFlags);
        answer.Value.Verdict = verdict;
        answer.Value.Seen += 1;
        return (TcAction)verdict;
    }

    [Tc]
    public static TcAction Forward(SkBuffContext skb)
    {
        BpfFibLookup route = default;
        if (!Read(skb.Packet, ref route))
            return TcAction.Ok;

        var answer = report.Lookup(0);
        if (answer.IsNull)
            return TcAction.Shot;

        route.Ifindex = skb.IngressIfindex;
        var result = (FibLookupResult)Bpf.FibLookup(skb, ref route, default);
        answer.Value.Result = (long)result;
        Record(ref route, ref answer.Value);
        answer.Value.Seen += 1;

        // With no neighbour entry yet, the route still says where the packet goes: bpf_redirect_neigh resolves the address.
        if (result != FibLookupResult.Success && result != FibLookupResult.NoNeigh)
            return TcAction.Shot;

        BpfRedirNeigh hop = default;
        hop.NhFamily = route.Family;
        if (route.Family == Inet)
            hop.Ipv4Nh = route.Ipv4Dst;
        else
        {
            hop.Ipv6Nh[0] = route.Ipv6Dst[0];
            hop.Ipv6Nh[1] = route.Ipv6Dst[1];
            hop.Ipv6Nh[2] = route.Ipv6Dst[2];
            hop.Ipv6Nh[3] = route.Ipv6Dst[3];
        }

        long verdict = Bpf.RedirectNeigh(route.Ifindex, in hop, 0);
        answer.Value.Verdict = verdict;
        return (TcAction)verdict;
    }

    [Tc]
    public static TcAction Peer(SkBuffContext skb)
    {
        BpfFibLookup packet = default;
        if (!Read(skb.Packet, ref packet))
            return TcAction.Ok;

        var ask = request.Lookup(0);
        var answer = report.Lookup(0);
        if (ask.IsNull || answer.IsNull)
            return TcAction.Shot;

        long verdict = Bpf.RedirectPeer(ask.Value.Target, ask.Value.RedirectFlags);
        answer.Value.Verdict = verdict;
        answer.Value.Seen += 1;
        return (TcAction)verdict;
    }

    /// <summary><c>bpf_redirect</c> to the same target, which sends the packet out of that interface: what <see cref="Peer"/> is told apart from.</summary>
    [Tc]
    public static TcAction Out(SkBuffContext skb)
    {
        BpfFibLookup packet = default;
        if (!Read(skb.Packet, ref packet))
            return TcAction.Ok;

        var ask = request.Lookup(0);
        if (ask.IsNull)
            return TcAction.Shot;

        return (TcAction)Bpf.Redirect(ask.Value.Target, default);
    }

    /// <summary>Counts the test's packets on their way out of an interface.</summary>
    [Tc]
    public static TcAction Leaving(SkBuffContext skb)
    {
        BpfFibLookup packet = default;
        if (!Read(skb.Packet, ref packet))
            return TcAction.Ok;

        var count = left.Lookup(0);
        if (!count.IsNull)
            count.Value += 1;
        return TcAction.Ok;
    }

    private static void Record(ref BpfFibLookup route, ref RouteReport answer)
    {
        answer.Family = route.Family;
        answer.Ifindex = route.Ifindex;
        answer.Mtu = route.MtuResult;
        answer.Metric = route.RtMetric;
        answer.Source[0] = route.Ipv6Src[0];
        answer.Source[1] = route.Ipv6Src[1];
        answer.Source[2] = route.Ipv6Src[2];
        answer.Source[3] = route.Ipv6Src[3];
        answer.Destination[0] = route.Ipv6Dst[0];
        answer.Destination[1] = route.Ipv6Dst[1];
        answer.Destination[2] = route.Ipv6Dst[2];
        answer.Destination[3] = route.Ipv6Dst[3];
        answer.SourceMac[0] = route.Smac[0];
        answer.SourceMac[1] = route.Smac[1];
        answer.SourceMac[2] = route.Smac[2];
        answer.SourceMac[3] = route.Smac[3];
        answer.SourceMac[4] = route.Smac[4];
        answer.SourceMac[5] = route.Smac[5];
        answer.DestinationMac[0] = route.Dmac[0];
        answer.DestinationMac[1] = route.Dmac[1];
        answer.DestinationMac[2] = route.Dmac[2];
        answer.DestinationMac[3] = route.Dmac[3];
        answer.DestinationMac[4] = route.Dmac[4];
        answer.DestinationMac[5] = route.Dmac[5];
        answer.VlanProtocol = route.HVlanProto;
        answer.VlanTci = route.HVlanTCI;
    }

    /// <summary>True for one of the test's packets, with what a route lookup takes from it in <paramref name="route"/>.</summary>
    private static bool Read(Packet p, ref BpfFibLookup route)
    {
        if (!p.TryRead(out Ethhdr eth))
            return false;

        if (eth.HProto == EtherType.Ip)
        {
            if (!p.TryRead(14, out Iphdr ip) || ip.Ihl != 5 || ip.Protocol != IpProto.Udp || !p.TryRead(34, out Udphdr udp) || udp.Dest != Port)
                return false;

            route.Family = Inet;
            route.Tos = ip.Tos;
            route.L4Protocol = ip.Protocol;
            route.Sport = udp.Source;
            route.Dport = udp.Dest;
            route.TotLen = ip.TotLen;
            route.Ipv4Src = ip.Saddr;
            route.Ipv4Dst = ip.Daddr;
            return true;
        }

        if (eth.HProto == EtherType.Ipv6)
        {
            if (!p.TryRead(14, out Ipv6hdr ip6) || ip6.Nexthdr != IpProto.Udp || !p.TryRead(54, out Udphdr udp) || udp.Dest != Port)
                return false;

            // The addresses as they are in the packet, which is how the structure holds them.
            if (!p.TryRead(22, out uint s0) || !p.TryRead(26, out uint s1) || !p.TryRead(30, out uint s2) || !p.TryRead(34, out uint s3)
                || !p.TryRead(38, out uint d0) || !p.TryRead(42, out uint d1) || !p.TryRead(46, out uint d2) || !p.TryRead(50, out uint d3))
                return false;

            route.Family = Inet6;
            route.L4Protocol = ip6.Nexthdr;
            route.Sport = udp.Source;
            route.Dport = udp.Dest;
            route.TotLen = (ushort)(ip6.PayloadLen + 40);
            route.Ipv6Src[0] = s0;
            route.Ipv6Src[1] = s1;
            route.Ipv6Src[2] = s2;
            route.Ipv6Src[3] = s3;
            route.Ipv6Dst[0] = d0;
            route.Ipv6Dst[1] = d1;
            route.Ipv6Dst[2] = d2;
            route.Ipv6Dst[3] = d3;
            return true;
        }

        return false;
    }
}

/// <summary>A lightweight tunnel program that lets every packet go on: the route that runs it is one <c>bpf_fib_lookup</c> does not forward.</summary>
[BpfObject(License = "GPL")]
public static partial class RouteEncapsulation
{
    [Lwt(LwtHook.Xmit)]
    public static BpfRetCode Through(SkBuffContext ctx) => BpfRetCode.Ok;
}
