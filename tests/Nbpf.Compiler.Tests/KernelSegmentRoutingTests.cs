using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The SRv6 helpers in a real kernel: an End.BPF program on the route of a segment, a packet of two segments sent to it over one veth pair, and what the
/// router forwards read from another.
/// </summary>
[Collection(TestCgroup.Collection)] // forwarding is the network namespace's
public class KernelSegmentRoutingTests
{
    private const ushort RTM_NEWROUTE = 24, RTM_NEWNEIGH = 28, NLM_F_EXCL = 0x200, NLM_F_CREATE = 0x400;
    private const ushort RTA_DST = 1, RTA_OIF = 4, RTA_GATEWAY = 5, NDA_DST = 1, NDA_LLADDR = 2, NUD_PERMANENT = 0x80;
    private const byte AF_INET6 = 10, RT_TABLE_MAIN = 254, RTPROT_BOOT = 3, RTN_UNICAST = 1;

    // The packet's offsets in an Ethernet frame: the IPv6 header, then the segment routing header of two segments.
    private const int Ip = 14, Srh = Ip + 40, Udp = Srh + 40;

    private static readonly IPAddress Source = IPAddress.Parse("fd00:214::a"), Segment = IPAddress.Parse("fd00:214::1");
    private static readonly IPAddress Final = IPAddress.Parse("fd00:214:2::2"), Cross = IPAddress.Parse("fd00:214:3::3"); // Cross is in SegmentRoutingHelpers too

    // Next hops with MAC addresses no interface has, so what is forwarded to them is seen and goes no further.
    private static readonly byte[] FinalHop = [0x02, 0, 0, 0, 0x02, 0x02], CrossHop = [0x02, 0, 0, 0, 0x03, 0x03];

