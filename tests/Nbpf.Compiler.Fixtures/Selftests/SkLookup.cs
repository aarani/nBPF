using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>The IPv6 form of <c>struct bpf_sock_tuple</c>, in network byte order.</summary>
public struct Ipv6Tuple
{
    public uint Source0, Source1, Source2, Source3;
    public uint Destination0, Destination1, Destination2, Destination3;
    public ushort SourcePort, DestinationPort;
}

/// <summary>
/// <c>test_sk_lookup_kern.c</c> (<c>sk_lookup_success</c> and <c>sk_lookup_success_simple</c>), at Linux v6.12: a socket looked up by a tuple that is the
/// frame's own addresses and ports (read from the packet, not copied), and released on every path that got one, which the verifier's reference tracking
/// insists on. The selftest's <c>get_tuple</c> returns the tuple's pointer from a function; here the two IP versions each make their own call.
/// </summary>
[BpfObject(License = "GPL")]
public static unsafe partial class SelftestSkLookup
{
    private const ulong CurrentNetns = ulong.MaxValue; // BPF_F_CURRENT_NETNS
    private const int Tcp = 6;

    /// <summary>The size of <c>union bpf_sock_tuple</c>, which the selftest checks the packet for whichever member it uses.</summary>
    private const int TupleBytes = 36;

    [Tc]
    public static TcAction Success(SkBuffContext skb)
    {
        var end = skb.DataEnd;
        var data = skb.Data;
        var eth = (Ethhdr*)data;

        if (eth + 1 > end)
            return TcAction.Shot;

        if (eth->HProto == EtherType.Ip)
        {
            var iph = (Iphdr*)(data + sizeof(Ethhdr));
            if (iph + 1 > end)
                return TcAction.Shot;
            if (data + sizeof(Ethhdr) + iph->Ihl * 4 > end || iph->Protocol != IpProto.Tcp)
                return TcAction.Shot;

            var tuple = (Ipv4Tuple*)((byte*)iph + 12); // &iph->saddr
            if ((byte*)tuple + TupleBytes > end)
                return TcAction.Shot;
            var sk = Bpf.SkLookupTcp(skb, in *tuple, CurrentNetns, 0);
            var found = !sk.IsNull;
            Bpf.TracePrintk("sk=%d\n", found ? 1 : 0);
            if (found)
                Bpf.SkRelease(sk);
            return found ? TcAction.Ok : TcAction.Unspec;
        }

        if (eth->HProto == EtherType.Ipv6)
        {
            var ip6h = (Ipv6hdr*)(data + sizeof(Ethhdr));
            if (ip6h + 1 > end)
                return TcAction.Shot;
            if (data + sizeof(Ethhdr) + sizeof(Ipv6hdr) > end || ip6h->Nexthdr != Tcp)
                return TcAction.Shot;

            var tuple = (Ipv6Tuple*)((byte*)ip6h + 8); // &ip6h->saddr
            if ((byte*)tuple + TupleBytes > end)
                return TcAction.Shot;
            var sk = Bpf.SkLookupTcp(skb, in *tuple, CurrentNetns, 0);
            var found = !sk.IsNull;
            Bpf.TracePrintk("sk=%d\n", found ? 1 : 0);
            if (found)
                Bpf.SkRelease(sk);
            return found ? TcAction.Ok : TcAction.Unspec;
        }

        return TcAction.Shot;
    }

    [Tc]
    public static int Simple(SkBuffContext skb)
    {
        Ipv4Tuple tuple = default;
        var sk = Bpf.SkLookupTcp(skb, in tuple, CurrentNetns, 0);
        if (!sk.IsNull)
            Bpf.SkRelease(sk);
        return 0;
    }
}
