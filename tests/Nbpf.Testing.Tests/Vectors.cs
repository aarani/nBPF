using System.Net;
using Nbpf.Kernel;

namespace Nbpf.Testing.Tests;

/// <summary>
/// Packets and the bytes they are. The bytes were checked with tcpdump 4.99 (<c>tcpdump -r … -vvv -e</c>), a decoder of its own: it reads every header as
/// named here and finds every checksum it can check right, the ones of the inner packets, behind a routing header and behind a source route included.
/// </summary>
internal static class Vectors
{
    internal sealed record Vector(Func<byte[]> Build, string Hex)
    {
        internal byte[] Bytes => Convert.FromHexString(Hex);
    }

    internal static readonly Dictionary<string, Vector> All = new()
    {
        ["UDP over IPv4"] = new(
            () => new PacketBuilder().Ethernet().IPv4("192.168.0.1", "192.168.0.199", ip => ip.DontFragment = true).Udp(40000, 53).Payload("hello").Build(),
            "020000000002020000000001080045000021000040004011B8B3C0A80001C0A800C79C400035000D9D7368656C6C6F"),
        ["TCP over IPv4 with options"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2", ip => { ip.Id = 0x1234; ip.Tos = 0x10; })
                .Tcp(49152, 80, TcpFlags.Syn, tcp =>
                {
                    tcp.SequenceNumber = 0x01020304;
                    tcp.Options = [TcpOption.MaximumSegmentSize(1460), TcpOption.SackPermitted, TcpOption.Timestamps(100, 0), TcpOption.NoOperation, TcpOption.WindowScale(7)];
                }).Build(),
            "02000000000202000000000108004510003C12340000400654760A0000010A000002C00000500102030400000000A002FFFF6F430000020405B40402080A000000640000000001030307"),
        ["TCP over IPv6"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2", ip => { ip.TrafficClass = 0xb8; ip.FlowLabel = 0xabcde; })
                .Tcp(443, 50000, TcpFlags.Ack | TcpFlags.Psh, tcp => tcp.AcknowledgmentNumber = 77).Payload("abc").Build(),
            "02000000000202000000000186DD6B8ABCDE00170640FD000000000000000000000000000001FD00000000000000000000000000000201BBC350000000000000004D5018FFFF2C0A0000616263"),
        ["UDP over IPv6"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Udp(1000, 2000).Payload("odd").Build(),
            "02000000000202000000000186DD60000000000B1140FD000000000000000000000000000001FD00000000000000000000000000000203E807D0000B26B76F6464"),
        ["ICMP echo"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").IcmpEchoRequest(7, 1).Payload("ping!").Build(),
            "02000000000202000000000108004500002100000000400166DA0A0000010A0000020800F8260007000170696E6721"),
        ["ICMPv6 echo"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Icmpv6EchoRequest(7, 2).Payload("ping!").Build(),
            "02000000000202000000000186DD60000000000D3A40FD000000000000000000000000000001FD000000000000000000000000000002800085D90007000270696E6721"),
        ["ARP request"] = new(
            () => new PacketBuilder().Ethernet(destination: "ff:ff:ff:ff:ff:ff").ArpRequest("02:00:00:00:00:01", "10.0.0.1", "10.0.0.2").Build(),
            "FFFFFFFFFFFF020000000001080600010800060400010200000000010A0000010000000000000A000002"),
        ["802.1ad and 802.1Q tags"] = new(
            () => new PacketBuilder().Ethernet().Vlan(100, 3, tag => tag.Tpid = EtherType.Vlan8021Ad).Vlan(200).IPv4("10.0.0.1", "10.0.0.2").Udp(1, 2).Build(),
            "02000000000202000000000188A86064810000C808004500001C00000000401166CF0A0000010A000002000100020008EBD8"),
        ["IPv4 options"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2", ip => ip.Options = [0x94, 0x04, 0x00, 0x00]).Udp(5, 6).Payload("x").Build(),
            "020000000002020000000001080046000021000000004011D1C50A0000010A0000029404000000050006000973CE78"),
        ["IPv4 source route"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2", ip => ip.Options = [131, 7, 4, 10, 0, 0, 9]).Udp(5, 6).Payload("x").Build(),
            "020000000002020000000001080047000025000000004011D4B40A0000010A0000028307040A0000090000050006000973C778"),
        ["IPv6 hop-by-hop and destination options"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").HopByHopOptions([5, 2, 0, 0]).DestinationOptions().Udp(5, 6).Payload("x").Build(),
            "02000000000202000000000186DD6000000000190040FD000000000000000000000000000001FD0000000000000000000000000000023C0005020000010011000104000000000005000600098DCC78"),
        ["IPv6 segment routing"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::a")
                .SegmentRoutingHeader([IPAddress.Parse("fd00::a"), IPAddress.Parse("fd00::b")]).Udp(5, 6).Payload("seg").Build(),
            "02000000000202000000000186DD6000000000332B40FD000000000000000000000000000001FD00000000000000000000000000000A1104040101000000FD00000000000000000000000000000B"
            + "FD00000000000000000000000000000A00050006000B2B5A736567"),
        ["VXLAN"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(50000, PacketBuilder.VxlanPort).Vxlan(42)
                .Ethernet("02:00:00:00:01:01", "02:00:00:00:01:02").IPv4("192.168.1.1", "192.168.1.2").Tcp(1234, 80, TcpFlags.Syn).Build(),
            "02000000000202000000000108004500005A00000000401166910A0000010A000002C35012B5004658C50800000000002A00020000000102020000000101080045000028000000004006F77CC0A801"
            + "01C0A8010204D2005000000000000000005002FFFF276D0000"),
        ["Geneve with an option, over IPv6"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Udp(50000, PacketBuilder.GenevePort)
                .Geneve(0xabcdef, geneve => { geneve.Options = [new GeneveOption(0x0102, 0x80, [1, 2, 3, 4])]; geneve.Critical = true; })
                .Ethernet().IPv4("192.168.1.1", "192.168.1.2").Udp(53, 53).Payload("dns").Build(),
            "02000000000202000000000186DD6000000000451140FD000000000000000000000000000001FD000000000000000000000000000002C35017C100451A4B02406558ABCDEF000102800101020304"
            + "02000000000202000000000108004500001F000000004011F77AC0A80101C0A8010200350035000BA4AB646E73"),
        ["Geneve around an IP packet"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(50000, PacketBuilder.GenevePort).Geneve(5)
                .IPv4("192.168.1.1", "192.168.1.2").IcmpEchoReply().Build(),
            "02000000000202000000000108004500004000000000401166AB0A0000010A000002C35017C1002C038200000800000005004500001C000000004001F78DC0A80101C0A801020000FFFD00010001"),
        ["IPv4 in IPv4"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").IPv4("192.168.1.1", "192.168.1.2").Udp(1, 2).Build(),
            "02000000000202000000000108004500003000000000400466C80A0000010A0000024500001C000000004011F77DC0A80101C0A801020001000200087C87"),
        ["IPv6 authentication header"] = new(
            () => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Authentication(0x100, 1).Udp(5, 6).Payload("x").Build(),
            "02000000000202000000000186DD6000000000213340FD000000000000000000000000000001FD0000000000000000000000000000021104000000000100000000010000000000000000000000000005000600098DCC78"),
        ["IPv4 authentication header"] = new(
            () => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Authentication(0x100, 1).Tcp(49152, 80, TcpFlags.Syn).Payload("x").Build(),
            "02000000000202000000000108004500004100000000403366880A0000010A000002060400000000010000000001000000000000000000000000C000005000000000000000005002FFFF638E000078"),
    };
}
