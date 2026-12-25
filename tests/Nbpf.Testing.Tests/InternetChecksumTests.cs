using System.Net;
using Xunit;

namespace Nbpf.Testing.Tests;

/// <summary>The checksum against published vectors.</summary>
public class InternetChecksumTests
{
    [Fact]
    public void The_example_of_RFC_1071()
    {
        byte[] words = [0x00, 0x01, 0xf2, 0x03, 0xf4, 0xf5, 0xf6, 0xf7];
        // RFC 1071 section 3: the one's complement sum is ddf2.
        Assert.Equal(unchecked((ushort)~0xddf2), InternetChecksum.Compute(words));
    }

    [Fact]
    public void A_known_IPv4_header()
    {
        // The worked example of an IPv4 header checksum: its field, b861, computed over the header with the field zero.
        var header = Convert.FromHexString("450000730000400040110000c0a80001c0a800c7");
        Assert.Equal(0xb861, InternetChecksum.Compute(header));
        header[10] = 0xb8;
        header[11] = 0x61;
        Assert.Equal(0, InternetChecksum.Compute(header));
    }

    [Fact]
    public void An_odd_last_byte_is_padded_with_zero_and_parts_add_up()
    {
        byte[] data = [1, 2, 3, 4, 5];
        Assert.Equal(InternetChecksum.Compute([1, 2, 3, 4, 5, 0]), InternetChecksum.Compute(data));
        Assert.Equal(InternetChecksum.Compute(data), InternetChecksum.Finish(InternetChecksum.Add(InternetChecksum.Add(0, data.AsSpan(0, 2)), data.AsSpan(2))));
    }

    [Fact]
    public void The_carries_of_a_long_run_of_ones_are_folded_back()
    {
        var data = new byte[1 << 20];
        Array.Fill(data, (byte)0xFF);
        Assert.Equal(0, InternetChecksum.Compute(data));
    }

    [Fact]
    public void Pseudo_headers_take_two_addresses_of_one_family()
    {
        // RFC 9293's IPv4 pseudo-header, written out: addresses, zero, protocol, length.
        var sum = InternetChecksum.PseudoHeader(IPAddress.Parse("192.168.0.1"), IPAddress.Parse("192.168.0.199"), 17, 95);
        Assert.Equal(InternetChecksum.Compute(Convert.FromHexString("c0a80001c0a800c700000000005f00000011")), InternetChecksum.Finish(sum));
        Assert.Throws<ArgumentException>(() => InternetChecksum.PseudoHeader(IPAddress.Loopback, IPAddress.IPv6Loopback, 17, 8));
    }
}
