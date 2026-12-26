using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Kernel;
using Xunit;
using Xunit.Sdk;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// <c>bpf_skb_set_tunnel_key</c> and <c>bpf_skb_get_tunnel_key</c> through real tunnel devices: the programs of <see cref="TunnelKeys"/> on a VXLAN device
/// in external mode in each of two network namespaces, what goes over the veth pair between them read from it, and what the receiving side's program
/// read from its map. The sequence flag, which VXLAN has no field for, is seen on a GRE device.
/// </summary>
/// <remarks>
/// <c>struct bpf_tunnel_key</c> was 28 bytes until Linux 5.19 made it 44: the programs give the helpers the 28 every kernel here takes, and the whole
/// structure only where a test is about what 5.19 added, or about a kernel refusing it.
/// </remarks>
public class KernelTunnelKeyTests
{
    private const long Invalid = -22, WrongFamily = -71; // -EINVAL, -EPROTO
    private const ushort TunnelCsum = 0x0001, TunnelHasKey = 0x0004; // linux/if_tunnel.h, the flags a key is read with

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static bool From(int major, int minor) => Environment.OSVersion.Version >= new Version(major, minor);

    private static BpfObject Load() => BpfObject.Load(ObjectWriterTests.WriteObject("TunnelKeys"));

    // ------------------------------------------------------------ the key a program sets and reads, frame by frame

