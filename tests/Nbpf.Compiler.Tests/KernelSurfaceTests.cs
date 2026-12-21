using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The parts of the authoring surface that run on the host: header layouts, byte order,
/// and the packet cursor. The sizes must equal clang's, since the compiler emits loads
/// at these offsets and the oracles use the C structs.
/// </summary>
public class KernelSurfaceTests
{
    /// <summary>The sizes clang gives the same structures, since the compiler emits loads at these offsets and the oracles use the C structs.</summary>
    [Fact]
    public void Header_sizes_match_the_wire_formats()
    {
        Assert.Equal(14, Unsafe.SizeOf<Ethhdr>());
        Assert.Equal(4, Unsafe.SizeOf<VlanHdr>());
        Assert.Equal(20, Unsafe.SizeOf<Iphdr>());
        Assert.Equal(40, Unsafe.SizeOf<Ipv6hdr>());
        Assert.Equal(8, Unsafe.SizeOf<Udphdr>());
        Assert.Equal(20, Unsafe.SizeOf<Tcphdr>());
        Assert.Equal(8, Unsafe.SizeOf<Icmphdr>());
        Assert.Equal(8, Unsafe.SizeOf<Icmp6hdr>());
        Assert.Equal(8, Unsafe.SizeOf<Arphdr>());
    }

