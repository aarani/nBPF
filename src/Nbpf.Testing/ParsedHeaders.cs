using System.Net;
using System.Net.NetworkInformation;

namespace Nbpf.Testing;

// What ParsedPacket read: the fields of each header as they were on the wire, and whether its checksum is right. A checksum verdict is null when the packet
// does not hold what the checksum covers (a fragment, or a packet cut short), so nothing can be said of it.

/// <summary>An Ethernet header that was read.</summary>
public sealed record ParsedEthernet(PhysicalAddress Source, PhysicalAddress Destination, ushort EtherType);

/// <summary>A VLAN tag that was read. <see cref="Tpid"/> is the type that introduced it, <see cref="EtherType"/> the one of what follows.</summary>
public sealed record ParsedVlanTag(int Id, int Priority, bool DropEligible, ushort Tpid, ushort EtherType);

/// <summary>An ARP message for IPv4 over Ethernet that was read.</summary>
public sealed record ParsedArp(
    ushort Operation, PhysicalAddress SenderHardwareAddress, IPAddress SenderAddress, PhysicalAddress TargetHardwareAddress, IPAddress TargetAddress,
    ushort HardwareType, ushort ProtocolType);

/// <summary>An IPv4 header that was read. <see cref="FragmentOffset"/> is in bytes, <see cref="HeaderLength"/> in bytes too.</summary>
public sealed record ParsedIpv4(
    IPAddress Source, IPAddress Destination, byte Tos, ushort Id, bool DontFragment, bool MoreFragments, int FragmentOffset, byte Ttl, byte Protocol,
    int HeaderLength, ushort TotalLength, ushort Checksum, bool ChecksumValid, ReadOnlyMemory<byte> Options)
{
    /// <summary>Whether this is one fragment of a datagram.</summary>
    public bool IsFragment => MoreFragments || FragmentOffset != 0;
}

/// <summary>An IPv6 header that was read.</summary>
public sealed record ParsedIpv6(IPAddress Source, IPAddress Destination, byte TrafficClass, uint FlowLabel, ushort PayloadLength, byte NextHeader, byte HopLimit);

/// <summary>
/// An IPv6 extension header that was read, or an authentication header after an IPv4 header: <see cref="Data"/> is what follows its next header and length bytes
/// (of a fragment header, its next header and reserved bytes).
/// </summary>
public sealed record ParsedIpv6Extension(byte Protocol, byte NextHeader, ReadOnlyMemory<byte> Data);

/// <summary>An IPv6 fragment header that was read. <see cref="Offset"/> is in bytes.</summary>
public sealed record ParsedIpv6Fragment(int Offset, bool MoreFragments, uint Identification);

/// <summary>A TCP header that was read. <see cref="HeaderLength"/> is in bytes.</summary>
public sealed record ParsedTcp(
    ushort SourcePort, ushort DestinationPort, uint SequenceNumber, uint AcknowledgmentNumber, TcpFlags Flags, ushort Window, ushort UrgentPointer,
    ushort Checksum, bool? ChecksumValid, int HeaderLength, IReadOnlyList<TcpOption> Options);

/// <summary>
/// A UDP header that was read. A checksum of zero means the datagram has none: <see cref="ChecksumValid"/> is then true over IPv4 and false over IPv6, where
/// one is required.
/// </summary>
public sealed record ParsedUdp(ushort SourcePort, ushort DestinationPort, ushort Length, ushort Checksum, bool? ChecksumValid);

/// <summary>An ICMP or ICMPv6 header that was read.</summary>
public sealed record ParsedIcmp(byte Type, byte Code, uint RestOfHeader, ushort Checksum, bool? ChecksumValid)
{
    /// <summary>The identifier of an echo request or reply.</summary>
    public ushort Identifier => (ushort)(RestOfHeader >> 16);

    /// <summary>The sequence number of an echo request or reply.</summary>
    public ushort Sequence => (ushort)RestOfHeader;
}

/// <summary>A VXLAN header that was read.</summary>
public sealed record ParsedVxlan(int Vni, byte Flags);

/// <summary>A Geneve header that was read.</summary>
public sealed record ParsedGeneve(int Vni, bool Oam, bool Critical, ushort ProtocolType, byte Version, IReadOnlyList<GeneveOption> Options);