    [TunnelTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_frame_goes_to_the_remote_with_the_id_TOS_and_TTL_the_program_gave_it_and_the_receiver_reads_them(bool ipv6)
    {
        using var net = TunnelTopology.Create("vxlan");
        using var sending = Load();
        using var receiving = Load();
        Route(sending, 0x02, To(net.B.Address(ipv6), 0x123456, tos: 0x28, ttl: 17));
        Route(sending, 0x03, To(net.B.Address(ipv6), 42, tos: 0x48, ttl: 99));
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var ingress = net.B.Attach(receiving.Programs["Decapsulate"], net.B.Tunnel, TcAttachType.Ingress);
        using var sender = net.A.Socket(net.A.Tunnel);
        using var wire = net.B.Socket(net.B.Underlay);

        foreach (var (mac, id, tos, ttl) in new (byte, uint, byte, byte)[] { (0x02, 0x123456, 0x28, 17), (0x03, 42, 0x48, 99) })
        {
            var frame = Frame(net.A.TunnelMac, [0x02, 0, 0, 0, 0x0B, mac], id);
            var sent = SendUntil(sender, wire, frame, f => Vxlan(f, ipv6) is { } v && v.Inner.SequenceEqual(frame) ? v : null, sending);

            Assert.Equal(net.A.Address(ipv6), sent.Source);
            Assert.Equal(net.B.Address(ipv6), sent.Destination);
            Assert.Equal(TunnelTopology.VxlanPort, sent.DestinationPort);
            Assert.Equal(id, sent.Id);
            Assert.Equal(tos, sent.Tos);
            Assert.Equal(ttl, sent.Ttl);
            Assert.False(sent.DontFragment);
            Assert.NotEqual(0, sent.Checksum);
            Assert.Equal(0, Result(sending, 0));

            var read = Received(receiving, id);
            Assert.Equal(0, read.Status);
            Assert.Equal(ipv6 ? WrongFamily : 0, read.AsIpv4);
            Assert.Equal(id, read.TunnelId);
            Assert.Equal(net.A.Address(ipv6), Remote(read, ipv6));
            Assert.Equal(tos, read.Tos);
            Assert.Equal(ttl, read.Ttl);
        }
    }

    [TunnelTheory]
    [InlineData(false, SkbSetTunnelKeyFlags.DontFragment)]
    [InlineData(false, SkbSetTunnelKeyFlags.ZeroCsumTx)]
    [InlineData(false, SkbSetTunnelKeyFlags.DontFragment | SkbSetTunnelKeyFlags.ZeroCsumTx)]
    [InlineData(true, SkbSetTunnelKeyFlags.DontFragment)]
    [InlineData(true, SkbSetTunnelKeyFlags.ZeroCsumTx)]
    public void The_flags_decide_the_checksum_and_the_dont_fragment_bit_of_the_outer_packet(bool ipv6, SkbSetTunnelKeyFlags flags)
    {
        using var net = TunnelTopology.Create("vxlan");
        using var sending = Load();
        using var receiving = Load();
        Route(sending, 0x02, To(net.B.Address(ipv6), 7, flags: flags));
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var ingress = net.B.Attach(receiving.Programs["Decapsulate"], net.B.Tunnel, TcAttachType.Ingress);
        using var sender = net.A.Socket(net.A.Tunnel);
        using var wire = net.B.Socket(net.B.Underlay);
        var frame = Frame(net.A.TunnelMac, net.B.TunnelMac, 7);

        var sent = SendUntil(sender, wire, frame, f => Vxlan(f, ipv6) is { } v && v.Inner.SequenceEqual(frame) ? v : null, sending);

        Assert.Equal((flags & SkbSetTunnelKeyFlags.ZeroCsumTx) != 0, sent.Checksum == 0);
        // IPv6 has no such bit: the flag is taken, and there is nothing it changes.
        Assert.Equal(!ipv6 && (flags & SkbSetTunnelKeyFlags.DontFragment) != 0, sent.DontFragment);
        Assert.Equal(0, Result(sending, 0));
        Assert.Equal(7u, Received(receiving, 7).TunnelId);
    }

    [TunnelTheory(MinKernel = "5.19")]
    [InlineData(false)]
    [InlineData(true)]
    public void The_whole_key_chooses_the_source_address_and_the_receiver_reads_the_address_it_was_sent_to(bool ipv6)
    {
        using var net = TunnelTopology.Create("vxlan");
        using var sending = Load();
        using var receiving = Load();
        // Two addresses on the sending side and a route with each: whichever the kernel would take by itself, one of the two is not it.
        var second = net.A.AddSecondAddress(ipv6);
        Route(sending, 0x02, To(net.B.Address(ipv6), 5000, local: net.A.Address(ipv6)));
        Route(sending, 0x03, To(net.B.Address(ipv6), 5001, local: second));
        using var egress = net.A.Attach(sending.Programs["EncapsulateWhole"], net.A.Tunnel, TcAttachType.Egress);
        using var ingress = net.B.Attach(receiving.Programs["DecapsulateWhole"], net.B.Tunnel, TcAttachType.Ingress);
        using var sender = net.A.Socket(net.A.Tunnel);
        using var wire = net.B.Socket(net.B.Underlay);

        foreach (var (mac, id, source) in new (byte, uint, IPAddress)[] { (0x02, 5000, net.A.Address(ipv6)), (0x03, 5001, second) })
        {
            var frame = Frame(net.A.TunnelMac, [0x02, 0, 0, 0, 0x0B, mac], id);
            var sent = SendUntil(sender, wire, frame, f => Vxlan(f, ipv6) is { } v && v.Inner.SequenceEqual(frame) ? v : null, sending);

            Assert.Equal(source, sent.Source);
            var read = Received(receiving, id);
            Assert.Equal(0, read.Status);
            Assert.Equal(source, Remote(read, ipv6));
            Assert.Equal(net.B.Address(ipv6), Address(ipv6, read.Local0, read.Local1, read.Local2, read.Local3));
        }
    }

    [TunnelTheory(MinKernel = "6.1")]
    [InlineData(false)]
    [InlineData(true)]
    public void A_key_read_with_its_flags_says_whether_the_packet_had_a_checksum(bool ipv6)
    {
        using var net = TunnelTopology.Create("vxlan");
        using var sending = Load();
        using var receiving = Load();
        Route(sending, 0x02, To(net.B.Address(ipv6), 8));
        Route(sending, 0x03, To(net.B.Address(ipv6), 9, flags: SkbSetTunnelKeyFlags.ZeroCsumTx));
        receiving.Maps["readFlags"].AsTyped<uint, ulong>()[0u] = (ulong)SkbGetTunnelKeyFlags.Flags;
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var ingress = net.B.Attach(receiving.Programs["Decapsulate"], net.B.Tunnel, TcAttachType.Ingress);
        using var sender = net.A.Socket(net.A.Tunnel);
        using var wire = net.B.Socket(net.B.Underlay);

        foreach (var (mac, id, expected) in new (byte, uint, int)[] { (0x02, 8, TunnelHasKey | TunnelCsum), (0x03, 9, TunnelHasKey) })
        {
            var frame = Frame(net.A.TunnelMac, [0x02, 0, 0, 0, 0x0B, mac], id);
            SendUntil(sender, wire, frame, f => Vxlan(f, ipv6) is { } v && v.Inner.SequenceEqual(frame) ? v : null, sending);

            var read = Received(receiving, id);
            Assert.Equal(0, read.Status);
            Assert.Equal(expected, read.TunnelFlags & (TunnelHasKey | TunnelCsum));
        }
    }

    // ------------------------------------------------------------ end to end

    [TunnelTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_datagram_and_its_answer_cross_the_overlay_with_both_programs_on_both_sides(bool ipv6)
    {
        using var net = TunnelTopology.Create("vxlan");
        using var atA = Load();
        using var atB = Load();
        // To the other side's device, and to everyone (the address resolution that precedes the datagram), with a different id each way.
        foreach (var mac in new byte[] { 0x02, 0xFF })
            Route(atA, mac, To(net.B.Address(ipv6), 100));
        foreach (var mac in new byte[] { 0x01, 0xFF })
            Route(atB, mac, To(net.A.Address(ipv6), 200));
        using var aOut = net.A.Attach(atA.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var aIn = net.A.Attach(atA.Programs["Decapsulate"], net.A.Tunnel, TcAttachType.Ingress);
        using var bOut = net.B.Attach(atB.Programs["Encapsulate"], net.B.Tunnel, TcAttachType.Egress);
        using var bIn = net.B.Attach(atB.Programs["Decapsulate"], net.B.Tunnel, TcAttachType.Ingress);
        using var a = net.A.Namespace.Run(() => new UdpClient(new IPEndPoint(net.A.Overlay, 4545)));
        using var b = net.B.Namespace.Run(() => new UdpClient(new IPEndPoint(net.B.Overlay, 4546)));

        var (question, from) = Exchange(a, new IPEndPoint(net.B.Overlay, 4546), b, "ping"u8.ToArray());
        Assert.Equal("ping"u8.ToArray(), question);
        Assert.Equal(new IPEndPoint(net.A.Overlay, 4545), from);
        var (answer, answeredFrom) = Exchange(b, from, a, "pong"u8.ToArray());
        Assert.Equal("pong"u8.ToArray(), answer);
        Assert.Equal(new IPEndPoint(net.B.Overlay, 4546), answeredFrom);

        Assert.Equal(net.A.Address(ipv6), Remote(Received(atB, 100), ipv6));
        Assert.Equal(net.B.Address(ipv6), Remote(Received(atA, 200), ipv6));
    }

    // ------------------------------------------------------------ GRE, which numbers its packets

    [TunnelTheory(Device = "gretap")]
    [InlineData(SkbSetTunnelKeyFlags.SeqNumber)]
    [InlineData(SkbSetTunnelKeyFlags.ZeroCsumTx)]
    public void The_flags_decide_the_fields_of_a_GRE_header(SkbSetTunnelKeyFlags flags)
    {
        using var net = TunnelTopology.Create("gretap");
        using var sending = Load();
        Route(sending, 0x02, To(net.B.Address4, 77, flags: flags));
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var sender = net.A.Socket(net.A.Tunnel);
        using var wire = net.B.Socket(net.B.Underlay);
        var sequences = new List<uint>();

        for (uint number = 1; number <= 2; number++)
        {
            var frame = Frame(net.A.TunnelMac, net.B.TunnelMac, number);
            var sent = SendUntil(sender, wire, frame, f => Gre(f) is { } g && g.Inner.SequenceEqual(frame) ? g : null, sending);

            Assert.Equal((flags & SkbSetTunnelKeyFlags.ZeroCsumTx) == 0, sent.HasChecksum);
            Assert.Equal(77u, sent.Key);
            Assert.Equal((flags & SkbSetTunnelKeyFlags.SeqNumber) != 0, sent.Sequence is not null);
            if (sent.Sequence is { } sequence)
                sequences.Add(sequence);
        }

        if (sequences.Count > 0)
            Assert.True(sequences[1] > sequences[0], $"the sequence numbers are {sequences[0]} and {sequences[1]}");
    }

    [TunnelFact(Device = "gretap", MinKernel = "6.3")]
    public void The_no_key_flag_leaves_the_key_out_of_a_GRE_header()
    {
        using var net = TunnelTopology.Create("gretap");
        using var sending = Load();
        Route(sending, 0x02, To(net.B.Address4, 77, flags: SkbSetTunnelKeyFlags.NoTunnelKey));
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var sender = net.A.Socket(net.A.Tunnel);
        using var wire = net.B.Socket(net.B.Underlay);
        var frame = Frame(net.A.TunnelMac, net.B.TunnelMac, 1);

        var sent = SendUntil(sender, wire, frame, f => Gre(f) is { } g && g.Inner.SequenceEqual(frame) ? g : null, sending);

        Assert.Null(sent.Key);
    }

    // ------------------------------------------------------------ what the helpers refuse

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void Setting_a_key_refuses_sizes_flags_and_members_the_kernel_does_not_know()
    {
        using var obj = Load();

        obj.Programs["SetSizes"].TestRun(new byte[64]);

        Assert.Equal(From(5, 19) ? 0 : Invalid, Result(obj, 1)); // the whole type, 44 bytes
        Assert.Equal(0, Result(obj, 2)); // 28
        Assert.Equal(0, Result(obj, 3)); // 24
        Assert.Equal(0, Result(obj, 4)); // 8
        Assert.Equal(Invalid, Result(obj, 5)); // 12, which the structure never was
        Assert.Equal(Invalid, Result(obj, 6)); // an unknown flag
        Assert.Equal(From(6, 3) ? 0 : Invalid, Result(obj, 7)); // BPF_F_NO_TUNNEL_KEY
        Assert.Equal(Invalid, Result(obj, 8)); // tunnel_ext
        Assert.Equal(Invalid, Result(obj, 9)); // a flow label for IPv4
        Assert.Equal(0, Result(obj, 10)); // and for IPv6
    }

    [TunnelTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reading_a_key_refuses_the_wrong_family_and_sizes_and_flags_the_kernel_does_not_know(bool ipv6)
    {
        using var net = TunnelTopology.Create("vxlan");
        using var sending = Load();
        using var receiving = Load();
        Route(sending, 0x02, To(net.B.Address(ipv6), 42));
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Tunnel, TcAttachType.Egress);
        using var ingress = net.B.Attach(receiving.Programs["GetSizes"], net.B.Tunnel, TcAttachType.Ingress);
        using var sender = net.A.Socket(net.A.Tunnel);
        var frame = Frame(net.A.TunnelMac, net.B.TunnelMac, 1);

        SendUntilRun(sender, frame, receiving);

        long asIpv4 = ipv6 ? WrongFamily : 0, asIpv6 = ipv6 ? 0 : WrongFamily;
        Assert.Equal(asIpv4, Result(receiving, 16)); // 28 bytes
        Assert.Equal(ipv6 ? 0 : 42, Result(receiving, 17));
        Assert.Equal(asIpv6, Result(receiving, 18)); // 28 bytes, as IPv6
        Assert.Equal(ipv6 ? 42 : 0, Result(receiving, 19));
        Assert.Equal(ipv6 ? WrongFamily : From(5, 19) ? 0 : Invalid, Result(receiving, 20)); // the whole type
        Assert.Equal(asIpv4, Result(receiving, 21)); // 24
        Assert.Equal(asIpv4, Result(receiving, 22)); // 8
        Assert.Equal(ipv6 ? 0 : 42, Result(receiving, 23));
        Assert.Equal(ipv6 ? 0 : HostOrder(net.A.Address4), Result(receiving, 24));
        Assert.Equal(ipv6 ? WrongFamily : Invalid, Result(receiving, 25)); // 12
        Assert.Equal(Invalid, Result(receiving, 26)); // an unknown flag
        Assert.Equal(From(6, 1) ? asIpv4 : Invalid, Result(receiving, 27)); // BPF_F_TUNINFO_FLAGS
        Assert.Equal(ipv6 ? Invalid : WrongFamily, Result(receiving, 28)); // 8 bytes hold no IPv6 address
        Assert.Equal(asIpv6, Result(receiving, 29)); // 24, as IPv6
        Assert.Equal(ipv6 && !From(5, 19) ? Invalid : asIpv6, Result(receiving, 30)); // the whole type, as IPv6
    }

    [TunnelFact]
    public void A_device_that_is_no_tunnel_has_no_key_to_read_and_ignores_the_one_set()
    {
        using var net = TunnelTopology.Create("vxlan");
        using var sending = Load();
        using var receiving = Load();
        Route(sending, net.B.Number, To(net.B.Address4, 42));
        using var egress = net.A.Attach(sending.Programs["Encapsulate"], net.A.Underlay, TcAttachType.Egress);
        using var ingress = net.B.Attach(receiving.Programs["GetSizes"], net.B.Underlay, TcAttachType.Ingress);
        using var sender = net.A.Socket(net.A.Underlay);
        using var wire = net.B.Socket(net.B.Underlay);
        var frame = Frame(net.A.UnderlayMac, net.B.UnderlayMac, 1);

        // Sent as it was, with no encapsulation: the veth has no use for the key.
        SendUntil(sender, wire, frame, f => f.SequenceEqual(frame) ? f : null, sending);
        SendUntilRun(sender, frame, receiving);

        Assert.Equal(0, Result(sending, 0));
        foreach (uint slot in new uint[] { 16, 18, 20, 21, 22, 25, 26, 27, 28, 29, 30 })
            Assert.Equal(Invalid, Result(receiving, slot));
        Assert.Equal(0, Result(receiving, 17)); // cleared, not left as the program had it
        Assert.Equal(0, Result(receiving, 19));
    }

    // ------------------------------------------------------------ helpers

    private static void Route(BpfObject obj, byte lastByteOfMac, TunnelRoute route) =>
        obj.Maps["routes"].AsTyped<uint, TunnelRoute>().Update((uint)lastByteOfMac, route);

    private static TunnelRoute To(
        IPAddress remote, uint id, byte tos = 0, byte ttl = 64, SkbSetTunnelKeyFlags flags = default, IPAddress? local = null)
    {
        var route = new TunnelRoute { TunnelId = id, Tos = tos, Ttl = ttl, Flags = (ulong)flags };
        var ipv6 = remote.AddressFamily == AddressFamily.InterNetworkV6;
        if (ipv6)
            route.Flags |= (ulong)SkbSetTunnelKeyFlags.TuninfoIpv6;
        (route.Remote0, route.Remote1, route.Remote2, route.Remote3) = Words(remote);
        if (local is not null)
            (route.Local0, route.Local1, route.Local2, route.Local3) = Words(local);
        return route;
    }

    /// <summary>An address as <c>bpf_tunnel_key</c> holds it: IPv4 in host order, IPv6 as it is on the wire.</summary>
    private static (uint, uint, uint, uint) Words(IPAddress address)
    {
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return ((uint)HostOrder(address), 0, 0, 0);
        var words = MemoryMarshal.Cast<byte, uint>(address.GetAddressBytes());
        return (words[0], words[1], words[2], words[3]);
    }

    private static long HostOrder(IPAddress address) => BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());

    private static IPAddress Address(bool ipv6, uint word0, uint word1, uint word2, uint word3)
    {
        if (!ipv6)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, word0);
            return new IPAddress(bytes);
        }

        uint[] words = [word0, word1, word2, word3];
        return new IPAddress(MemoryMarshal.AsBytes(words.AsSpan()));
    }

