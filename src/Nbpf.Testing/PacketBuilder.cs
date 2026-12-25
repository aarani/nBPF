using System.Net;
using System.Net.NetworkInformation;
using System.Text;

namespace Nbpf.Testing;

/// <summary>
/// Builds a packet header by header, outermost first, as <c>new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(40000, 53).Payload("hi").Build()</c>.
/// Lengths, type fields and checksums are worked out from what follows; a <c>configure</c> callback can set any field of a header, those included, to make a bad
/// packet. After <see cref="Vxlan"/> or <see cref="Geneve"/> come the headers of the packet inside.
/// </summary>
public sealed class PacketBuilder
{
    /// <summary>The UDP destination port of VXLAN (RFC 7348). Linux's vxlan device uses 8472 unless told otherwise.</summary>
    public const ushort VxlanPort = 4789;

    /// <summary>The UDP destination port of Geneve (RFC 8926).</summary>
    public const ushort GenevePort = 6081;

    /// <summary>The source address <see cref="Ethernet"/> writes unless told otherwise: a locally administered one.</summary>
    public const string DefaultSourceMac = "02-00-00-00-00-01";

    /// <summary>The destination address <see cref="Ethernet"/> writes unless told otherwise: a locally administered one.</summary>
    public const string DefaultDestinationMac = "02-00-00-00-00-02";

    // ICMP's echo types (RFC 792) and ICMPv6's (RFC 4443).
    private const byte IcmpEchoReplyType = 0;
    private const byte IcmpEchoRequestType = 8;
    private const byte Icmpv6EchoRequestType = 128;
    private const byte Icmpv6EchoReplyType = 129;

    private readonly List<PacketLayer> _layers = [];

    /// <summary>The headers added so far, outermost first. Their properties can be changed until <see cref="Build"/>.</summary>
    public IReadOnlyList<PacketLayer> Layers => _layers;

    /// <summary>Adds any layer.</summary>
    public PacketBuilder Add(PacketLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        _layers.Add(layer);
        return this;
    }

    private PacketBuilder Add<TLayer>(TLayer layer, Action<TLayer>? configure)
        where TLayer : PacketLayer
    {
        configure?.Invoke(layer);
        return Add(layer);
    }

    /// <summary>An Ethernet header. A MAC address is six bytes in hexadecimal, separated by colons or hyphens.</summary>
    public PacketBuilder Ethernet(string source = DefaultSourceMac, string destination = DefaultDestinationMac, Action<EthernetHeader>? configure = null) =>
        Add(new EthernetHeader { Source = ParseMac(source), Destination = ParseMac(destination) }, configure);

    /// <summary>A VLAN tag. For two tags, give the outer one <c>tpid</c> 802.1ad: <c>.Vlan(100, configure: t => t.Tpid = EtherType.Vlan8021Ad).Vlan(200)</c>.</summary>
    public PacketBuilder Vlan(int id, int priority = 0, Action<VlanTag>? configure = null) => Add(new VlanTag { Id = id, Priority = priority }, configure);

    /// <summary>An ARP message; <paramref name="configure"/> sets the operation and the addresses.</summary>
    public PacketBuilder Arp(Action<ArpPacket> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return Add(new ArpPacket(), configure);
    }

    /// <summary>"Who has <paramref name="targetAddress"/>? Tell <paramref name="senderAddress"/>."</summary>
    public PacketBuilder ArpRequest(string senderMac, string senderAddress, string targetAddress) => Arp(arp =>
    {
        arp.SenderHardwareAddress = ParseMac(senderMac);
        arp.SenderAddress = IPAddress.Parse(senderAddress);
        arp.TargetAddress = IPAddress.Parse(targetAddress);
    });

    /// <summary>"<paramref name="senderAddress"/> is at <paramref name="senderMac"/>", to the one that asked.</summary>
    public PacketBuilder ArpReply(string senderMac, string senderAddress, string targetMac, string targetAddress) => Arp(arp =>
    {
        arp.Operation = ArpPacket.Reply;
        arp.SenderHardwareAddress = ParseMac(senderMac);
        arp.SenderAddress = IPAddress.Parse(senderAddress);
        arp.TargetHardwareAddress = ParseMac(targetMac);
        arp.TargetAddress = IPAddress.Parse(targetAddress);
    });

    public PacketBuilder IPv4(string source, string destination, Action<Ipv4Header>? configure = null) =>
        IPv4(IPAddress.Parse(source), IPAddress.Parse(destination), configure);

    public PacketBuilder IPv4(IPAddress source, IPAddress destination, Action<Ipv4Header>? configure = null) =>
        Add(new Ipv4Header { Source = source, Destination = destination }, configure);

    public PacketBuilder IPv6(string source, string destination, Action<Ipv6Header>? configure = null) =>
        IPv6(IPAddress.Parse(source), IPAddress.Parse(destination), configure);

