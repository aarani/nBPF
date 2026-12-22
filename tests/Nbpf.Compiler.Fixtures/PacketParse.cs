using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What a program found in a frame, written to slot 0 of <c>parsed</c>; a field it did not get to is 0. The host and clang's twin use the same layout.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ParsedPacket
{
    public uint Source;
    public uint Dest;
    public uint Seq;
    public uint AckSeq;
    public ushort Proto;
    public ushort OuterTag;
    public ushort InnerTag;
    public ushort SourcePort;
    public ushort DestPort;
    public ushort Window;
    public ushort Length;
    public byte Tags;
    public byte IpVersion;
    public byte L4;
    public byte Ttl;
    public byte TcpFlags;
    public byte Doff;
    public byte IcmpType;
    public byte IcmpCode;
    public byte Reached;
    public byte Pad;
}

/// <summary>
/// Parses Ethernet, up to two VLAN tags, IPv4 (with options) or IPv6, and TCP, UDP, ICMP or ICMPv6, with the generated headers: the packet cursor, copying
/// (<c>TryRead</c>) and in place (<c>Has</c> and <c>RefAt</c>, at offsets that depend on the packet), from an XDP and from a traffic control program, and
/// raw pointers (<c>ctx.Data</c>) from both. Its clang-built twin is Oracles/PacketParse.bpf.c; the programs must agree with it on every frame.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class PacketParse
{
    [MaxEntries(1)] static ArrayMap<uint, ParsedPacket> parsed;

    [Xdp]
    public static XdpAction Parse(XdpContext ctx)
    {
        var slot = parsed.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r = default;
        return Read(ctx.Packet, ref r) ? XdpAction.Drop : XdpAction.Pass;
    }

    [Tc]
    public static TcAction ParseTc(SkBuffContext ctx)
    {
        var slot = parsed.Lookup(0);
        if (slot.IsNull) return TcAction.Unspec;
        ref var r = ref slot.Value;
        r = default;
        return Read(ctx.Packet, ref r) ? TcAction.Shot : TcAction.Ok;
    }

    [Xdp]
    public static unsafe XdpAction ParseRaw(XdpContext ctx)
    {
        var slot = parsed.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r = default;
        return ReadRaw(ctx.Data, ctx.DataEnd, ref r) ? XdpAction.Drop : XdpAction.Pass;
    }

    [Tc]
    public static unsafe TcAction ParseRawTc(SkBuffContext ctx)
    {
        var slot = parsed.Lookup(0);
        if (slot.IsNull) return TcAction.Unspec;
        ref var r = ref slot.Value;
        r = default;
        return ReadRaw(ctx.Data, ctx.DataEnd, ref r) ? TcAction.Shot : TcAction.Ok;
    }

    /// <summary>True when the frame was parsed to the end.</summary>
    private static bool Read(Packet p, ref ParsedPacket r)
    {
        if (!p.TryRead(out Ethhdr eth)) return false;
        var proto = eth.HProto;
        var offset = Unsafe.SizeOf<Ethhdr>();
        for (var i = 0; i < 2 && (proto == EtherType.Vlan8021Q || proto == EtherType.Vlan8021Ad); i++)
        {
            if (!p.TryRead(offset, out VlanHdr vlan)) return false;
            if (i == 0) r.OuterTag = vlan.HVlanTCI;
            else r.InnerTag = vlan.HVlanTCI;
            r.Tags++;
            proto = vlan.HVlanEncapsulatedProto;
            offset += 4;
        }

        r.Proto = proto;
        if (proto == EtherType.Ip)
        {
            if (!p.TryRead(offset, out Iphdr ip)) return false;
            if (ip.Ihl < 5) return false;
            r.IpVersion = ip.Version;
            r.L4 = ip.Protocol;
            r.Ttl = ip.Ttl;
            r.Length = ip.TotLen;
            r.Source = ip.Saddr;
            r.Dest = ip.Daddr;
            offset += ip.Ihl * 4;
        }
        else if (proto == EtherType.Ipv6)
        {
            if (!p.Has<Ipv6hdr>(offset)) return false;
            ref var ip6 = ref p.RefAt<Ipv6hdr>(offset);
            r.IpVersion = ip6.Version;
            r.L4 = ip6.Nexthdr;
            r.Ttl = ip6.HopLimit;
            r.Length = ip6.PayloadLen;
            r.Source = ip6.Saddr.In6U.U6Addr32[3].Value;
            r.Dest = ip6.Daddr.In6U.U6Addr32[3].Value;
            offset += Unsafe.SizeOf<Ipv6hdr>();
        }
        else
        {
            return false;
        }

        if (r.L4 == IpProto.Tcp)
        {
            if (!p.Has<Tcphdr>(offset)) return false;
            ref var tcp = ref p.RefAt<Tcphdr>(offset);
            r.SourcePort = tcp.Source;
            r.DestPort = tcp.Dest;
            r.Seq = tcp.Seq;
            r.AckSeq = tcp.AckSeq;
            r.Window = tcp.Window;
            r.Doff = (byte)tcp.Doff;
            r.TcpFlags = (byte)(tcp.Fin | tcp.Syn << 1 | tcp.Rst << 2 | tcp.Psh << 3 | tcp.Ack << 4 | tcp.Urg << 5);
        }
        else if (r.L4 == IpProto.Udp)
        {
            if (!p.TryRead(offset, out Udphdr udp)) return false;
            r.SourcePort = udp.Source;
            r.DestPort = udp.Dest;
            r.Length = udp.Len;
        }
        else if (r.L4 == IpProto.Icmp)
        {
            if (!p.TryRead(offset, out Icmphdr icmp)) return false;
            r.IcmpType = icmp.Type;
            r.IcmpCode = icmp.Code;
        }
        else if (r.L4 == IpProto.Icmpv6)
        {
            if (!p.TryRead(offset, out Icmp6hdr icmp6)) return false;
            r.IcmpType = icmp6.Icmp6Type;
            r.IcmpCode = icmp6.Icmp6Code;
        }
        else
        {
            return false;
        }

        r.Reached = 1;
        return true;
    }

    /// <summary>The same parse with pointers into the packet, which the verifier follows the same way: every read is after a comparison with <c>DataEnd</c>.</summary>
    private static unsafe bool ReadRaw(byte* data, byte* end, ref ParsedPacket r)
    {
        if (data + sizeof(Ethhdr) > end) return false;
        var proto = ((Ethhdr*)data)->HProto;
        var at = data + sizeof(Ethhdr);
        for (var i = 0; i < 2 && (proto == EtherType.Vlan8021Q || proto == EtherType.Vlan8021Ad); i++)
        {
            if (at + sizeof(VlanHdr) > end) return false;
            var vlan = (VlanHdr*)at;
            if (i == 0) r.OuterTag = vlan->HVlanTCI;
            else r.InnerTag = vlan->HVlanTCI;
            r.Tags++;
            proto = vlan->HVlanEncapsulatedProto;
            at += sizeof(VlanHdr);
        }

        r.Proto = proto;
        if (proto == EtherType.Ip)
        {
            if (at + sizeof(Iphdr) > end) return false;
            var ip = (Iphdr*)at;
            var ihl = ip->Ihl;
            if (ihl < 5) return false;
            r.IpVersion = ip->Version;
            r.L4 = ip->Protocol;
            r.Ttl = ip->Ttl;
            r.Length = ip->TotLen;
            r.Source = ip->Saddr;
            r.Dest = ip->Daddr;
            at += ihl * 4;
        }
        else if (proto == EtherType.Ipv6)
        {
            if (at + sizeof(Ipv6hdr) > end) return false;
            var ip6 = (Ipv6hdr*)at;
            r.IpVersion = ip6->Version;
            r.L4 = ip6->Nexthdr;
            r.Ttl = ip6->HopLimit;
            r.Length = ip6->PayloadLen;
            r.Source = ip6->Saddr.In6U.U6Addr32[3].Value;
            r.Dest = ip6->Daddr.In6U.U6Addr32[3].Value;
            at += sizeof(Ipv6hdr);
        }
        else
        {
            return false;
        }

        if (r.L4 == IpProto.Tcp)
        {
            if (at + sizeof(Tcphdr) > end) return false;
            var tcp = (Tcphdr*)at;
            r.SourcePort = tcp->Source;
            r.DestPort = tcp->Dest;
            r.Seq = tcp->Seq;
            r.AckSeq = tcp->AckSeq;
            r.Window = tcp->Window;
            r.Doff = (byte)tcp->Doff;
            r.TcpFlags = (byte)(tcp->Fin | tcp->Syn << 1 | tcp->Rst << 2 | tcp->Psh << 3 | tcp->Ack << 4 | tcp->Urg << 5);
        }
        else if (r.L4 == IpProto.Udp)
        {
            if (at + sizeof(Udphdr) > end) return false;
            var udp = (Udphdr*)at;
            r.SourcePort = udp->Source;
            r.DestPort = udp->Dest;
            r.Length = udp->Len;
        }
        else if (r.L4 == IpProto.Icmp)
        {
            if (at + sizeof(Icmphdr) > end) return false;
            var icmp = (Icmphdr*)at;
            r.IcmpType = icmp->Type;
            r.IcmpCode = icmp->Code;
        }
        else if (r.L4 == IpProto.Icmpv6)
        {
            if (at + sizeof(Icmp6hdr) > end) return false;
            var icmp6 = (Icmp6hdr*)at;
            r.IcmpType = icmp6->Icmp6Type;
            r.IcmpCode = icmp6->Icmp6Code;
        }
        else
        {
            return false;
        }

        r.Reached = 1;
        return true;
    }
}