    private static IPAddress Remote(TunnelReceived read, bool ipv6) => Address(ipv6, read.Remote0, read.Remote1, read.Remote2, read.Remote3);

    private static long Result(BpfObject obj, uint slot) => obj.Maps["results"].AsTyped<uint, long>()[slot];

    /// <summary>What the receiving program recorded under a tunnel id, once it has.</summary>
    private static TunnelReceived Received(BpfObject obj, uint id)
    {
        var map = obj.Maps["received"].AsTyped<uint, TunnelReceived>();
        for (var waited = Stopwatch.StartNew(); waited.Elapsed < Patience; Thread.Sleep(10))
        {
            if (map.TryGetValue(id, out var read))
                return read;
        }

        throw new XunitException(map.TryGetValue(0, out var failed)
            ? $"nothing arrived with tunnel id {id}; reading a key answered {failed.AsIpv4} as IPv4 and {failed.Status} at last"
            : $"nothing arrived with tunnel id {id}");
    }

    /// <summary>A UDP datagram in an Ethernet frame on the overlay, told apart from others by <paramref name="mark"/>.</summary>
    private static byte[] Frame(byte[] source, byte[] destination, uint mark)
    {
        var frame = new byte[14 + 20 + 8 + 8];
        destination.CopyTo(frame, 0);
        source.CopyTo(frame, 6);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), 0x0800);
        frame[14] = 0x45;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(16), 20 + 8 + 8);
        frame[22] = 64;
        frame[23] = 17;
        new byte[] { 10, 10, 0, 1 }.CopyTo(frame, 26);
        new byte[] { 10, 10, 0, 2 }.CopyTo(frame, 30);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(34), 4545);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(36), 4546);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(38), 8 + 8);
        "nbpf"u8.CopyTo(frame.AsSpan(42));
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(46), mark);
        return frame;
    }

    /// <summary>A VXLAN packet as it went over the veth pair.</summary>
    private sealed record VxlanPacket(
        IPAddress Source, IPAddress Destination, byte Tos, byte Ttl, bool DontFragment, ushort DestinationPort, ushort Checksum, uint Id, byte[] Inner);

    private static VxlanPacket? Vxlan(byte[] frame, bool ipv6)
    {
        const int Ip = 14;
        var udp = Ip + (ipv6 ? 40 : 20);
        if (frame.Length < udp + 16 || BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) != (ipv6 ? 0x86DD : 0x0800)
            || frame[ipv6 ? Ip + 6 : Ip + 9] != 17 || BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(udp + 2)) != TunnelTopology.VxlanPort)
            return null;

        var header = udp + 8;
        Assert.Equal(0x08, frame[header]); // the VNI is valid
        return new VxlanPacket(
            new IPAddress(ipv6 ? frame.AsSpan(Ip + 8, 16) : frame.AsSpan(Ip + 12, 4)),
            new IPAddress(ipv6 ? frame.AsSpan(Ip + 24, 16) : frame.AsSpan(Ip + 16, 4)),
            ipv6 ? (byte)(BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(Ip)) >> 4) : frame[Ip + 1],
            frame[ipv6 ? Ip + 7 : Ip + 8],
            !ipv6 && (frame[Ip + 6] & 0x40) != 0,
            BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(udp + 2)),
            BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(udp + 6)),
            BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(header + 4)) >> 8,
            frame[(header + 8)..]);
    }

    /// <summary>A GRE packet as it went over the veth pair; the fields its flags say it has.</summary>
    private sealed record GrePacket(bool HasChecksum, uint? Key, uint? Sequence, byte[] Inner);

    private static GrePacket? Gre(byte[] frame)
    {
        const int Ip = 14, Header = Ip + 20;
        if (frame.Length < Header + 4 || BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) != 0x0800 || frame[Ip + 9] != 47)
            return null;

        var flags = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(Header));
        Assert.Equal(0x6558, BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(Header + 2))); // an Ethernet frame follows
        var at = Header + 4;
        var checksum = (flags & 0x8000) != 0;
        if (checksum)
            at += 4;
        uint? key = null, sequence = null;
        if ((flags & 0x2000) != 0)
        {
            key = BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(at));
            at += 4;
        }

        if ((flags & 0x1000) != 0)
        {
            sequence = BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(at));
            at += 4;
        }

        return new GrePacket(checksum, key, sequence, frame[at..]);
    }

    /// <summary>
    /// Sends the frame until <paramref name="match"/> takes one of the frames on the wire: a device that has only just come up drops what it is given
    /// for a moment, and the underlay's addresses are resolved on the first packet.
    /// </summary>
    private static T SendUntil<T>(TestPacketSocket sender, TestPacketSocket wire, byte[] frame, Func<byte[], T?> match, BpfObject sending)
        where T : class
    {
        for (var waited = Stopwatch.StartNew(); waited.Elapsed < Patience;)
        {
            sender.Send(frame);
            Thread.Sleep(50);
            if (wire.Drain().Select(match).FirstOrDefault(m => m is not null) is { } found)
                return found;
        }

        throw new XunitException($"the frame did not go over the wire; setting its key answered {Result(sending, 0)}");
    }

    /// <summary>Sends the frame until GetSizes has run.</summary>
    private static void SendUntilRun(TestPacketSocket sender, byte[] frame, BpfObject receiving)
    {
        for (var waited = Stopwatch.StartNew(); Result(receiving, 31) == 0; Thread.Sleep(50))
        {
            Assert.True(waited.Elapsed < Patience, "nothing arrived");
            sender.Send(frame);
        }
    }

    /// <summary>Sends a datagram until the other side has it: the first ones can be lost while the two sides resolve each other.</summary>
    private static (byte[] Payload, IPEndPoint From) Exchange(UdpClient from, IPEndPoint to, UdpClient at, byte[] payload)
    {
        at.Client.ReceiveTimeout = 200;
        for (var waited = Stopwatch.StartNew(); waited.Elapsed < Patience;)
        {
            from.Send(payload, payload.Length, to);
            try
            {
                IPEndPoint? source = null;
                var received = at.Receive(ref source);
                // A copy of the datagram before, sent again while its answer was on the way.
                if (received.SequenceEqual(payload))
                    return (received, source!);
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.TimedOut)
            {
            }
        }

        throw new XunitException($"nothing arrived at {to}");
    }
}