    public PacketBuilder IPv6(IPAddress source, IPAddress destination, Action<Ipv6Header>? configure = null) =>
        Add(new Ipv6Header { Source = source, Destination = destination }, configure);

    /// <summary>An IPv6 hop-by-hop options header with the given options.</summary>
    public PacketBuilder HopByHopOptions(ReadOnlySpan<byte> options = default, Action<Ipv6OptionsHeader>? configure = null) =>
        Add(new Ipv6OptionsHeader((byte)Nbpf.Kernel.IpProto.Hopopts) { Data = options.ToArray() }, configure);

    /// <summary>An IPv6 destination options header with the given options.</summary>
    public PacketBuilder DestinationOptions(ReadOnlySpan<byte> options = default, Action<Ipv6OptionsHeader>? configure = null) =>
        Add(new Ipv6OptionsHeader((byte)Nbpf.Kernel.IpProto.Dstopts) { Data = options.ToArray() }, configure);

    /// <summary>Another extension header of the same shape as an options header, named by <paramref name="protocol"/>.</summary>
    public PacketBuilder ExtensionHeader(byte protocol, ReadOnlySpan<byte> data, Action<Ipv6OptionsHeader>? configure = null) =>
        Add(new Ipv6OptionsHeader(protocol) { Data = data.ToArray() }, configure);

    /// <summary>An IPv6 routing header: <paramref name="data"/> is what follows its four first bytes.</summary>
    public PacketBuilder RoutingHeader(byte routingType, byte segmentsLeft, ReadOnlySpan<byte> data, Action<Ipv6RoutingHeader>? configure = null) =>
        Add(new Ipv6RoutingHeader { RoutingType = routingType, SegmentsLeft = segmentsLeft, Data = data.ToArray() }, configure);

    /// <summary>
    /// A segment routing header (RFC 8754) through <paramref name="segments"/>, given in the order they are visited, with <paramref name="segmentsLeft"/> of them still
    /// ahead (by default all but the first, which the IPv6 destination is then expected to be).
    /// </summary>
    public PacketBuilder SegmentRoutingHeader(IReadOnlyList<IPAddress> segments, byte? segmentsLeft = null, Action<Ipv6RoutingHeader>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentOutOfRangeException.ThrowIfZero(segments.Count);
        // Last entry, flags, tag, then the segment list, which is in reverse order: entry 0 is the final one.
        var data = new byte[4 + 16 * segments.Count];
        data[0] = (byte)(segments.Count - 1);
        for (var i = 0; i < segments.Count; i++)
            Ip.WriteV6(segments[segments.Count - 1 - i], data.AsSpan(4 + 16 * i));
        return RoutingHeader(Ipv6RoutingHeader.SegmentRouting, segmentsLeft ?? (byte)(segments.Count - 1), data, configure);
    }

    /// <summary>One IPv6 fragment header, for a fragment made by hand; <see cref="BuildFragments"/> fragments a whole packet.</summary>
    public PacketBuilder FragmentHeader(int offset, bool moreFragments, uint identification, Action<Ipv6FragmentHeader>? configure = null) =>
        Add(new Ipv6FragmentHeader { Offset = offset, MoreFragments = moreFragments, Identification = identification }, configure);

    public PacketBuilder Authentication(uint securityParametersIndex, uint sequenceNumber, Action<AuthenticationHeader>? configure = null) =>
        Add(new AuthenticationHeader { SecurityParametersIndex = securityParametersIndex, SequenceNumber = sequenceNumber }, configure);

    public PacketBuilder Tcp(ushort sourcePort, ushort destinationPort, TcpFlags flags = TcpFlags.None, Action<TcpHeader>? configure = null) =>
        Add(new TcpHeader { SourcePort = sourcePort, DestinationPort = destinationPort, Flags = flags }, configure);

    public PacketBuilder Udp(ushort sourcePort, ushort destinationPort, Action<UdpHeader>? configure = null) =>
        Add(new UdpHeader { SourcePort = sourcePort, DestinationPort = destinationPort }, configure);

    public PacketBuilder Icmp(byte type, byte code = 0, Action<IcmpHeader>? configure = null) => Add(new IcmpHeader { Type = type, Code = code }, configure);

    public PacketBuilder IcmpEchoRequest(ushort identifier = 1, ushort sequence = 1, Action<IcmpHeader>? configure = null) =>
        Add(new IcmpHeader { Type = IcmpEchoRequestType, Identifier = identifier, Sequence = sequence }, configure);

    public PacketBuilder IcmpEchoReply(ushort identifier = 1, ushort sequence = 1, Action<IcmpHeader>? configure = null) =>
        Add(new IcmpHeader { Type = IcmpEchoReplyType, Identifier = identifier, Sequence = sequence }, configure);

    public PacketBuilder Icmpv6(byte type, byte code = 0, Action<Icmpv6Header>? configure = null) => Add(new Icmpv6Header { Type = type, Code = code }, configure);

