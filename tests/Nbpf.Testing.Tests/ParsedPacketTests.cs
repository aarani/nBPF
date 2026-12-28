using System.Net;
using System.Net.NetworkInformation;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Testing.Tests;

public class ParsedPacketTests
{
    [Theory]
    [MemberData(nameof(PacketBuilderTests.Names), MemberType = typeof(PacketBuilderTests))]
    public void Every_vector_reads_back_with_its_checksums_valid(string name)
    {
        var packet = ParsedPacket.Parse(Vectors.All[name].Bytes);
        Assert.True(packet.ChecksumsValid);
        Assert.False(packet.Truncated);
    }

    [Fact]
    public void Reads_the_fields_of_TCP_over_IPv4()
    {
        var packet = ParsedPacket.Parse(Vectors.All["TCP over IPv4 with options"].Bytes);
        Assert.Equal(PhysicalAddress.Parse("02-00-00-00-00-01"), packet.Ethernet!.Source);
        Assert.Equal(PhysicalAddress.Parse("02-00-00-00-00-02"), packet.Ethernet.Destination);
        Assert.Equal(EtherType.Ip, packet.Ethernet.EtherType);
        var ip = packet.IPv4!;
        Assert.Equal((IPAddress.Parse("10.0.0.1"), IPAddress.Parse("10.0.0.2")), (ip.Source, ip.Destination));
        Assert.Equal((0x10, 0x1234, 64, IpProto.Tcp, 20, 60), (ip.Tos, ip.Id, ip.Ttl, ip.Protocol, ip.HeaderLength, ip.TotalLength));
        Assert.True(ip.ChecksumValid);
        Assert.False(ip.IsFragment);
        var tcp = packet.Tcp!;
        Assert.Equal((49152, 80, 0x01020304u, TcpFlags.Syn, 40), (tcp.SourcePort, tcp.DestinationPort, tcp.SequenceNumber, tcp.Flags, tcp.HeaderLength));
        Assert.Equal(
            [TcpOption.MaximumSegmentSize(1460), TcpOption.SackPermitted, TcpOption.Timestamps(100, 0), TcpOption.NoOperation, TcpOption.WindowScale(7)],
            tcp.Options);
        Assert.Empty(packet.Payload.ToArray());
    }

    [Fact]
    public void Reads_the_fields_of_IPv6_and_ICMPv6()
    {
        var tcp = ParsedPacket.Parse(Vectors.All["TCP over IPv6"].Bytes);
        Assert.Equal((0xb8, 0xabcdeu, 23, IpProto.Tcp, 64), (tcp.IPv6!.TrafficClass, tcp.IPv6.FlowLabel, tcp.IPv6.PayloadLength, tcp.IPv6.NextHeader, tcp.IPv6.HopLimit));
        Assert.Equal((TcpFlags.Ack | TcpFlags.Psh, 77u), (tcp.Tcp!.Flags, tcp.Tcp.AcknowledgmentNumber));
        Assert.Equal("abc"u8.ToArray(), tcp.Payload.ToArray());

        var icmp = ParsedPacket.Parse(Vectors.All["ICMPv6 echo"].Bytes);
        Assert.Equal((128, 0, 7, 2), (icmp.Icmpv6!.Type, icmp.Icmpv6.Code, icmp.Icmpv6.Identifier, icmp.Icmpv6.Sequence));
        Assert.Equal("ping!"u8.ToArray(), icmp.Payload.ToArray());
    }

    [Fact]
    public void Reads_ARP_and_VLAN_tags()
    {
        var arp = ParsedPacket.Parse(Vectors.All["ARP request"].Bytes).Arp!;
        Assert.Equal((ArpPacket.Request, IPAddress.Parse("10.0.0.1"), IPAddress.Parse("10.0.0.2")), (arp.Operation, arp.SenderAddress, arp.TargetAddress));
        Assert.Equal(PhysicalAddress.Parse("02-00-00-00-00-01"), arp.SenderHardwareAddress);

        var tagged = ParsedPacket.Parse(Vectors.All["802.1ad and 802.1Q tags"].Bytes);
        Assert.Equal(EtherType.Vlan8021Ad, tagged.Ethernet!.EtherType);
        Assert.Equal(
            [
                new ParsedVlanTag(100, 3, false, EtherType.Vlan8021Ad, EtherType.Vlan8021Q),
                new ParsedVlanTag(200, 0, false, EtherType.Vlan8021Q, EtherType.Ip),
            ],
            tagged.Vlans);
        Assert.Equal(2, tagged.Udp!.DestinationPort);
    }