/// <summary>A fact about a tunnel device of the running kernel's: skipped where programs cannot be loaded or the device cannot be made.</summary>
[TraitDiscoverer(KernelTraitDiscoverer.TypeName, KernelTraitDiscoverer.AssemblyName)]
public sealed class TunnelFactAttribute : FactAttribute, ITraitAttribute
{
    public string Device { get; set; } = "vxlan";

    /// <summary>The oldest kernel the test can run on, such as "5.19".</summary>
    public string? MinKernel { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? TunnelRequirement.SkipReason(Device, MinKernel);
        set => base.Skip = value;
    }
}

/// <summary>The <see cref="TheoryAttribute"/> form of <see cref="TunnelFactAttribute"/>.</summary>
[TraitDiscoverer(KernelTraitDiscoverer.TypeName, KernelTraitDiscoverer.AssemblyName)]
public sealed class TunnelTheoryAttribute : TheoryAttribute, ITraitAttribute
{
    public string Device { get; set; } = "vxlan";

    public string? MinKernel { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? TunnelRequirement.SkipReason(Device, MinKernel);
        set => base.Skip = value;
    }
}

internal static class TunnelRequirement
{
    internal static string? SkipReason(string device, string? minKernel) =>
        KernelRequirement.SkipReason(BpfProgType.SchedCls)
        ?? (minKernel is { } oldest && Environment.OSVersion.Version < Version.Parse(oldest) ? $"needs Linux {oldest}" : null)
        ?? TunnelTopology.SkipReason(device);
}
