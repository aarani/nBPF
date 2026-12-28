using System.Buffers.Binary;
using System.Net;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Testing.Tests;

public class PacketBuilderTests
{
    public static TheoryData<string> Names => [.. Vectors.All.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void Builds_the_bytes_of_the_vector(string name)
    {
        var vector = Vectors.All[name];
        Assert.Equal(vector.Hex, Convert.ToHexString(vector.Build()));
    }

    [Fact]
    public void Every_length_and_checksum_can_be_given_a_wrong_value()
    {
        var packet = new PacketBuilder().Ethernet(configure: e => e.EtherType = 0x0800)
            .IPv4("10.0.0.1", "10.0.0.2", ip => { ip.Checksum = 0xdead; ip.TotalLength = 9999; ip.HeaderLength = 4; ip.Version = 5; ip.Protocol = 17; })
            .Udp(1, 2, udp => { udp.Checksum = 0xbeef; udp.Length = 3; })
            .Build();
        var ip = packet.AsSpan(14);
        Assert.Equal(0x54, ip[0]);
        Assert.Equal(9999, BinaryPrimitives.ReadUInt16BigEndian(ip[2..]));
        Assert.Equal(0xdead, BinaryPrimitives.ReadUInt16BigEndian(ip[10..]));
        Assert.Equal(3, BinaryPrimitives.ReadUInt16BigEndian(ip[24..]));
        Assert.Equal(0xbeef, BinaryPrimitives.ReadUInt16BigEndian(ip[26..]));

        var tcp = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Tcp(1, 2, configure: t => { t.Checksum = 1; t.DataOffset = 15; }).Build();
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(tcp.AsSpan(14 + 20 + 16)));
        Assert.Equal(0xF0, tcp[14 + 20 + 12]);

        var v6 = new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2", ip => ip.PayloadLength = 1).Icmpv6EchoRequest(configure: i => i.Checksum = 2).Build();
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(v6.AsSpan(18)));
        Assert.Equal(2, BinaryPrimitives.ReadUInt16BigEndian(v6.AsSpan(14 + 40 + 2)));
    }

    [Fact]
    public void A_UDP_checksum_that_comes_to_zero_is_sent_as_all_ones()
    {
        // With these two payload bytes the sum of the datagram and its pseudo-header is ffff, whose complement is zero.
        var probe = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(1, 2).Payload([0, 0]).Build();
        var rest = BinaryPrimitives.ReadUInt16BigEndian(probe.AsSpan(14 + 20 + 6));
        var payload = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(payload, rest);

        var packet = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(1, 2).Payload(payload).Build();
        Assert.Equal(0xFFFF, BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(14 + 20 + 6)));
        Assert.True(ParsedPacket.Parse(packet).Udp!.ChecksumValid);
    }

    [Fact]
    public void Fragments_carry_the_checksum_of_the_whole_datagram()
    {
        var data = Enumerable.Range(0, 40).Select(i => (byte)i).ToArray();
        var builder = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2", ip => ip.Id = 99).Udp(1000, 2000).Payload(data);
        var whole = builder.Build();
        var fragments = builder.BuildFragments(27); // rounded down to 24

        Assert.Equal(2, fragments.Length);
        var first = ParsedPacket.Parse(fragments[0]);
        var second = ParsedPacket.Parse(fragments[1]);
        Assert.Equal((0, true, 99), (first.IPv4!.FragmentOffset, first.IPv4.MoreFragments, first.IPv4.Id));
        Assert.Equal((24, false, 99), (second.IPv4!.FragmentOffset, second.IPv4.MoreFragments, second.IPv4.Id));
        Assert.True(first.IPv4.ChecksumValid && second.IPv4.ChecksumValid);
        Assert.Equal(17, second.IPv4.Protocol);
        Assert.Null(second.Udp);
        Assert.Null(first.Udp!.ChecksumValid);
        // Put together, the two payloads are the datagram, checksum and all.
        Assert.Equal(whole[34..], (byte[])[.. fragments[0][34..], .. fragments[1][34..]]);
        // The layers are left as they were.
        Assert.Equal(whole, builder.Build());
    }

    [Fact]
    public void IPv6_fragments_keep_the_hop_by_hop_header_in_front_of_the_fragment_header()
    {
        var builder = new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").HopByHopOptions().Udp(1000, 2000).Payload(new byte[40]);
        var fragments = builder.BuildFragments(24, identification: 0x55);

        Assert.Equal(2, fragments.Length);
        foreach (var (fragment, offset, more) in new[] { (fragments[0], 0, true), (fragments[1], 24, false) })
        {
            var packet = ParsedPacket.Parse(fragment);
            Assert.Equal([0, 44], packet.Extensions.Select(e => (int)e.Protocol));
            Assert.Equal(new ParsedIpv6Fragment(offset, more, 0x55), packet.IPv6Fragment);
            Assert.Equal(17, packet.Extensions[1].NextHeader);
        }
        Assert.Equal(builder.Build()[(14 + 40 + 8)..], (byte[])[.. fragments[0][(14 + 40 + 16)..], .. fragments[1][(14 + 40 + 16)..]]);
    }

    [Fact]
    public void A_packet_that_fits_is_one_fragment_and_only_IP_can_be_fragmented()
    {
        var builder = new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(1, 2);
        Assert.Equal(builder.Build(), Assert.Single(builder.BuildFragments(1480)));
        Assert.Throws<InvalidOperationException>(() => new PacketBuilder().Ethernet().Payload("x").BuildFragments(64));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.BuildFragments(7));
    }

    [Fact]
    public void Type_fields_follow_what_comes_next()
    {
        Assert.Equal(EtherType.P802Ex1, BinaryPrimitives.ReadUInt16BigEndian(new PacketBuilder().Ethernet().Payload("x").Build().AsSpan(12)));
        Assert.Equal(253, new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Payload("x").Build()[14 + 9]);
        Assert.Equal(59, new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Payload("x").Build()[14 + 6]);
        Assert.Equal(41, new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").IPv6("fd00::1", "fd00::2").Build()[14 + 9]);
    }

    [Fact]
    public void What_cannot_be_written_says_so()
    {
        Assert.Contains("IP header", Assert.Throws<InvalidOperationException>(() => new PacketBuilder().Ethernet().Udp(1, 2).Build()).Message);
        // A checksum that is given needs no IP header.
        Assert.Equal(14 + 8, new PacketBuilder().Ethernet().Udp(1, 2, u => u.Checksum = 0).Build().Length);
        Assert.Throws<InvalidOperationException>(() => new PacketBuilder().IPv4("fd00::1", "10.0.0.1").Build());
        Assert.Throws<InvalidOperationException>(() => new PacketBuilder().IPv4("10.0.0.1", "10.0.0.2", ip => ip.Options = new byte[41]).Build());
        Assert.Throws<InvalidOperationException>(() => new PacketBuilder().IPv4("10.0.0.1", "10.0.0.2").Payload(new byte[65536]).Build());
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketBuilder().Vlan(4096));
        Assert.Throws<ArgumentException>(() => new PacketBuilder().Ethernet("0011223344"));
        Assert.Throws<FormatException>(() => new PacketBuilder().Ethernet("not a MAC"));
    }

    [Fact]
    public void Addresses_can_be_given_as_values()
    {
        var packet = new PacketBuilder().Ethernet().IPv4(IPAddress.Loopback, IPAddress.Loopback).Udp(1, 2).Build();
        Assert.Equal(IPAddress.Loopback, ParsedPacket.Parse(packet).IPv4!.Destination);
    }
}