    /// <summary>An IPv4/UDP frame with the given IHL (in words) and UDP destination port.</summary>
    private static byte[] UdpFrame(int ihl = 5, ushort destPort = 13132)
    {
        var frame = new byte[14 + ihl * 4 + 8];
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), 0x0800);
        frame[14] = (byte)(0x40 | ihl);
        frame[14 + 9] = 17;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(14 + 12), 0x0A000001);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(14 + 16), 0x0A000002);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(14 + ihl * 4 + 2), destPort);
        return frame;
    }

    [Fact]
    public void Headers_return_host_order_values()
    {
        var ctx = new XdpContext(UdpFrame(ihl: 6, destPort: 13132));
        var p = ctx.Packet;

        Assert.True(p.TryRead(out Ethhdr eth));
        Assert.Equal(EtherType.Ip, eth.HProto);

        Assert.True(p.TryRead(14, out Iphdr ip));
        Assert.Equal(4, ip.Version);
        Assert.Equal(6, ip.Ihl);
        Assert.Equal(IpProto.Udp, ip.Protocol);
        Assert.Equal(0x0A000001u, ip.Saddr);
        Assert.Equal(0x0A000002u, ip.Daddr);
        Assert.Equal(ip.Saddr, ip.Addrs.Saddr); // the kernel's struct group, the same bytes

        Assert.True(p.TryRead(14 + ip.Ihl * 4, out Udphdr udp));
        Assert.Equal(13132, udp.Dest);
    }

    [Fact]
    public void Ethernet_and_vlan_headers_read_the_bytes_on_the_wire()
    {
        byte[] frame =
        [
            0x02, 0x11, 0x22, 0x33, 0x44, 0x55, // destination MAC
            0x02, 0x66, 0x77, 0x88, 0x99, 0xAA, // source MAC
            0x81, 0x00,                         // 802.1Q
            0x20, 0x64,                         // priority 1, VLAN 100
            0x86, 0xDD,                         // then IPv6
        ];
        var packet = new XdpContext(frame).Packet;

        Assert.True(packet.TryRead(out Ethhdr eth));
        Assert.Equal(EtherType.Vlan8021Q, eth.HProto);
        Assert.Equal(6, ((ReadOnlySpan<byte>)eth.HDest).Length);
        Assert.Equal((0x02, 0x55), (eth.HDest[0], eth.HDest[5]));
        Assert.Equal((0x02, 0xAA), (eth.HSource[0], eth.HSource[5]));

        Assert.True(packet.TryRead(14, out VlanHdr vlan));
        Assert.Equal(0x2064, vlan.HVlanTCI);
        Assert.Equal(EtherType.Ipv6, vlan.HVlanEncapsulatedProto);
    }

    [Fact]
    public void An_ipv6_header_reads_its_bit_fields_and_its_addresses()
    {
        var frame = new byte[40];
        frame[0] = 0x6A;                 // version 6, traffic class high nibble A
        frame[1] = 0xB1;                 // traffic class low nibble B, flow label high nibble 1
        frame[2] = 0x23;
        frame[3] = 0x45;                 // flow label 0x12345
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), 1234);
        frame[6] = 58;                   // ICMPv6
        frame[7] = 64;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(8), 0x20010DB8);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(24), 0xFE800000);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(36), 2);

        Assert.True(new XdpContext(frame).Packet.TryRead(out Ipv6hdr ip6));
        Assert.Equal((6, 0xA), (ip6.Version, ip6.Priority));
        Assert.Equal((0xB1, 0x23, 0x45), (ip6.FlowLbl[0], ip6.FlowLbl[1], ip6.FlowLbl[2]));
        Assert.Equal(1234, ip6.PayloadLen);
        Assert.Equal(IpProto.Icmpv6, ip6.Nexthdr);
        Assert.Equal(64, ip6.HopLimit);
        Assert.Equal(0x20010DB8u, ip6.Saddr.In6U.U6Addr32[0].Value);
        Assert.Equal(1u, ip6.Saddr.In6U.U6Addr32[3].Value);
        Assert.Equal(0x20, ip6.Saddr.In6U.U6Addr8[0]);
        Assert.Equal(0xFE80, ip6.Daddr.In6U.U6Addr16[0].Value);
        Assert.Equal(2u, ip6.Daddr.In6U.U6Addr32[3].Value);
    }

    [Fact]
    public void A_tcp_header_reads_ports_sequence_numbers_and_each_flag()
    {
        var frame = new byte[20];
        BinaryPrimitives.WriteUInt16BigEndian(frame, 443);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2), 51000);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(4), 0x01020304);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(8), 0xA0B0C0D0);
        frame[12] = 0x80;                // data offset 8 words
        frame[13] = 0x12;                // SYN and ACK
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(14), 65535);

        Assert.True(new XdpContext(frame).Packet.TryRead(out Tcphdr tcp));
        Assert.Equal((443, 51000), (tcp.Source, tcp.Dest));
        Assert.Equal((0x01020304u, 0xA0B0C0D0u), (tcp.Seq, tcp.AckSeq));
        Assert.Equal(8, tcp.Doff);
        Assert.Equal((1, 1), (tcp.Syn, tcp.Ack));
        Assert.Equal((0, 0, 0, 0, 0, 0), (tcp.Fin, tcp.Rst, tcp.Psh, tcp.Urg, tcp.Ece, tcp.Cwr));
        Assert.Equal(65535, tcp.Window);
    }

    [Fact]
    public void Setting_a_field_writes_the_bytes_in_wire_order_and_leaves_the_bits_around_it()
    {
        var frame = new byte[20 + 20];
        frame[0] = 0x45;
        var packet = new XdpContext(frame).Packet;

        ref var ip = ref packet.RefAt<Iphdr>(0);
        ip.TotLen = 0x1234;
        ip.Saddr = 0xC0A80001;
        ip.Ihl = 0xF;
        Assert.Equal((0x12, 0x34), (frame[2], frame[3]));
        Assert.Equal([0xC0, 0xA8, 0x00, 0x01], frame[12..16]);
        Assert.Equal(0x4F, frame[0]); // the version, the other half of the byte, is as it was

        ref var tcp = ref packet.RefAt<Tcphdr>(20);
        tcp.Doff = 5;
        tcp.Fin = 1;
        tcp.Syn = 1;
        tcp.Fin = 0;
        tcp.Dest = 80;
        Assert.Equal((0x50, 0x02), (frame[20 + 12], frame[20 + 13]));
        Assert.Equal((0x00, 0x50), (frame[22], frame[23]));
    }

    [Fact]
    public void TryRead_succeeds_only_when_the_whole_header_is_in_the_packet()
    {
        var frame = UdpFrame();
        var full = new XdpContext(frame).Packet;
        Assert.True(full.TryRead(frame.Length - 8, out Udphdr _));
        Assert.False(full.TryRead(frame.Length - 7, out Udphdr _));
        Assert.False(full.TryRead(frame.Length, out Udphdr _));

        var truncated = new XdpContext(frame.AsSpan(0, 13)).Packet;
        Assert.False(truncated.TryRead(out Ethhdr _));
    }

    [Fact]
    public void TryRead_rejects_negative_and_huge_offsets_and_zeroes_the_output()
    {
        var packet = new XdpContext(UdpFrame()).Packet;

        Assert.False(packet.TryRead(-1, out Ethhdr negative));
        Assert.Equal(0, negative.HProto);
        Assert.False(packet.TryRead(int.MaxValue, out Ethhdr huge));
        Assert.Equal(0, huge.HProto);
    }

    [Fact]
    public void RefAt_reads_in_place_and_throws_out_of_range()
    {
        var frame = UdpFrame();
        var packet = new XdpContext(frame).Packet;

        Assert.Equal(IpProto.Udp, packet.RefAt<Iphdr>(14).Protocol);
        Assert.Throws<ArgumentOutOfRangeException>(() => new XdpContext(frame).Packet.RefAt<Udphdr>(frame.Length - 1));
    }
    [Fact]
    public unsafe void Raw_pointers_span_exactly_the_frame()
    {
        var frame = new byte[64];
        fixed (byte* start = frame)
        {
            var ctx = new XdpContext(frame);
            Assert.True(ctx.Data == start);
            Assert.True(ctx.DataEnd == start + 64);
        }
    }

    [Fact]
    public void Atomics_work_on_the_host()
    {
        ulong n = 5;
        Atomic.Add(ref n, 2);
        Assert.Equal(7ul, n);
        Assert.Equal(7ul, Atomic.FetchAdd(ref n, 3));
        Assert.Equal(10ul, n);
    }

    [Fact]
    public void Stubs_refuse_to_run_on_the_host()
    {
        Assert.Throws<NotSupportedException>(() => Bpf.KtimeGetNs());
        Assert.Throws<NotSupportedException>(() => Bpf.GetCurrentPidTgid());
    }
}
