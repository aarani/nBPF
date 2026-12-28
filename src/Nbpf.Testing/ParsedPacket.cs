using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Testing;

/// <summary>The UDP destination ports <see cref="ParsedPacket"/> reads a tunnel header after.</summary>
public sealed record PacketReaderOptions
{
    /// <summary>4789 (RFC 7348). Linux's vxlan device uses 8472 unless told otherwise.</summary>
    public ushort VxlanPort { get; init; } = PacketBuilder.VxlanPort;

    public ushort GenevePort { get; init; } = PacketBuilder.GenevePort;
}

/// <summary>
/// A packet taken apart, header by header, for a test to assert on: the packet a program sent out, or one that <see cref="PacketBuilder"/> built. A header the
/// packet does not have is null. Reading never fails: at a header that is cut short or that the reader does not know, the rest is the <see cref="Payload"/>.
/// </summary>
public sealed class ParsedPacket
{
    private readonly List<ParsedVlanTag> _vlans = [];
    private readonly List<ParsedIpv6Extension> _extensions = [];

    private ParsedPacket()
    {
    }

    public ParsedEthernet? Ethernet { get; private set; }

    /// <summary>The VLAN tags, outermost first.</summary>
    public IReadOnlyList<ParsedVlanTag> Vlans => _vlans;

    public ParsedArp? Arp { get; private set; }

    public ParsedIpv4? IPv4 { get; private set; }

    public ParsedIpv6? IPv6 { get; private set; }

    /// <summary>The IPv6 extension headers, in order, and the authentication headers, which an IPv4 packet can have too.</summary>
    public IReadOnlyList<ParsedIpv6Extension> Extensions => _extensions;

    public ParsedIpv6Fragment? IPv6Fragment { get; private set; }

    public ParsedTcp? Tcp { get; private set; }

    public ParsedUdp? Udp { get; private set; }

    public ParsedIcmp? Icmp { get; private set; }

    public ParsedIcmp? Icmpv6 { get; private set; }

    public ParsedVxlan? Vxlan { get; private set; }

    public ParsedGeneve? Geneve { get; private set; }

    /// <summary>The packet inside this one: in a VXLAN or Geneve tunnel, or in IP (IPIP, IP in IPv6).</summary>
    public ParsedPacket? Inner { get; private set; }

    /// <summary>What follows the last header that was read; empty when there is an <see cref="Inner"/> packet.</summary>
    public ReadOnlyMemory<byte> Payload { get; private set; }

    /// <summary>What follows the IP packet in the frame: Ethernet padding, or what a program left after the total length.</summary>
    public ReadOnlyMemory<byte> Trailer { get; private set; }

    /// <summary>Whether a header, or a length in one, reaches past the end of the packet.</summary>
    public bool Truncated { get; private set; }

    /// <summary>Whether every checksum that can be checked is right, the ones of the <see cref="Inner"/> packet included.</summary>
    public bool ChecksumsValid =>
        IPv4?.ChecksumValid != false && Tcp?.ChecksumValid != false && Udp?.ChecksumValid != false && Icmp?.ChecksumValid != false && Icmpv6?.ChecksumValid != false
        && Inner?.ChecksumsValid != false;

    /// <summary>Reads a frame from its Ethernet header.</summary>
    public static ParsedPacket Parse(ReadOnlySpan<byte> frame, PacketReaderOptions? options = null)
    {
        var packet = new ParsedPacket();
        packet.ReadEthernet(frame.ToArray(), options ?? new PacketReaderOptions());
        return packet;
    }

    /// <summary>Reads a packet from its IPv4 or IPv6 header, as a layer 3 tunnel or program has it.</summary>
    public static ParsedPacket ParseIp(ReadOnlySpan<byte> ipPacket, PacketReaderOptions? options = null)
    {
        var packet = new ParsedPacket();
        ReadOnlyMemory<byte> bytes = ipPacket.ToArray();
        if (bytes.Length > 0 && bytes.Span[0] >> 4 == 4)
            packet.ReadIpv4(bytes, options ?? new PacketReaderOptions());
        else if (bytes.Length > 0 && bytes.Span[0] >> 4 == 6)
            packet.ReadIpv6(bytes, options ?? new PacketReaderOptions());
        else
            packet.Payload = bytes;
        return packet;
    }

    private static bool TryRead<T>(ReadOnlyMemory<byte> bytes, out T header)
        where T : unmanaged
    {
        if (bytes.Length < Unsafe.SizeOf<T>())
        {
            header = default;
            return false;
        }
        header = MemoryMarshal.Read<T>(bytes.Span);
        return true;
    }

