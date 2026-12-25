using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Testing;

// The headers a PacketBuilder stacks. Every length, type and checksum that can be worked out from the rest of the packet is nullable: null (the default) is
// worked out when the packet is built, and a value is written as it is, which is how a test makes a bad packet.

/// <summary>One header (or the payload) of a packet being built.</summary>
public abstract class PacketLayer
{
    private protected PacketLayer()
    {
    }

    /// <summary>This layer's bytes around <paramref name="payload"/>, the bytes of the layers after it, where this layer is <paramref name="layers"/>[<paramref name="index"/>].</summary>
    internal abstract byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index);

    internal PacketLayer Copy() => (PacketLayer)MemberwiseClone();

    private protected static byte[] Join<T>(in T header, ReadOnlySpan<byte> options, ReadOnlySpan<byte> payload)
        where T : unmanaged
    {
        var size = Unsafe.SizeOf<T>();
        var bytes = new byte[size + options.Length + payload.Length];
        MemoryMarshal.Write(bytes, in header);
        options.CopyTo(bytes.AsSpan(size));
        payload.CopyTo(bytes.AsSpan(size + options.Length));
        return bytes;
    }

    private protected static PacketLayer? Next(IReadOnlyList<PacketLayer> layers, int index) => index + 1 < layers.Count ? layers[index + 1] : null;

    /// <summary>The EtherType that says the layer after this one.</summary>
    private protected static ushort EtherTypeOf(PacketLayer? next) => next switch
    {
        VlanTag tag => tag.Tpid,
        ArpPacket => EtherType.Arp,
        Ipv4Header => EtherType.Ip,
        Ipv6Header => EtherType.Ipv6,
        EthernetHeader => EtherType.Teb,
        _ => EtherType.P802Ex1, // nothing that has a type of its own: the one kept for experiments (IEEE 802 local experimental)
    };

    /// <summary>The IP protocol number of the layer after this one, or <paramref name="other"/> when it has none.</summary>
    internal static byte ProtocolOf(PacketLayer? next, byte other) => next switch
    {
        TcpHeader => (byte)IpProto.Tcp,
        UdpHeader => (byte)IpProto.Udp,
        IcmpHeader => (byte)IpProto.Icmp,
        Icmpv6Header => (byte)IpProto.Icmpv6,
        Ipv4Header => (byte)IpProto.Ipip,
        Ipv6Header => (byte)IpProto.Ipv6,
        EthernetHeader => (byte)IpProto.Ethernet,
        Ipv6ExtensionHeader extension => extension.Protocol,
        _ => other,
    };

    /// <summary>
    /// The sum of the pseudo-header of the IP header this transport header is in: the nearest one before it, with the destination a routing header or a source route
    /// will have at the end.
    /// </summary>
    private protected static uint PseudoHeader(IReadOnlyList<PacketLayer> layers, int index, byte protocol, int length, string what)
    {
        IPAddress? final = null;
        for (var i = index - 1; i >= 0; i--)
        {
            if (layers[i] is Ipv6RoutingHeader routing)
                final ??= routing.FinalDestination();
            else if (layers[i] is Ipv4Header ip)
                return InternetChecksum.PseudoHeader(ip.Source, ip.FinalDestination(), protocol, length);
            else if (layers[i] is Ipv6Header ip6)
                return InternetChecksum.PseudoHeader(ip6.Source, final ?? ip6.Destination, protocol, length);
            else if (layers[i] is not Ipv6ExtensionHeader)
                break;
        }
        throw new InvalidOperationException($"The {what} checksum covers the addresses of an IP header, and there is none before it; give the checksum a value to build the packet without one.");
    }
}

/// <summary>An Ethernet header.</summary>
public sealed class EthernetHeader : PacketLayer
{
    public PhysicalAddress Source { get; set; } = PhysicalAddress.Parse(PacketBuilder.DefaultSourceMac);

