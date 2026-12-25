using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Nbpf.Testing;

/// <summary>
/// The Internet checksum (RFC 1071) of IPv4, TCP, UDP, ICMP and ICMPv6. <see cref="PacketBuilder"/> and <see cref="ParsedPacket"/> use it; it is here for a test that
/// builds a header of its own or checks one.
/// </summary>
/// <remarks>A sum is carried between calls as a <see cref="uint"/>: <see cref="Add"/> the parts, then <see cref="Finish"/>. Only the last part may have an odd length.</remarks>
public static class InternetChecksum
{
    /// <summary>The checksum of <paramref name="data"/>: the value the checksum field takes, in host order, when <paramref name="data"/> holds zero there.</summary>
    public static ushort Compute(ReadOnlySpan<byte> data) => Finish(Add(0, data));

    /// <summary>Adds the big-endian 16-bit words of <paramref name="data"/> to <paramref name="sum"/>; an odd last byte is padded with a zero.</summary>
    public static uint Add(uint sum, ReadOnlySpan<byte> data)
    {
        ulong total = sum;
        for (; data.Length >= 2; data = data[2..])
            total += BinaryPrimitives.ReadUInt16BigEndian(data);
        if (data.Length == 1)
            total += (uint)(data[0] << 8);
        while (total > uint.MaxValue)
            total = (total & uint.MaxValue) + (total >> 32);
        return (uint)total;
    }

    /// <summary>Folds a sum into 16 bits and complements it.</summary>
    public static ushort Finish(uint sum)
    {
        while (sum >> 16 != 0)
            sum = (sum & 0xFFFF) + (sum >> 16);
        return (ushort)~sum;
    }

    /// <summary>
    /// The sum of the pseudo-header that the TCP, UDP and ICMPv6 checksums start with (RFC 9293 section 3.1, RFC 8200 section 8.1): both addresses, the protocol and the length of
    /// the upper-layer header and data.
    /// </summary>
    /// <exception cref="ArgumentException">The addresses are not of the same family.</exception>
    public static uint PseudoHeader(IPAddress source, IPAddress destination, byte protocol, int length)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (source.AddressFamily != destination.AddressFamily)
            throw new ArgumentException("The source and destination addresses are of different families.", nameof(destination));
        if (source.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
            throw new ArgumentException("A pseudo-header is of IPv4 or IPv6 addresses.", nameof(source));

        var sum = Add(Add(0, source.GetAddressBytes()), destination.GetAddressBytes());
        Span<byte> rest = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(rest, (uint)length);
        BinaryPrimitives.WriteUInt32BigEndian(rest[4..], protocol);
        return Add(sum, rest);
    }
}