    private void Cut(ReadOnlyMemory<byte> rest)
    {
        Payload = rest;
        Truncated = true;
    }

    private void ReadEthernet(ReadOnlyMemory<byte> bytes, PacketReaderOptions options)
    {
        if (!TryRead(bytes, out Ethhdr header))
        {
            Cut(bytes);
            return;
        }
        Ethernet = new ParsedEthernet(Mac(header.HSource), Mac(header.HDest), header.HProto);
        ReadByType(header.HProto, bytes[Unsafe.SizeOf<Ethhdr>()..], options);
    }

    private void ReadByType(ushort type, ReadOnlyMemory<byte> bytes, PacketReaderOptions options)
    {
        switch (type)
        {
            case EtherType.Vlan8021Q or EtherType.Vlan8021Ad:
                if (!TryRead(bytes, out VlanHdr tag))
                {
                    Cut(bytes);
                    return;
                }
                var control = tag.HVlanTCI;
                _vlans.Add(new ParsedVlanTag(control & 0xFFF, control >> 13, (control & 0x1000) != 0, type, tag.HVlanEncapsulatedProto));
                ReadByType(tag.HVlanEncapsulatedProto, bytes[Unsafe.SizeOf<VlanHdr>()..], options);
                break;
            case EtherType.Arp:
                ReadArp(bytes);
                break;
            case EtherType.Ip:
                ReadIpv4(bytes, options);
                break;
            case EtherType.Ipv6:
                ReadIpv6(bytes, options);
                break;
            default:
                Payload = bytes;
                break;
        }
    }

    private void ReadArp(ReadOnlyMemory<byte> bytes)
    {
        const int Addresses = 20;
        if (!TryRead(bytes, out Arphdr header) || bytes.Length < Unsafe.SizeOf<Arphdr>() + Addresses || header.ArHln != 6 || header.ArPln != 4)
        {
            Cut(bytes);
            return;
        }
        var rest = bytes.Span[Unsafe.SizeOf<Arphdr>()..];
        Arp = new ParsedArp(
            header.ArOp, new PhysicalAddress(rest[..6].ToArray()), new IPAddress(rest.Slice(6, 4)), new PhysicalAddress(rest.Slice(10, 6).ToArray()),
            new IPAddress(rest.Slice(16, 4)), header.ArHrd, header.ArPro);
        Payload = bytes[(Unsafe.SizeOf<Arphdr>() + Addresses)..];
    }

    private void ReadIpv4(ReadOnlyMemory<byte> bytes, PacketReaderOptions options)
    {
        if (!TryRead(bytes, out Iphdr header) || header.Version != 4 || header.Ihl * 4 < Unsafe.SizeOf<Iphdr>() || header.Ihl * 4 > bytes.Length)
        {
            Cut(bytes);
            return;
        }
        var length = header.Ihl * 4;
        var total = header.TotLen;
        var fragment = header.FragOff;
        var offset = (fragment & 0x1FFF) * 8;
        var more = (fragment & 0x2000) != 0;
        IPv4 = new ParsedIpv4(
            new IPAddress(bytes.Span.Slice(12, 4)), new IPAddress(bytes.Span.Slice(16, 4)), header.Tos, header.Id, (fragment & 0x4000) != 0, more, offset,
            header.Ttl, header.Protocol, length, total, NetworkOrder.ToHost(header.Check), InternetChecksum.Compute(bytes.Span[..length]) == 0,
            bytes[Unsafe.SizeOf<Iphdr>()..length]);

        var whole = total >= length && total <= bytes.Length;
        if (!whole)
            Truncated = true;
        var data = bytes[length..(whole ? total : bytes.Length)];
        Trailer = whole ? bytes[total..] : default;

        if (offset != 0) // the transport header is in the first fragment
        {
            Payload = data;
            return;
        }
        // An authentication header (RFC 4302) is between the IPv4 header and what it protects, as it is after an IPv6 header.
        var protocol = header.Protocol;
        while (protocol == (byte)IpProto.Ah)
        {
            var size = data.Length < 8 ? int.MaxValue : (data.Span[1] + 2) * 4;
            if (size > data.Length)
            {
                Cut(data);
                return;
            }
            _extensions.Add(new ParsedIpv6Extension(protocol, data.Span[0], data[2..size]));
            protocol = data.Span[0];
            data = data[size..];
        }
        // The addresses the transport checksum covers: the destination of a source route is its last address.
        var destination = new Ipv4Header { Destination = IPv4.Destination, Options = IPv4.Options.ToArray() }.FinalDestination();
        ReadTransport(protocol, data, IPv4.Source, destination, whole && !more, options);
    }