    public PhysicalAddress Destination { get; set; } = PhysicalAddress.Parse(PacketBuilder.DefaultDestinationMac);

    /// <summary>The type field; by default what follows.</summary>
    public ushort? EtherType { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new Ethhdr { HProto = EtherType ?? EtherTypeOf(Next(layers, index)) };
        Mac.Write(Destination, header.HDest);
        Mac.Write(Source, header.HSource);
        return Join(header, default, payload);
    }
}

/// <summary>An 802.1Q or 802.1ad tag, after the Ethernet header or another tag.</summary>
public sealed class VlanTag : PacketLayer
{
    private int _id;
    private int _priority;

    /// <summary>The VLAN id, 0 to 4095.</summary>
    public int Id
    {
        get => _id;
        set => _id = value is >= 0 and <= 0xFFF ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A VLAN id is 0 to 4095.");
    }

    /// <summary>The priority code point, 0 to 7.</summary>
    public int Priority
    {
        get => _priority;
        set => _priority = value is >= 0 and <= 7 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A VLAN priority is 0 to 7.");
    }

    public bool DropEligible { get; set; }

    /// <summary>The type that introduces this tag, in the header before it: 802.1Q by default, 802.1ad (<c>EtherType.Vlan8021Ad</c>) for an outer tag.</summary>
    public ushort Tpid { get; set; } = Nbpf.Kernel.EtherType.Vlan8021Q;

    /// <summary>The type of what follows the tag; by default what does.</summary>
    public ushort? EtherType { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new VlanHdr
        {
            HVlanTCI = (ushort)(Priority << 13 | (DropEligible ? 0x1000 : 0) | Id),
            HVlanEncapsulatedProto = EtherType ?? EtherTypeOf(Next(layers, index)),
        };
        return Join(header, default, payload);
    }
}

/// <summary>An ARP message for IPv4 over Ethernet (RFC 826).</summary>
public sealed class ArpPacket : PacketLayer
{
    /// <summary>The operation code of a request.</summary>
    public const ushort Request = 1;

    /// <summary>The operation code of a reply.</summary>
    public const ushort Reply = 2;

    public ushort Operation { get; set; } = Request;

    /// <summary>ARP's hardware type; 1 is Ethernet.</summary>
    public ushort HardwareType { get; set; } = 1;

    public ushort ProtocolType { get; set; } = EtherType.Ip;

    public byte HardwareAddressLength { get; set; } = 6;

    public byte ProtocolAddressLength { get; set; } = 4;

    public PhysicalAddress SenderHardwareAddress { get; set; } = PhysicalAddress.Parse(PacketBuilder.DefaultSourceMac);

    public IPAddress SenderAddress { get; set; } = IPAddress.Any;

    public PhysicalAddress TargetHardwareAddress { get; set; } = new(new byte[6]);

    public IPAddress TargetAddress { get; set; } = IPAddress.Any;

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new Arphdr
        {
            ArHrd = HardwareType,
            ArPro = ProtocolType,
            ArHln = HardwareAddressLength,
            ArPln = ProtocolAddressLength,
            ArOp = Operation,
        };
        var addresses = new byte[20];
        Mac.Write(SenderHardwareAddress, addresses);
        Ip.WriteV4(SenderAddress, addresses.AsSpan(6));
        Mac.Write(TargetHardwareAddress, addresses.AsSpan(10));
        Ip.WriteV4(TargetAddress, addresses.AsSpan(16));
        return Join(header, addresses, payload);
    }
}

/// <summary>An IPv4 header.</summary>
public sealed class Ipv4Header : PacketLayer
{
    private int _fragmentOffset;

    public IPAddress Source { get; set; } = IPAddress.Any;

    public IPAddress Destination { get; set; } = IPAddress.Any;

    public byte Tos { get; set; }

    public ushort Id { get; set; }

    public bool DontFragment { get; set; }

    public bool MoreFragments { get; set; }