    [KernelFact(ProgType = BpfProgType.LwtSeg6Local, MinKernel = "5.15")]
    public void An_SRv6_program_writes_the_headers_tag() => Through("Tag", (frame, answer) =>
    {
        Assert.Equal(1, answer);
        Assert.Equal(FinalHop, frame[..6]);
        Assert.Equal(0x1234, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(Srh + 6)));
    });

    [KernelFact(ProgType = BpfProgType.LwtSeg6Local, MinKernel = "5.15")]
    public void An_SRv6_program_grows_the_header_by_a_TLV() => Through("Pad", (frame, answer) =>
    {
        Assert.Equal(1, answer);
        Assert.Equal(40 + 8 + 12, BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(Ip + 4))); // the header, the TLV and UDP
        Assert.Equal(5, frame[Srh + 1]); // the header's length, in units of eight bytes after the first
        Assert.Equal(new byte[] { 4, 6, 0, 0, 0, 0, 0, 0 }, frame[Udp..(Udp + 8)]);
        Assert.Equal("nbpf"u8.ToArray(), frame[(Udp + 16)..(Udp + 20)]);
    });

    [KernelFact(ProgType = BpfProgType.LwtSeg6Local, MinKernel = "5.15")]
    public void An_SRv6_program_applies_an_action_that_sends_the_packet_to_another_next_hop() => Through("CrossConnect", (frame, answer) =>
    {
        Assert.Equal(1, answer);
        Assert.Equal(CrossHop, frame[..6]);
    });

    /// <summary>
    /// Attaches <paramref name="program"/> to the segment's route, sends the packet until the router forwards it, and gives the frame and what the helper
    /// answered, plus one. What holds for every program is checked here: the next segment became the destination.
    /// </summary>
    private static void Through(string program, Action<byte[], long> check)
    {
        const string forwarding = "/proc/sys/net/ipv6/conf/all/forwarding";
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("SegmentRoutingHelpers"));
        using var into = TestVethPair.Create(); // the test sends into one end, the router receives on the other
        using var onward = TestVethPair.Create(); // the router sends out of one end, the test receives on the other
        var before = File.ReadAllText(forwarding);
        try
        {
            File.WriteAllText(forwarding, "1");
            var (finalGateway, crossGateway) = (IPAddress.Parse("fe80::214:2"), IPAddress.Parse("fe80::214:3"));
            AddNeighbour(onward.Index, finalGateway, FinalHop);
            AddNeighbour(onward.Index, crossGateway, CrossHop);
            AddRoute(Final, onward.Index, finalGateway);
            AddRoute(Cross, onward.Index, crossGateway);
            using var route = obj.Programs[program].AttachLwtRoute(new IPNetwork(Segment, 128), into.PeerName);
            using var sender = new TestPacketSocket(into.Index);
            using var receiver = new TestPacketSocket(onward.PeerIndex);

            var packet = Packet(Convert.FromHexString(File.ReadAllText($"/sys/class/net/{into.PeerName}/address").Trim().Replace(":", "")));
            byte[]? forwarded = null;
            // Sent again while nothing comes: a veth that has only just come up drops what it is given for a moment.
            for (var waited = Stopwatch.StartNew(); forwarded is null && waited.Elapsed < TimeSpan.FromSeconds(10);)
            {
                sender.Send(packet);
                Thread.Sleep(100);
                forwarded = receiver.Drain().FirstOrDefault(IsForwarded);
            }

            Assert.True(forwarded is not null, $"nothing was forwarded; the program's helper answered {obj.Maps["seen"].AsTyped<uint, long>()[0u]} (plus one)");
            Assert.Equal(63, forwarded![Ip + 7]); // forwarded once
            Assert.Equal(Final.GetAddressBytes(), forwarded[(Ip + 24)..(Ip + 40)]);
            Assert.Equal(0, forwarded[Srh + 3]); // no segments left
            check(forwarded, obj.Maps["seen"].AsTyped<uint, long>()[0u]);
        }
        finally
        {
            File.WriteAllText(forwarding, before);
        }
    }

    /// <summary>The test's packet, rather than the neighbour discovery an interface sends of its own.</summary>
    private static bool IsForwarded(byte[] frame) =>
        frame.Length >= Udp && BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) == 0x86DD && frame.AsSpan(Ip + 8, 16).SequenceEqual(Source.GetAddressBytes());

    /// <summary>A UDP datagram to <see cref="Final"/> by way of <see cref="Segment"/>: Ethernet, IPv6, a segment routing header and UDP.</summary>
    private static byte[] Packet(byte[] destinationMac)
    {
        var frame = new byte[Udp + 8 + 4];
        destinationMac.CopyTo(frame, 0);
        new byte[] { 0x02, 0, 0, 0, 0, 0x01 }.CopyTo(frame, 6);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), 0x86DD);

        frame[Ip] = 0x60; // version 6
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(Ip + 4), 40 + 8 + 4);
        frame[Ip + 6] = 43; // a routing header follows
        frame[Ip + 7] = 64;
        Source.GetAddressBytes().CopyTo(frame, Ip + 8);
        Segment.GetAddressBytes().CopyTo(frame, Ip + 24);

        frame[Srh] = 17; // UDP follows
        frame[Srh + 1] = 4; // 40 bytes, in units of eight after the first
        frame[Srh + 2] = 4; // segment routing
        frame[Srh + 3] = 1; // segments left
        frame[Srh + 4] = 1; // the last entry of the list, which is in reverse order
        Final.GetAddressBytes().CopyTo(frame, Srh + 8);
        Segment.GetAddressBytes().CopyTo(frame, Srh + 24);

        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(Udp), 4545);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(Udp + 2), 4546);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(Udp + 4), 8 + 4);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(Udp + 6), 0xFFFF); // nothing on the way checks it
        "nbpf"u8.CopyTo(frame.AsSpan(Udp + 8));
        return frame;
    }

    /// <summary>A route to one address by way of a link-local next hop. It goes when its interface does.</summary>
    private static void AddRoute(IPAddress destination, int interfaceIndex, IPAddress gateway)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_NEWROUTE, (ushort)(RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL), sequence);
        var message = request.Reserve(12); // struct rtmsg: family, dst_len, src_len, tos, table, protocol, scope, type, flags
        message[0] = AF_INET6;
        message[1] = 128;
        message[4] = RT_TABLE_MAIN;
        message[5] = RTPROT_BOOT;
        message[7] = RTN_UNICAST;
        request.AddAttribute(RTA_DST, destination.GetAddressBytes());
        request.AddUInt32(RTA_OIF, (uint)interfaceIndex);
        request.AddAttribute(RTA_GATEWAY, gateway.GetAddressBytes());
        Assert.Equal(0, RtNetlink.Request(request.Build(), sequence, "RTM_NEWROUTE").Ack.Errno);
    }

    /// <summary>A permanent neighbour of an interface, so that nothing has to answer for it.</summary>
    private static void AddNeighbour(int interfaceIndex, IPAddress address, byte[] mac)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_NEWNEIGH, (ushort)(RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL), sequence);
        var message = request.Reserve(12); // struct ndmsg: family, pad1, pad2, ifindex, state, flags, type
        message[0] = AF_INET6;
        BinaryPrimitives.WriteInt32LittleEndian(message[4..], interfaceIndex);
        BinaryPrimitives.WriteUInt16LittleEndian(message[8..], NUD_PERMANENT);
        request.AddAttribute(NDA_DST, address.GetAddressBytes());
        request.AddAttribute(NDA_LLADDR, mac);
        Assert.Equal(0, RtNetlink.Request(request.Build(), sequence, "RTM_NEWNEIGH").Ack.Errno);
    }
}