    [Fact]
    public void Reads_the_packet_inside_a_tunnel()
    {
        var vxlan = ParsedPacket.Parse(Vectors.All["VXLAN"].Bytes);
        Assert.Equal((42, 0x08), (vxlan.Vxlan!.Vni, vxlan.Vxlan.Flags));
        Assert.Equal(IPAddress.Parse("192.168.1.2"), vxlan.Inner!.IPv4!.Destination);
        Assert.Equal(80, vxlan.Inner.Tcp!.DestinationPort);
        Assert.Empty(vxlan.Payload.ToArray());

        var geneve = ParsedPacket.Parse(Vectors.All["Geneve with an option, over IPv6"].Bytes);
        Assert.Equal((0xabcdef, false, true, EtherType.Teb), (geneve.Geneve!.Vni, geneve.Geneve.Oam, geneve.Geneve.Critical, geneve.Geneve.ProtocolType));
        Assert.Equal([new GeneveOption(0x0102, 0x80, [1, 2, 3, 4])], geneve.Geneve.Options);
        Assert.Equal("dns"u8.ToArray(), geneve.Inner!.Payload.ToArray());

        var bare = ParsedPacket.Parse(Vectors.All["Geneve around an IP packet"].Bytes);
        Assert.Null(bare.Inner!.Ethernet);
        Assert.Equal(0, bare.Inner.Icmp!.Type);

        var ipip = ParsedPacket.Parse(Vectors.All["IPv4 in IPv4"].Bytes);
        Assert.Equal(IPAddress.Parse("192.168.1.1"), ipip.Inner!.IPv4!.Source);
    }

    [Fact]
    public void Reads_what_an_authentication_header_protects_after_either_IP_header()
    {
        var bytes = Vectors.All["IPv4 authentication header"].Bytes;
        var packet = ParsedPacket.Parse(bytes);
        Assert.Equal(IpProto.Ah, packet.IPv4!.Protocol);
        var header = Assert.Single(packet.Extensions);
        // The header is 24 bytes, of which the two first are not data: the reserved bytes, the SPI, the sequence number and twelve of check value are.
        Assert.Equal((IpProto.Ah, IpProto.Tcp, 22), (header.Protocol, header.NextHeader, header.Data.Length));
        Assert.Equal((49152, 80, TcpFlags.Syn), (packet.Tcp!.SourcePort, packet.Tcp.DestinationPort, packet.Tcp.Flags));
        Assert.True(packet.Tcp.ChecksumValid);
        Assert.Equal("x"u8.ToArray(), packet.Payload.ToArray());

        // Cut inside the authentication header, what is left of it is the payload.
        var cut = ParsedPacket.Parse(bytes.AsSpan(0, 14 + 20 + 10));
        Assert.True(cut.Truncated);
        Assert.Null(cut.Tcp);
        Assert.Equal(10, cut.Payload.Length);

        var v6 = ParsedPacket.Parse(Vectors.All["IPv6 authentication header"].Bytes);
        Assert.Equal((IpProto.Ah, IpProto.Udp), (Assert.Single(v6.Extensions).Protocol, v6.Extensions[0].NextHeader));
        Assert.Equal(6, v6.Udp!.DestinationPort);
    }

    [Fact]
    public void A_tunnel_on_another_port_is_read_when_told()
    {
        var frame = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(50000, 8472).Vxlan(7).Ethernet().Payload("x").Build();
        Assert.Null(ParsedPacket.Parse(frame).Vxlan);
        Assert.Equal(7, ParsedPacket.Parse(frame, new PacketReaderOptions { VxlanPort = 8472 }).Vxlan!.Vni);
    }