    /// <summary>Where this fragment's data starts in the datagram, in bytes: a multiple of 8. <see cref="PacketBuilder.BuildFragments"/> sets it for a whole datagram.</summary>
    public int FragmentOffset
    {
        get => _fragmentOffset;
        set => _fragmentOffset = value % 8 == 0 && value is >= 0 and <= 0xFFF8
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A fragment offset is a multiple of 8 bytes, at most 65528.");
    }

    public byte Ttl { get; set; } = 64;

    /// <summary>The protocol field; by default that of what follows, and 253 (for experiments, RFC 3692) for a payload alone.</summary>
    public byte? Protocol { get; set; }

    /// <summary>The options, at most 40 bytes; padded with zeros to a multiple of four.</summary>
    public byte[] Options { get; set; } = [];

    /// <summary>The version field; 4 by default.</summary>
    public byte Version { get; set; } = 4;

    /// <summary>The header length field, in 32-bit words; by default that of the header with its options.</summary>
    public byte? HeaderLength { get; set; }

    /// <summary>The total length field; by default that of the header and everything after it.</summary>
    public ushort? TotalLength { get; set; }

    /// <summary>The header checksum; by default the correct one.</summary>
    public ushort? Checksum { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var options = Pad(Options);
        var header = new Iphdr
        {
            Version = Version,
            Ihl = HeaderLength ?? (byte)((Unsafe.SizeOf<Iphdr>() + options.Length) / 4),
            Tos = Tos,
            TotLen = TotalLength ?? Length16(Unsafe.SizeOf<Iphdr>() + options.Length + payload.Length, "IPv4 packet"),
            Id = Id,
            FragOff = (ushort)((DontFragment ? 0x4000 : 0) | (MoreFragments ? 0x2000 : 0) | (FragmentOffset / 8)),
            Ttl = Ttl,
            Protocol = Protocol ?? ProtocolOf(Next(layers, index), 253),
            Saddr = Ip.V4(Source),
            Daddr = Ip.V4(Destination),
        };
        var bytes = Join(header, options, payload);
        header.Check = NetworkOrder.ToNetwork(Checksum ?? InternetChecksum.Compute(bytes.AsSpan(0, Unsafe.SizeOf<Iphdr>() + options.Length)));
        MemoryMarshal.Write(bytes, in header);
        return bytes;
    }

    /// <summary>The destination the transport checksum covers: the last address of a source route that is not yet used up (RFC 1122 section 4.1.3.3), else the destination.</summary>
    internal IPAddress FinalDestination()
    {
        const byte End = 0, NoOperation = 1, LooseSourceRoute = 131, StrictSourceRoute = 137;
        for (var at = 0; at < Options.Length && Options[at] != End;)
        {
            if (Options[at] == NoOperation)
            {
                at++;
                continue;
            }
            if (at + 1 >= Options.Length || Options[at + 1] < 2 || at + Options[at + 1] > Options.Length)
                break;
            var length = Options[at + 1];
            if (Options[at] is LooseSourceRoute or StrictSourceRoute && length >= 7 && Options[at + 2] <= length)
                return new IPAddress(Options.AsSpan(at + length - 4, 4));
            at += length;
        }
        return Destination;
    }

    internal static byte[] Pad(byte[] options)
    {
        if (options.Length > 40)
            throw new InvalidOperationException($"IPv4 options are at most 40 bytes, not {options.Length}.");
        var padded = new byte[(options.Length + 3) & ~3];
        options.CopyTo(padded, 0);
        return padded;
    }

    internal static ushort Length16(int length, string what) =>
        length <= ushort.MaxValue ? (ushort)length : throw new InvalidOperationException($"The {what} is {length} bytes, more than its length field holds.");
}

/// <summary>An IPv6 header. Extension headers are layers of their own after it.</summary>
public sealed class Ipv6Header : PacketLayer
{
    private uint _flowLabel;

    public IPAddress Source { get; set; } = IPAddress.IPv6Any;

