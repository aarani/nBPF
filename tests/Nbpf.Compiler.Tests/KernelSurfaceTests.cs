using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The parts of the authoring surface that run on the host: header layouts, byte order,
/// and the packet cursor. The sizes must equal clang's, since the compiler emits loads
/// at these offsets and the oracles use the C structs.
/// </summary>
public class KernelSurfaceTests
{
    [Fact]
    public void Header_sizes_match_the_wire_formats()
    {
        Assert.Equal(EthHdr.Size, Unsafe.SizeOf<EthHdr>());
        Assert.Equal(Ipv4Hdr.Size, Unsafe.SizeOf<Ipv4Hdr>());
        Assert.Equal(UdpHdr.Size, Unsafe.SizeOf<UdpHdr>());
        Assert.Equal(14, EthHdr.Size);
        Assert.Equal(20, Ipv4Hdr.Size);
        Assert.Equal(8, UdpHdr.Size);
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

        Assert.True(p.TryRead(out EthHdr eth));
        Assert.Equal(EtherType.IPv4, eth.Proto);

        Assert.True(p.TryRead(EthHdr.Size, out Ipv4Hdr ip));
        Assert.Equal(4, ip.Version);
        Assert.Equal(24, ip.HeaderLength);
        Assert.Equal(IpProto.Udp, ip.Protocol);
        Assert.Equal(0x0A000001u, ip.SourceAddress);
        Assert.Equal(0x0A000002u, ip.DestAddress);

        Assert.True(p.TryRead(EthHdr.Size + ip.HeaderLength, out UdpHdr udp));
        Assert.Equal(13132, udp.DestPort);
    }

    [Fact]
    public void TryRead_succeeds_only_when_the_whole_header_is_in_the_packet()
    {
        var frame = UdpFrame();
        var full = new XdpContext(frame).Packet;
        Assert.True(full.TryRead(frame.Length - UdpHdr.Size, out UdpHdr _));
        Assert.False(full.TryRead(frame.Length - UdpHdr.Size + 1, out UdpHdr _));
        Assert.False(full.TryRead(frame.Length, out UdpHdr _));

        var truncated = new XdpContext(frame.AsSpan(0, 13)).Packet;
        Assert.False(truncated.TryRead(out EthHdr _));
    }

    [Fact]
    public void TryRead_rejects_negative_and_huge_offsets_and_zeroes_the_output()
    {
        var packet = new XdpContext(UdpFrame()).Packet;

        Assert.False(packet.TryRead(-1, out EthHdr negative));
        Assert.Equal(default, negative);
        Assert.False(packet.TryRead(int.MaxValue, out EthHdr huge));
        Assert.Equal(default, huge);
    }

    [Fact]
    public void RefAt_reads_in_place_and_throws_out_of_range()
    {
        var frame = UdpFrame();
        var packet = new XdpContext(frame).Packet;

        Assert.Equal(IpProto.Udp, packet.RefAt<Ipv4Hdr>(EthHdr.Size).Protocol);
        Assert.Throws<ArgumentOutOfRangeException>(() => new XdpContext(frame).Packet.RefAt<UdpHdr>(frame.Length - 1));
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