    [Fact]
    public void A_changed_byte_makes_the_checksum_over_it_wrong()
    {
        var udp = Vectors.All["UDP over IPv4"].Bytes;
        udp[^1] ^= 1; // payload: UDP's checksum, not IPv4's
        var packet = ParsedPacket.Parse(udp);
        Assert.True(packet.IPv4!.ChecksumValid);
        Assert.False(packet.Udp!.ChecksumValid);
        Assert.False(packet.ChecksumsValid);

        udp = Vectors.All["UDP over IPv4"].Bytes;
        udp[14 + 8]--; // TTL: IPv4's, not UDP's
        packet = ParsedPacket.Parse(udp);
        Assert.False(packet.IPv4!.ChecksumValid);
        Assert.True(packet.Udp!.ChecksumValid);

        var inner = Vectors.All["VXLAN"].Bytes;
        inner[^1] ^= 1; // the inner TCP header; the outer UDP checksum covers it too
        Assert.False(ParsedPacket.Parse(inner).Inner!.ChecksumsValid);

        foreach (var name in new[] { "ICMP echo", "ICMPv6 echo", "TCP over IPv6", "UDP over IPv6" })
        {
            var bytes = Vectors.All[name].Bytes;
            bytes[^1] ^= 1;
            Assert.False(ParsedPacket.Parse(bytes).ChecksumsValid, name);
        }
    }

    [Fact]
    public void A_UDP_datagram_without_a_checksum_is_valid_over_IPv4_only()
    {
        var v4 = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(1, 2, u => u.Checksum = 0).Build();
        Assert.True(ParsedPacket.Parse(v4).Udp!.ChecksumValid);
        var v6 = new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Udp(1, 2, u => u.Checksum = 0).Build();
        Assert.False(ParsedPacket.Parse(v6).Udp!.ChecksumValid);
    }

    [Fact]
    public void Padding_after_the_IP_packet_is_the_trailer_and_not_the_payload()
    {
        var frame = new byte[60];
        Vectors.All["UDP over IPv4"].Bytes.CopyTo(frame, 0);
        var packet = ParsedPacket.Parse(frame);
        Assert.Equal("hello"u8.ToArray(), packet.Payload.ToArray());
        Assert.Equal(13, packet.Trailer.Length);
        Assert.True(packet.ChecksumsValid);
        Assert.False(packet.Truncated);
    }

    [Fact]
    public void A_packet_cut_short_is_read_as_far_as_it_goes()
    {
        var whole = Vectors.All["TCP over IPv4 with options"].Bytes;
        for (var length = 0; length <= whole.Length; length++)
        {
            var packet = ParsedPacket.Parse(whole.AsSpan(0, length));
            Assert.Equal(length < whole.Length, packet.Truncated);
            Assert.Equal(length >= 14, packet.Ethernet is not null);
            Assert.Equal(length >= 34, packet.IPv4 is not null);
            Assert.Equal(length >= 74, packet.Tcp is not null);
        }
        // What the checksum covers is not all there, so there is nothing to say of it.
        Assert.Null(ParsedPacket.Parse(Vectors.All["TCP over IPv6"].Bytes.AsSpan()[..^1]).Tcp!.ChecksumValid);
    }

    [Theory]
    [MemberData(nameof(PacketBuilderTests.Names), MemberType = typeof(PacketBuilderTests))]
    public void Reading_never_fails_whatever_is_left_or_changed(string name)
    {
        var bytes = Vectors.All[name].Bytes;
        for (var length = 0; length < bytes.Length; length++)
            ParsedPacket.Parse(bytes.AsSpan(0, length));
        for (var i = 0; i < bytes.Length; i++)
        {
            foreach (var value in new byte[] { 0, 1, 0x7F, 0xFF })
            {
                var changed = (byte[])bytes.Clone();
                changed[i] = value;
                _ = ParsedPacket.Parse(changed).ChecksumsValid;
            }
        }
    }

    [Fact]
    public void Reads_from_the_IP_header_for_layer_3()
    {
        var packet = ParsedPacket.ParseIp(Vectors.All["UDP over IPv6"].Bytes.AsSpan(14));
        Assert.Null(packet.Ethernet);
        Assert.Equal(2000, packet.Udp!.DestinationPort);
        Assert.Equal([1, 2], ParsedPacket.ParseIp([1, 2]).Payload.ToArray());
    }
}