    public IPAddress Destination { get; set; } = IPAddress.IPv6Any;

    public byte TrafficClass { get; set; }

    /// <summary>The flow label, 20 bits.</summary>
    public uint FlowLabel
    {
        get => _flowLabel;
        set => _flowLabel = value <= 0xFFFFF ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A flow label is 20 bits.");
    }

    public byte HopLimit { get; set; } = 64;

    /// <summary>The next header field; by default that of what follows, and 59 (no next header) for a payload alone.</summary>
    public byte? NextHeader { get; set; }

    /// <summary>The version field; 6 by default.</summary>
    public byte Version { get; set; } = 6;

    /// <summary>The payload length field; by default the length of everything after the header.</summary>
    public ushort? PayloadLength { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new Ipv6hdr
        {
            Version = Version,
            Priority = (byte)(TrafficClass >> 4),
            PayloadLen = PayloadLength ?? Ipv4Header.Length16(payload.Length, "IPv6 payload"),
            Nexthdr = NextHeader ?? ProtocolOf(Next(layers, index), (byte)IpProto.None),
            HopLimit = HopLimit,
        };
        header.FlowLbl[0] = (byte)((TrafficClass & 0xF) << 4 | (int)(FlowLabel >> 16));
        header.FlowLbl[1] = (byte)(FlowLabel >> 8);
        header.FlowLbl[2] = (byte)FlowLabel;
        Ip.WriteV6(Source, MemoryMarshal.AsBytes(new Span<In6Addr>(ref header.Addrs.Saddr)));
        Ip.WriteV6(Destination, MemoryMarshal.AsBytes(new Span<In6Addr>(ref header.Addrs.Daddr)));
        return Join(header, default, payload);
    }
}

/// <summary>An IPv6 extension header: after the IPv6 header or another extension header.</summary>
public abstract class Ipv6ExtensionHeader : PacketLayer
{
    private protected Ipv6ExtensionHeader()
    {
    }

    /// <summary>The number that names this kind of header in the next header field before it.</summary>
    public abstract byte Protocol { get; }

    /// <summary>This header's next header field; by default that of what follows, and 59 (no next header) for a payload alone.</summary>
    public byte? NextHeader { get; set; }

    private protected byte NextOf(IReadOnlyList<PacketLayer> layers, int index) => NextHeader ?? ProtocolOf(Next(layers, index), (byte)IpProto.None);
}

/// <summary>A hop-by-hop or destination options header, or any other that has the same shape: next header, length in units of 8 bytes, then data.</summary>
public class Ipv6OptionsHeader : Ipv6ExtensionHeader
{
    internal Ipv6OptionsHeader(byte protocol) => Protocol = protocol;

    public override byte Protocol { get; }

    /// <summary>What follows the two first bytes. An options header is padded to a multiple of 8 bytes with PadN options, another with zeros.</summary>
    public byte[] Data { get; set; } = [];

    /// <summary>The header length field, in units of 8 bytes not counting the first; by default that of the header.</summary>
    public byte? HeaderLength { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var data = Pad(Data, Protocol is IpProto.Hopopts or IpProto.Dstopts);
        var header = new Ipv6OptHdr { Nexthdr = NextOf(layers, index), Hdrlen = HeaderLength ?? (byte)((2 + data.Length) / 8 - 1) };
        return Join(header, data, payload);
    }

    /// <summary>The data padded so that the header, with its two first bytes, is a multiple of 8 bytes: with a Pad1 or PadN option in an options header (RFC 8200 section 4.2).</summary>
    private static byte[] Pad(byte[] data, bool options)
    {
        var missing = (8 - (data.Length + 2) % 8) % 8;
        var padded = new byte[data.Length + missing];
        if (padded.Length > 255 * 8 + 6)
            throw new InvalidOperationException($"An IPv6 extension header holds at most {255 * 8 + 6} bytes of data.");
        data.CopyTo(padded, 0);
        if (options && missing >= 2) // PadN: type 1, the number of zeros after the two bytes. One byte missing is a Pad1, which is a zero.
        {
            padded[data.Length] = 1;
            padded[data.Length + 1] = (byte)(missing - 2);
        }
        return padded;
    }
}

