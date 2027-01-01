using System.Runtime.CompilerServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A struct that makes a function's frame large, so that the chain of calls to it needs its stack counted.</summary>
[InlineArray(384)]
public struct SelftestStackBytes
{
    private byte _first;
}

/// <summary>
/// <c>test_pkt_access.c</c> (<c>test_pkt_access</c>), at Linux v6.12: Ethernet, then IPv4 or IPv6, then TCP read and written through raw pointers after
/// bounds checks, with subprograms that read the context, one with a large frame, and one that writes the packet at an offset another function computed.
/// The selftest's large frames are 448 bytes; here they are 384, since C#'s callers use more stack than clang's.
/// </summary>
[BpfObject(License = "GPL")]
public static unsafe partial class SelftestPktAccess
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Subprog1(SkBuffContext skb) => (int)(skb.Len * 2);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Subprog2(int val, SkBuffContext skb) => (int)skb.Len * val;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int GetSkbLen(SkBuffContext skb)
    {
        SelftestStackBytes buf = default;
        return (int)skb.Len + buf[383];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int GetConstant(long val) => (int)(val - 122);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int GetSkbIfindex(int val, SkBuffContext skb, int var)
    {
        SelftestStackBytes buf = default;
        return (int)skb.Ifindex * val * var + buf[383];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Subprog3(int val, SkBuffContext skb) => GetSkbLen(skb) * GetSkbIfindex(val, skb, GetConstant(123));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int WriteSubprog(SkBuffContext skb, uint off)
    {
        var data = skb.Data;
        var end = skb.DataEnd;

        if (off > (uint)(sizeof(Ethhdr) + sizeof(Ipv6hdr)))
            return -1;

        var tcp = (Tcphdr*)(data + off);
        if (tcp + 1 > end)
            return -1;
        tcp->Check++; // make a modification to the packet
        return 0;
    }

    [Tc]
    public static int TestPktAccess(SkBuffContext skb)
    {
        var end = skb.DataEnd;
        var data = skb.Data;
        var eth = (Ethhdr*)data;
        // The selftest leaves tcp NULL for a frame that is neither IPv4 nor IPv6; a flag says so here (nBPF#203).
        var tcp = (Tcphdr*)data;
        var hasTcp = false;
        byte proto = 255;
        ulong ihlLen;

        if (eth + 1 > end)
            return (int)TcAction.Shot;

        if (eth->HProto == EtherType.Ip)
        {
            var iph = (Iphdr*)(eth + 1);
            if (iph + 1 > end)
                return (int)TcAction.Shot;
            ihlLen = (ulong)iph->Ihl * 4;
            proto = (byte)iph->Protocol;
            tcp = (Tcphdr*)((byte*)iph + ihlLen);
            hasTcp = true;
        }
        else if (eth->HProto == EtherType.Ipv6)
        {
            var ip6h = (Ipv6hdr*)(eth + 1);
            if (ip6h + 1 > end)
                return (int)TcAction.Shot;
            ihlLen = (ulong)sizeof(Ipv6hdr);
            proto = ip6h->Nexthdr;
            tcp = (Tcphdr*)((byte*)ip6h + ihlLen);
            hasTcp = true;
        }

        if (Subprog1(skb) != (int)(skb.Len * 2))
            return (int)TcAction.Shot;
        if (Subprog2(2, skb) != (int)(skb.Len * 2))
            return (int)TcAction.Shot;
        if (Subprog3(3, skb) != (int)(skb.Len * 3 * skb.Ifindex))
            return (int)TcAction.Shot;
        if (hasTcp)
        {
            if (WriteSubprog(skb, (uint)((byte*)tcp - data)) != 0)
                return (int)TcAction.Shot;
            if ((byte*)tcp + 20 > end || proto != 6)
                return (int)TcAction.Shot;
            if ((byte*)tcp + 18 > end)
                return (int)TcAction.Shot;
            if (tcp->UrgPtr == 123)
                return (int)TcAction.Ok;
        }

        return (int)TcAction.Unspec;
    }
}