    private void ReadIpv6(ReadOnlyMemory<byte> bytes, PacketReaderOptions options)
    {
        if (!TryRead(bytes, out Ipv6hdr header) || header.Version != 6)
        {
            Cut(bytes);
            return;
        }
        var length = Unsafe.SizeOf<Ipv6hdr>();
        var payloadLength = header.PayloadLen;
        var source = new IPAddress(bytes.Span.Slice(8, 16));
        var destination = new IPAddress(bytes.Span.Slice(24, 16));
        IPv6 = new ParsedIpv6(
            source, destination, (byte)(header.Priority << 4 | header.FlowLbl[0] >> 4),
            (uint)((header.FlowLbl[0] & 0xF) << 16 | header.FlowLbl[1] << 8 | header.FlowLbl[2]), payloadLength, header.Nexthdr, header.HopLimit);

        var whole = length + payloadLength <= bytes.Length;
        if (!whole)
            Truncated = true;
        var data = bytes[length..(whole ? length + payloadLength : bytes.Length)];
        Trailer = whole ? bytes[(length + payloadLength)..] : default;

        var next = header.Nexthdr;
        var final = destination;
        while (next is (byte)IpProto.Hopopts or (byte)IpProto.Routing or (byte)IpProto.Dstopts or (byte)IpProto.Fragment or (byte)IpProto.Ah)
        {
            if (data.Length < 8)
            {
                Cut(data);
                return;
            }
            var span = data.Span;
            var size = next switch
            {
                (byte)IpProto.Fragment => Unsafe.SizeOf<FragHdr>(),
                (byte)IpProto.Ah => (span[1] + 2) * 4,
                _ => (span[1] + 1) * 8,
            };
            if (size > data.Length)
            {
                Cut(data);
                return;
            }
            _extensions.Add(new ParsedIpv6Extension(next, span[0], data[2..size]));
            if (next == (byte)IpProto.Fragment)
            {
                var fragment = MemoryMarshal.Read<FragHdr>(span);
                IPv6Fragment = new ParsedIpv6Fragment(fragment.FragOff & ~7, (fragment.FragOff & 1) != 0, fragment.Identification);
                if (IPv6Fragment.MoreFragments)
                    whole = false;
                if (IPv6Fragment.Offset != 0)
                {
                    Payload = data[size..];
                    return;
                }
            }
            else if (next == (byte)IpProto.Routing)
            {
                var routing = MemoryMarshal.Read<Ipv6RtHdr>(span);
                final = Ipv6RoutingHeader.FinalDestination(routing.Type, routing.SegmentsLeft, span[4..size]) ?? final;
            }
            next = span[0];
            data = data[size..];
        }
        ReadTransport(next, data, source, final, whole, options);
    }

    /// <summary>The header after an IP header. <paramref name="whole"/> says all the bytes the checksum covers are in <paramref name="data"/>.</summary>
    private void ReadTransport(byte protocol, ReadOnlyMemory<byte> data, IPAddress source, IPAddress destination, bool whole, PacketReaderOptions options)
    {
        switch (protocol)
        {
            case (byte)IpProto.Tcp:
                ReadTcp(data, source, destination, whole);
                break;
            case (byte)IpProto.Udp:
                ReadUdp(data, source, destination, whole, options);
                break;
            case (byte)IpProto.Icmp:
                if (!TryRead(data, out Icmphdr icmp))
                {
                    Cut(data);
                    return;
                }
                Icmp = new ParsedIcmp(
                    icmp.Type, icmp.Code, icmp.Un.Gateway, NetworkOrder.ToHost(icmp.Checksum), whole ? InternetChecksum.Compute(data.Span) == 0 : null);
                Payload = data[Unsafe.SizeOf<Icmphdr>()..];
                break;
            case (byte)IpProto.Icmpv6:
                if (!TryRead(data, out Icmp6hdr icmp6))
                {
                    Cut(data);
                    return;
                }
                Icmpv6 = new ParsedIcmp(
                    icmp6.Icmp6Type, icmp6.Icmp6Code, icmp6.Icmp6Dataun.UnData32[0].Value, NetworkOrder.ToHost(icmp6.Icmp6Cksum),
                    whole ? Sum(source, destination, protocol, data.Span) == 0 : null);
                Payload = data[Unsafe.SizeOf<Icmp6hdr>()..];
                break;
            case (byte)IpProto.Ipip or (byte)IpProto.Ipv6:
                Inner = ParseIp(data.Span, options);
                break;
            case (byte)IpProto.Ethernet:
                Inner = Parse(data.Span, options);
                break;
            default:
                Payload = data;
                break;
        }
    }