/// <summary>An IPv6 routing header. Its final destination, not the address in the IPv6 header, is what the transport checksum covers.</summary>
public sealed class Ipv6RoutingHeader : Ipv6ExtensionHeader
{
    /// <summary>The routing type of the segment routing header (RFC 8754).</summary>
    public const byte SegmentRouting = 4;

    public override byte Protocol => (byte)IpProto.Routing;

    public byte RoutingType { get; set; }

    public byte SegmentsLeft { get; set; }

    /// <summary>What follows the four first bytes; padded with zeros to a multiple of 8 bytes of header.</summary>
    public byte[] Data { get; set; } = [];

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var data = new byte[((Data.Length + 4 + 7) & ~7) - 4];
        Data.CopyTo(data, 0);
        var header = new Ipv6RtHdr { Nexthdr = NextOf(layers, index), Hdrlen = (byte)((4 + data.Length) / 8 - 1), Type = RoutingType, SegmentsLeft = SegmentsLeft };
        return Join(header, data, payload);
    }

    internal IPAddress? FinalDestination() => FinalDestination(RoutingType, SegmentsLeft, Data);

    /// <summary>
    /// The final destination of a routing header that has segments left: the last address of a type 0, the home address of a type 2 (RFC 6275), the first of a segment
    /// list (RFC 8754, which lists the path backwards). Null for another type, or when it is at the destination.
    /// </summary>
    internal static IPAddress? FinalDestination(byte routingType, byte segmentsLeft, ReadOnlySpan<byte> data)
    {
        if (segmentsLeft == 0)
            return null;
        // Each form starts with four bytes (reserved, or last entry, flags and tag), then 16-byte addresses.
        var addresses = data.Length < 4 ? 0 : (data.Length - 4) / 16;
        return routingType switch
        {
            0 when addresses > 0 => new IPAddress(data.Slice(4 + (addresses - 1) * 16, 16)),
            2 or SegmentRouting when addresses > 0 => new IPAddress(data.Slice(4, 16)),
            _ => null,
        };
    }
}

/// <summary>An IPv6 fragment header.</summary>
public sealed class Ipv6FragmentHeader : Ipv6ExtensionHeader
{
    private int _offset;

    public override byte Protocol => (byte)IpProto.Fragment;

    /// <summary>Where this fragment's data starts in the fragmentable part, in bytes: a multiple of 8.</summary>
    public int Offset
    {
        get => _offset;
        set => _offset = value % 8 == 0 && value is >= 0 and <= 0xFFF8
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A fragment offset is a multiple of 8 bytes, at most 65528.");
    }

    public bool MoreFragments { get; set; }

    public uint Identification { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new FragHdr { Nexthdr = NextOf(layers, index), FragOff = (ushort)(Offset | (MoreFragments ? 1 : 0)), Identification = Identification };
        return Join(header, default, payload);
    }
}

/// <summary>An IP authentication header (RFC 4302), after an IPv6 or IPv4 header. Its integrity check value is written as given.</summary>
public sealed class AuthenticationHeader : Ipv6ExtensionHeader
{
    public override byte Protocol => (byte)IpProto.Ah;

    public uint SecurityParametersIndex { get; set; }

    public uint SequenceNumber { get; set; }

    /// <summary>The integrity check value: a multiple of four bytes.</summary>
    public byte[] IntegrityCheckValue { get; set; } = new byte[12];

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        if (IntegrityCheckValue.Length % 4 != 0)
            throw new InvalidOperationException("The integrity check value of an authentication header is a multiple of four bytes.");
        var bytes = new byte[12 + IntegrityCheckValue.Length + payload.Length];
        bytes[0] = NextOf(layers, index);
        bytes[1] = (byte)((12 + IntegrityCheckValue.Length) / 4 - 2);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), SecurityParametersIndex);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), SequenceNumber);
        IntegrityCheckValue.CopyTo(bytes, 12);
        payload.CopyTo(bytes, 12 + IntegrityCheckValue.Length);
        return bytes;
    }
}

