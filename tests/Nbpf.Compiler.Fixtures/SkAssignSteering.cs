using System.Runtime.CompilerServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What <c>bpf_sk_assign</c> answered, over the packets a program handed to a socket or tried to.</summary>
public struct SteerCounts
{
    /// <summary>Assigned to the proxy's own socket: the packet belongs to no socket of the flow yet.</summary>
    public ulong ToProxy;

    /// <summary>Assigned to the flow's socket: a request or an established connection, or a datagram socket connected to the client.</summary>
    public ulong ToFlow;

    public ulong Failed;

    /// <summary>The negative errno of the last failure.</summary>
    public long Error;
}

/// <summary>
/// A transparent proxy's tc ingress program: TCP to port 443 and UDP to port 53, whatever address they were sent to, are handed to the node's own sockets
/// with <c>bpf_sk_assign</c> (Linux 5.7). A flow that has a socket already keeps it; a new one goes to the proxy, which listens on the loopback addresses.
/// The other programs are the ways the helper says no (the kernel test's <c>KernelSkAssignTests</c> attaches each).
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SkAssignSteering
{
    private const ushort TlsPort = 443, DnsPort = 53;
    private const ushort TcpProxyPort = 15001, UdpProxyPort = 15053;
    private const ulong CurrentNetns = ulong.MaxValue; // BPF_F_CURRENT_NETNS
    private const ulong OtherNetns = 7; // the id the test gives the client's namespace

    [MaxEntries(1)] static ArrayMap<uint, SteerCounts> counts;

    [Tc]
    public static TcAction Steer(SkBuffContext skb)
    {
        Handle(skb, default, CurrentNetns);
        return TcAction.Ok;
    }

    /// <summary>The flags of <c>bpf_sk_assign</c> in an <c>sk_lookup</c> program are not ones it takes here: both are refused (EINVAL).</summary>
    [Tc]
    public static TcAction SteerWithFlags(SkBuffContext skb)
    {
        Handle(skb, (ulong)SkAssignFlags.NoReuseport, CurrentNetns);
        Handle(skb, (ulong)SkAssignFlags.Replace, CurrentNetns);
        return TcAction.Ok;
    }

    /// <summary>Takes the proxy socket of another network namespace, which may be looked up but not assigned (ENETUNREACH).</summary>
    [Tc]
    public static TcAction SteerToOtherNamespace(SkBuffContext skb)
    {
        Handle(skb, default, OtherNetns);
        return TcAction.Ok;
    }

    /// <summary>For the egress hook, where a socket cannot be assigned (EOPNOTSUPP): it tries on every segment sent from port 443.</summary>
    [Tc]
    public static TcAction AssignOnEgress(SkBuffContext skb)
    {
        BpfSockTuple tuple = default;
        bool ipv6 = false;
        byte protocol = 0;
        if (!Read(skb.Packet, ref tuple, ref ipv6, ref protocol) || protocol != IpProto.Tcp)
            return TcAction.Ok;
        if ((ipv6 ? tuple.Ipv6.Sport : tuple.Ipv4.Sport) != TlsPort)
            return TcAction.Ok;

        ToLoopback(ref tuple, ipv6, TcpProxyPort);
        var listener = Bpf.SkcLookupTcp(skb, in tuple, Size(ipv6), CurrentNetns, 0);
        if (listener.IsNull)
            return TcAction.Ok;

        var result = Bpf.SkAssign(skb, listener, default);
        Bpf.SkRelease(listener);
        Count(result, toFlow: false);
        return TcAction.Ok;
    }

    private static void Handle(SkBuffContext skb, ulong flags, ulong proxyNetns)
    {
        BpfSockTuple tuple = default;
        bool ipv6 = false;
        byte protocol = 0;
        if (!Read(skb.Packet, ref tuple, ref ipv6, ref protocol))
            return;

        var port = ipv6 ? tuple.Ipv6.Dport : tuple.Ipv4.Dport;
        if (protocol == IpProto.Tcp && port == TlsPort)
        {
            // The socket of this very flow: the connection, or the request its handshake is in. A listener of the port is not one.
            var flow = Bpf.SkcLookupTcp(skb, in tuple, Size(ipv6), CurrentNetns, 0);
            if (!flow.IsNull)
            {
                if (flow.State != (uint)TcpState.Listen)
                {
                    var assigned = Bpf.SkAssign(skb, flow, flags);
                    Bpf.SkRelease(flow);
                    Count(assigned, toFlow: true);
                    return;
                }

                Bpf.SkRelease(flow);
            }

            ToLoopback(ref tuple, ipv6, TcpProxyPort);
            var listener = Bpf.SkcLookupTcp(skb, in tuple, Size(ipv6), proxyNetns, 0);
            if (listener.IsNull)
                return;

            var result = Bpf.SkAssign(skb, listener, flags);
            Bpf.SkRelease(listener);
            Count(result, toFlow: false);
        }
        else if (protocol == IpProto.Udp && port == DnsPort)
        {
            var flow = Bpf.SkLookupUdp(skb, in tuple, Size(ipv6), CurrentNetns, 0);
            if (!flow.IsNull)
            {
                var assigned = Bpf.SkAssign(skb, flow, flags);
                Bpf.SkRelease(flow);
                Count(assigned, toFlow: true);
                return;
            }

            ToLoopback(ref tuple, ipv6, UdpProxyPort);
            var proxy = Bpf.SkLookupUdp(skb, in tuple, Size(ipv6), proxyNetns, 0);
            if (proxy.IsNull)
                return;

            var result = Bpf.SkAssign(skb, proxy, flags);
            Bpf.SkRelease(proxy);
            Count(result, toFlow: false);
        }
    }

    /// <summary>The size says which member of the tuple is meant.</summary>
    private static uint Size(bool ipv6) => ipv6 ? (uint)Unsafe.SizeOf<BpfSockTuple.Ipv6Struct>() : (uint)Unsafe.SizeOf<BpfSockTuple.Ipv4Struct>();

    /// <summary>The addresses and ports of a TCP or UDP packet, IPv4 without options or IPv6 without extension headers.</summary>
    private static bool Read(Packet packet, ref BpfSockTuple tuple, ref bool ipv6, ref byte protocol)
    {
        if (!packet.TryRead(out Ethhdr eth))
            return false;

        var offset = Unsafe.SizeOf<Ethhdr>();
        if (eth.HProto == EtherType.Ip)
        {
            if (!packet.TryRead(offset, out Iphdr ip) || ip.Ihl != 5)
                return false;
            protocol = ip.Protocol;
            tuple.Ipv4.Saddr = ip.Saddr;
            tuple.Ipv4.Daddr = ip.Daddr;
            offset += Unsafe.SizeOf<Iphdr>();
        }
        else if (eth.HProto == EtherType.Ipv6)
        {
            if (!packet.TryRead(offset, out Ipv6hdr ip6))
                return false;
            protocol = ip6.Nexthdr;
            ipv6 = true;
            tuple.Ipv6.Saddr[0].Value = ip6.Saddr.In6U.U6Addr32[0].Value;
            tuple.Ipv6.Saddr[1].Value = ip6.Saddr.In6U.U6Addr32[1].Value;
            tuple.Ipv6.Saddr[2].Value = ip6.Saddr.In6U.U6Addr32[2].Value;
            tuple.Ipv6.Saddr[3].Value = ip6.Saddr.In6U.U6Addr32[3].Value;
            tuple.Ipv6.Daddr[0].Value = ip6.Daddr.In6U.U6Addr32[0].Value;
            tuple.Ipv6.Daddr[1].Value = ip6.Daddr.In6U.U6Addr32[1].Value;
            tuple.Ipv6.Daddr[2].Value = ip6.Daddr.In6U.U6Addr32[2].Value;
            tuple.Ipv6.Daddr[3].Value = ip6.Daddr.In6U.U6Addr32[3].Value;
            offset += Unsafe.SizeOf<Ipv6hdr>();
        }
        else
        {
            return false;
        }

        // Both TCP and UDP begin with the two ports.
        if ((protocol != IpProto.Tcp && protocol != IpProto.Udp) || !packet.TryRead(offset, out Udphdr ports))
            return false;
        if (ipv6)
        {
            tuple.Ipv6.Sport = ports.Source;
            tuple.Ipv6.Dport = ports.Dest;
        }
        else
        {
            tuple.Ipv4.Sport = ports.Source;
            tuple.Ipv4.Dport = ports.Dest;
        }

        return true;
    }

    /// <summary>Changes the destination to the proxy's loopback address and port, to look its socket up.</summary>
    private static void ToLoopback(ref BpfSockTuple tuple, bool ipv6, ushort port)
    {
        if (ipv6)
        {
            tuple.Ipv6.Daddr = default;
            tuple.Ipv6.Daddr[3].Value = 1; // ::1
            tuple.Ipv6.Dport = port;
        }
        else
        {
            tuple.Ipv4.Daddr = 0x7F000001; // 127.0.0.1
            tuple.Ipv4.Dport = port;
        }
    }

    private static void Count(long result, bool toFlow)
    {
        var slot = counts.Lookup(0);
        if (slot.IsNull)
            return;

        ref var count = ref slot.Value;
        if (result != 0)
        {
            count.Failed++;
            count.Error = result;
        }
        else if (toFlow)
        {
            count.ToFlow++;
        }
        else
        {
            count.ToProxy++;
        }
    }
}