    /// <summary>What the checksum of <paramref name="segment"/>, its field included, comes to with the pseudo-header: zero when the field is right.</summary>
    private static ushort Sum(IPAddress source, IPAddress destination, byte protocol, ReadOnlySpan<byte> segment) =>
        InternetChecksum.Finish(InternetChecksum.Add(InternetChecksum.PseudoHeader(source, destination, protocol, segment.Length), segment));

    private void ReadTcp(ReadOnlyMemory<byte> data, IPAddress source, IPAddress destination, bool whole)
    {
        if (!TryRead(data, out Tcphdr header) || header.Doff * 4 < Unsafe.SizeOf<Tcphdr>() || header.Doff * 4 > data.Length)
        {
            Cut(data);
            return;
        }
        var length = header.Doff * 4;
        var flags = (header.Fin != 0 ? TcpFlags.Fin : 0) | (header.Syn != 0 ? TcpFlags.Syn : 0) | (header.Rst != 0 ? TcpFlags.Rst : 0)
            | (header.Psh != 0 ? TcpFlags.Psh : 0) | (header.Ack != 0 ? TcpFlags.Ack : 0) | (header.Urg != 0 ? TcpFlags.Urg : 0)
            | (header.Ece != 0 ? TcpFlags.Ece : 0) | (header.Cwr != 0 ? TcpFlags.Cwr : 0);
        Tcp = new ParsedTcp(
            header.Source, header.Dest, header.Seq, header.AckSeq, flags, header.Window, header.UrgPtr, NetworkOrder.ToHost(header.Check),
            whole ? Sum(source, destination, (byte)IpProto.Tcp, data.Span) == 0 : null, length, TcpOption.Decode(data.Span[Unsafe.SizeOf<Tcphdr>()..length]));
        Payload = data[length..];
    }

    private void ReadUdp(ReadOnlyMemory<byte> data, IPAddress source, IPAddress destination, bool whole, PacketReaderOptions options)
    {
        if (!TryRead(data, out Udphdr header))
        {
            Cut(data);
            return;
        }
        var size = Unsafe.SizeOf<Udphdr>();
        var length = header.Len;
        var check = NetworkOrder.ToHost(header.Check);
        var fits = length >= size && length <= data.Length;
        // The length says how much the checksum covers: a length that is wrong makes it wrong. In a first fragment the rest is in the others.
        bool? valid = !whole ? null
            : !fits ? false
            : check == 0 ? source.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            : Sum(source, destination, (byte)IpProto.Udp, data.Span[..length]) == 0;
        Udp = new ParsedUdp(header.Source, header.Dest, length, check, valid);
        if (!fits && whole)
            Truncated = true;
        var payload = fits ? data[size..length] : data[size..];

        if (header.Dest == options.VxlanPort && payload.Length >= 8)
        {
            var span = payload.Span;
            Vxlan = new ParsedVxlan((int)(BinaryPrimitives.ReadUInt32BigEndian(span[4..]) >> 8), span[0]);
            Inner = Parse(payload.Span[8..], options);
        }
        else if (header.Dest == options.GenevePort && payload.Length >= 8 && 8 + (payload.Span[0] & 0x3F) * 4 <= payload.Length)
        {
            ReadGeneve(payload, options);
        }
        else
        {
            Payload = payload;
        }
    }

    private void ReadGeneve(ReadOnlyMemory<byte> bytes, PacketReaderOptions options)
    {
        var span = bytes.Span;
        var end = 8 + (span[0] & 0x3F) * 4;
        var list = new List<GeneveOption>();
        for (var at = 8; at + Unsafe.SizeOf<GeneveOpt>() <= end;)
        {
            var option = MemoryMarshal.Read<GeneveOpt>(span[at..]);
            var data = at + Unsafe.SizeOf<GeneveOpt>();
            if (data + option.Length * 4 > end)
                break;
            list.Add(new GeneveOption(option.OptClass, option.Type, span.Slice(data, option.Length * 4)));
            at = data + option.Length * 4;
        }
        var type = BinaryPrimitives.ReadUInt16BigEndian(span[2..]);
        Geneve = new ParsedGeneve(
            (int)(BinaryPrimitives.ReadUInt32BigEndian(span[4..]) >> 8), (span[1] & 0x80) != 0, (span[1] & 0x40) != 0, type, (byte)(span[0] >> 6), list);
        if (type == EtherType.Teb)
        {
            Inner = Parse(span[end..], options);
        }
        else
        {
            Inner = new ParsedPacket();
            Inner.ReadByType(type, bytes[end..], options);
        }
    }

    private static PhysicalAddress Mac(Array6<byte> address)
    {
        ReadOnlySpan<byte> bytes = address;
        return new PhysicalAddress(bytes.ToArray());
    }
}