/// <summary>A TCP header.</summary>
public sealed class TcpHeader : PacketLayer
{
    public ushort SourcePort { get; set; }

    public ushort DestinationPort { get; set; }

    public uint SequenceNumber { get; set; }

    public uint AcknowledgmentNumber { get; set; }

    public TcpFlags Flags { get; set; }

    public ushort Window { get; set; } = ushort.MaxValue;

    public ushort UrgentPointer { get; set; }

    /// <summary>The options, padded together to a multiple of four bytes; at most 40.</summary>
    public IList<TcpOption> Options { get; set; } = [];

    /// <summary>The data offset field, in 32-bit words; by default that of the header with its options.</summary>
    public byte? DataOffset { get; set; }

    /// <summary>The checksum; by default the correct one.</summary>
    public ushort? Checksum { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var options = TcpOption.Encode([.. Options]);
        if (options.Length > 40)
            throw new InvalidOperationException($"TCP options are at most 40 bytes, not {options.Length}.");
        var header = new Tcphdr
        {
            Source = SourcePort,
            Dest = DestinationPort,
            Seq = SequenceNumber,
            AckSeq = AcknowledgmentNumber,
            Doff = DataOffset ?? (ushort)((Unsafe.SizeOf<Tcphdr>() + options.Length) / 4),
            Fin = Bit(TcpFlags.Fin),
            Syn = Bit(TcpFlags.Syn),
            Rst = Bit(TcpFlags.Rst),
            Psh = Bit(TcpFlags.Psh),
            Ack = Bit(TcpFlags.Ack),
            Urg = Bit(TcpFlags.Urg),
            Ece = Bit(TcpFlags.Ece),
            Cwr = Bit(TcpFlags.Cwr),
            Window = Window,
            UrgPtr = UrgentPointer,
        };
        var bytes = Join(header, options, payload);
        var checksum = Checksum ?? InternetChecksum.Finish(InternetChecksum.Add(PseudoHeader(layers, index, (byte)IpProto.Tcp, bytes.Length, "TCP"), bytes));
        header.Check = NetworkOrder.ToNetwork(checksum);
        MemoryMarshal.Write(bytes, in header);
        return bytes;
    }

    private ushort Bit(TcpFlags flag) => (ushort)((Flags & flag) != 0 ? 1 : 0);
}

/// <summary>A UDP header.</summary>
public sealed class UdpHeader : PacketLayer
{
    public ushort SourcePort { get; set; }

    public ushort DestinationPort { get; set; }

    /// <summary>The length field; by default that of the header and everything after it.</summary>
    public ushort? Length { get; set; }

    /// <summary>The checksum; by default the correct one. 0 is a datagram without one, which IPv4 allows.</summary>
    public ushort? Checksum { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new Udphdr
        {
            Source = SourcePort,
            Dest = DestinationPort,
            Len = Length ?? Ipv4Header.Length16(Unsafe.SizeOf<Udphdr>() + payload.Length, "UDP datagram"),
        };
        var bytes = Join(header, default, payload);
        var checksum = Checksum;
        if (checksum is null)
        {
            checksum = InternetChecksum.Finish(InternetChecksum.Add(PseudoHeader(layers, index, (byte)IpProto.Udp, bytes.Length, "UDP"), bytes));
            // A computed checksum of zero is sent as all ones: zero in the field says there is none (RFC 768).
            if (checksum == 0)
                checksum = 0xFFFF;
        }
        header.Check = NetworkOrder.ToNetwork(checksum.Value);
        MemoryMarshal.Write(bytes, in header);
        return bytes;
    }
}