    public PacketBuilder Icmpv6EchoRequest(ushort identifier = 1, ushort sequence = 1, Action<Icmpv6Header>? configure = null) =>
        Add(new Icmpv6Header { Type = Icmpv6EchoRequestType, Identifier = identifier, Sequence = sequence }, configure);

    public PacketBuilder Icmpv6EchoReply(ushort identifier = 1, ushort sequence = 1, Action<Icmpv6Header>? configure = null) =>
        Add(new Icmpv6Header { Type = Icmpv6EchoReplyType, Identifier = identifier, Sequence = sequence }, configure);

    /// <summary>A VXLAN header, after a UDP header to <see cref="VxlanPort"/>; then the frame inside, from its <see cref="Ethernet"/> header.</summary>
    public PacketBuilder Vxlan(int vni, Action<VxlanHeader>? configure = null) => Add(new VxlanHeader { Vni = vni }, configure);

    /// <summary>A Geneve header, after a UDP header to <see cref="GenevePort"/>; then the frame or IP packet inside.</summary>
    public PacketBuilder Geneve(int vni, Action<GeneveHeader>? configure = null) => Add(new GeneveHeader { Vni = vni }, configure);

    public PacketBuilder Payload(ReadOnlySpan<byte> data) => Add(new PayloadLayer(data.ToArray()));

    /// <summary>The payload as UTF-8.</summary>
    public PacketBuilder Payload(string text) => Add(new PayloadLayer(Encoding.UTF8.GetBytes(text)));

    /// <summary>The packet's bytes. It can be called again, after changing a header.</summary>
    /// <exception cref="InvalidOperationException">A header cannot be written: a transport header with no IP header before it, an address of the wrong family, or a length that does not fit.</exception>
    public byte[] Build() => Serialize(_layers, 0);

    /// <summary>
    /// The packet as IP fragments, each at most <paramref name="fragmentSize"/> bytes of the datagram's data (a multiple of 8, the last one the rest): the checksums
    /// are those of the whole datagram, every fragment has the headers before the IP header, and for IPv6 the hop-by-hop and routing headers, then a fragment header.
    /// The identification is the IPv4 header's <see cref="Ipv4Header.Id"/>, or <paramref name="identification"/> for IPv6.
    /// </summary>
    public byte[][] BuildFragments(int fragmentSize, uint identification = 1)
    {
        var size = fragmentSize & ~7;
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 8, nameof(fragmentSize));
        var ip = _layers.FindIndex(layer => layer is Ipv4Header or Ipv6Header);
        if (ip < 0)
            throw new InvalidOperationException("Only an IP packet can be fragmented.");

        // IPv6's unfragmentable part: the header, and the extension headers up to the last hop-by-hop or routing header.
        var split = ip + 1;
        if (_layers[ip] is Ipv6Header)
        {
            for (var i = ip + 1; i < _layers.Count && _layers[i] is Ipv6ExtensionHeader extension; i++)
            {
                if (extension.Protocol is (byte)Nbpf.Kernel.IpProto.Hopopts or (byte)Nbpf.Kernel.IpProto.Routing)
                    split = i + 1;
            }
        }

        var data = Serialize(_layers, split);
        var next = PacketLayer.ProtocolOf(split < _layers.Count ? _layers[split] : null, _layers[ip] is Ipv4Header ? (byte)253 : (byte)Nbpf.Kernel.IpProto.None);
        var fragments = new List<byte[]>();
        for (var offset = 0; offset < data.Length || offset == 0; offset += size)
        {
            var more = offset + size < data.Length;
            var layers = _layers.GetRange(0, split);
            if (layers[ip] is Ipv4Header)
            {
                var header = (Ipv4Header)layers[ip].Copy();
                header.FragmentOffset = offset;
                header.MoreFragments = more;
                header.DontFragment = false;
                header.Protocol ??= next;
                layers[ip] = header;
            }
            else
            {
                layers.Add(new Ipv6FragmentHeader { Offset = offset, MoreFragments = more, Identification = identification, NextHeader = next });
            }
            layers.Add(new PayloadLayer(data.AsSpan(offset, Math.Min(size, data.Length - offset)).ToArray()));
            fragments.Add(Serialize(layers, 0));
        }
        return [.. fragments];
    }

    /// <summary>The bytes of the layers from <paramref name="first"/> on, each written around what follows it.</summary>
    private static byte[] Serialize(IReadOnlyList<PacketLayer> layers, int first)
    {
        byte[] bytes = [];
        for (var i = layers.Count - 1; i >= first; i--)
            bytes = layers[i].Write(bytes, layers, i);
        return bytes;
    }

    private static PhysicalAddress ParseMac(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var mac = PhysicalAddress.Parse(address);
        return mac.GetAddressBytes().Length == 6 ? mac : throw new ArgumentException($"An Ethernet address is 6 bytes: '{address}'.", nameof(address));
    }
}