/// <summary>An ICMP header (RFC 792): type, code, checksum and four more bytes whose meaning the type gives.</summary>
public sealed class IcmpHeader : PacketLayer
{
    public byte Type { get; set; }

    public byte Code { get; set; }

    /// <summary>The bytes after the checksum, as a big-endian number: an echo's identifier and sequence number, a redirect's gateway, and so on.</summary>
    public uint RestOfHeader { get; set; }

    /// <summary>The identifier of an echo request or reply: the high half of <see cref="RestOfHeader"/>.</summary>
    public ushort Identifier { get => (ushort)(RestOfHeader >> 16); set => RestOfHeader = (uint)value << 16 | (RestOfHeader & 0xFFFF); }

    /// <summary>The sequence number of an echo request or reply: the low half of <see cref="RestOfHeader"/>.</summary>
    public ushort Sequence { get => (ushort)RestOfHeader; set => RestOfHeader = (RestOfHeader & 0xFFFF0000) | value; }

    /// <summary>The checksum; by default the correct one.</summary>
    public ushort? Checksum { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new Icmphdr { Type = Type, Code = Code };
        header.Un.Gateway = RestOfHeader;
        var bytes = Join(header, default, payload);
        header.Checksum = NetworkOrder.ToNetwork(Checksum ?? InternetChecksum.Compute(bytes));
        MemoryMarshal.Write(bytes, in header);
        return bytes;
    }
}

/// <summary>An ICMPv6 header (RFC 4443). Unlike ICMP's, its checksum covers the IPv6 addresses.</summary>
public sealed class Icmpv6Header : PacketLayer
{
    public byte Type { get; set; }

    public byte Code { get; set; }

    /// <summary>The bytes after the checksum, as a big-endian number: an echo's identifier and sequence number, a packet-too-big's MTU, and so on.</summary>
    public uint RestOfHeader { get; set; }

    /// <summary>The identifier of an echo request or reply: the high half of <see cref="RestOfHeader"/>.</summary>
    public ushort Identifier { get => (ushort)(RestOfHeader >> 16); set => RestOfHeader = (uint)value << 16 | (RestOfHeader & 0xFFFF); }

    /// <summary>The sequence number of an echo request or reply: the low half of <see cref="RestOfHeader"/>.</summary>
    public ushort Sequence { get => (ushort)RestOfHeader; set => RestOfHeader = (RestOfHeader & 0xFFFF0000) | value; }

    /// <summary>The checksum; by default the correct one.</summary>
    public ushort? Checksum { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var header = new Icmp6hdr { Icmp6Type = Type, Icmp6Code = Code };
        header.Icmp6Dataun.UnData32[0] = new Be32 { Value = RestOfHeader };
        var bytes = Join(header, default, payload);
        var checksum = Checksum ?? InternetChecksum.Finish(InternetChecksum.Add(PseudoHeader(layers, index, (byte)IpProto.Icmpv6, bytes.Length, "ICMPv6"), bytes));
        header.Icmp6Cksum = NetworkOrder.ToNetwork(checksum);
        MemoryMarshal.Write(bytes, in header);
        return bytes;
    }
}

/// <summary>A VXLAN header (RFC 7348), after a UDP header; the frame inside it follows, starting with its Ethernet header.</summary>
public sealed class VxlanHeader : PacketLayer
{
    private int _vni;

    /// <summary>The network identifier, 24 bits.</summary>
    public int Vni
    {
        get => _vni;
        set => _vni = value is >= 0 and <= 0xFFFFFF ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A VNI is 24 bits.");
    }

    /// <summary>The flags byte; by default the one bit that says the VNI is valid.</summary>
    public byte Flags { get; set; } = 0x08;

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        // The kernel's BTF has no VXLAN header (the driver is a module), so the layout is RFC 7348's: flags, three reserved bytes, the VNI, a reserved byte.
        var bytes = new byte[8 + payload.Length];
        bytes[0] = Flags;
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), (uint)Vni << 8);
        payload.CopyTo(bytes, 8);
        return bytes;
    }
}

/// <summary>A Geneve header (RFC 8926), after a UDP header; the frame or IP packet inside it follows.</summary>
public sealed class GeneveHeader : PacketLayer
{
    private int _vni;

    /// <summary>The virtual network identifier, 24 bits.</summary>
    public int Vni
    {
        get => _vni;
        set => _vni = value is >= 0 and <= 0xFFFFFF ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A VNI is 24 bits.");
    }

    /// <summary>The control (OAM) bit.</summary>
    public bool Oam { get; set; }

    /// <summary>The bit that says there are critical options.</summary>
    public bool Critical { get; set; }

    public IList<GeneveOption> Options { get; set; } = [];

    /// <summary>The protocol of what is inside; by default that of what follows (an Ethernet frame is <c>EtherType.Teb</c>).</summary>
    public ushort? ProtocolType { get; set; }

    public byte Version { get; set; }

    /// <summary>The options length field, in 32-bit words; by default that of the options.</summary>
    public byte? OptionsLength { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index)
    {
        var options = new List<byte>();
        foreach (var option in Options)
        {
            var header = new GeneveOpt { OptClass = option.Class, Type = option.Type, Length = (byte)(option.Data.Length / 4) };
            options.AddRange(MemoryMarshal.AsBytes(new ReadOnlySpan<GeneveOpt>(in header)));
            options.AddRange(option.Data);
        }
        if (options.Count > 63 * 4)
            throw new InvalidOperationException($"Geneve options are at most 252 bytes, not {options.Count}.");

        // The kernel's BTF has no Geneve header (the driver is a module), so the layout is RFC 8926's.
        var bytes = new byte[8 + options.Count + payload.Length];
        bytes[0] = (byte)(Version << 6 | ((OptionsLength ?? options.Count / 4) & 0x3F));
        bytes[1] = (byte)((Oam ? 0x80 : 0) | (Critical ? 0x40 : 0));
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), ProtocolType ?? EtherTypeOf(Next(layers, index)));
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), (uint)Vni << 8);
        options.CopyTo(bytes, 8);
        payload.CopyTo(bytes, 8 + options.Count);
        return bytes;
    }
}

/// <summary>Bytes written as they are.</summary>
public sealed class PayloadLayer : PacketLayer
{
    internal PayloadLayer(byte[] data) => Data = data;

    public byte[] Data { get; set; }

    internal override byte[] Write(byte[] payload, IReadOnlyList<PacketLayer> layers, int index) => [.. Data, .. payload];
}

/// <summary>MAC addresses as bytes.</summary>
internal static class Mac
{
    internal static void Write(PhysicalAddress address, Span<byte> to)
    {
        var bytes = address.GetAddressBytes();
        if (bytes.Length != 6)
            throw new InvalidOperationException($"An Ethernet address is 6 bytes, not {bytes.Length}: '{address}'.");
        bytes.CopyTo(to);
    }
}

/// <summary>IP addresses as bytes.</summary>
internal static class Ip
{
    internal static void WriteV4(IPAddress address, Span<byte> to) => Write(address, AddressFamily.InterNetwork, to);

    internal static void WriteV6(IPAddress address, Span<byte> to) => Write(address, AddressFamily.InterNetworkV6, to);

    /// <summary>An IPv4 address as the number a header structure's address property takes.</summary>
    internal static uint V4(IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[4];
        WriteV4(address, bytes);
        return BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }

    private static void Write(IPAddress address, AddressFamily family, Span<byte> to)
    {
        if (address.AddressFamily != family)
            throw new InvalidOperationException($"'{address}' is not an {(family == AddressFamily.InterNetwork ? "IPv4" : "IPv6")} address.");
        address.TryWriteBytes(to, out _);
    }
}
