using System.Buffers.Binary;
using System.Net;
using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Struct keys that are not 1, 2, 4 or 8 bytes: a 16-byte flow key in a hash map and the 20-byte <see cref="Ipv6LpmKey"/> in a trie.</summary>
public class WideKeyTests
{
    private const uint Drop = 1;
    private const uint Pass = 2;

    private static byte[] Flow(byte protocol)
    {
        var frame = new byte[64];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(8), 3);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(10), 4);
        frame[12] = protocol;
        return frame;
    }

    private static TupleKey Tuple(byte protocol) => new() { Source = 1, Destination = 2, SourcePort = 3, DestinationPort = 4, Protocol = protocol };

    private static byte[] Frame(string address, byte first = 0, byte second = 0)
    {
        var frame = new byte[64];
        frame[0] = first;
        frame[1] = second;
        IPAddress.Parse(address).GetAddressBytes().CopyTo(frame, 38);
        return frame;
    }

    private static Ipv6LpmKey Prefix(string address, uint length)
    {
        var bytes = IPAddress.Parse(address).GetAddressBytes();
        return new() { PrefixLength = length, AddressHigh = BinaryPrimitives.ReadUInt64LittleEndian(bytes), AddressLow = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(8)) };
    }

    [Fact]
    public void The_maps_are_declared_with_the_structs_sizes()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("WideKeys"));
        var maps = BpfMapPlanner.Plan(elf, BtfReader.Read(elf.FindSection(".BTF")!.Data));

        Assert.Equal(16u, maps.Single(m => m.Name == "flows").KeySize);
        Assert.Equal(20u, maps.Single(m => m.Name == "routes").KeySize);
    }

    [KernelFact]
    public void A_16_byte_key_is_looked_up_updated_and_deleted_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("WideKeys"));
        var flows = obj.Maps["flows"].AsTyped<TupleKey, ulong>();

        Assert.Equal(Pass, obj.Programs["Count"].TestRun(Flow(6)));
        Assert.Equal(Pass, obj.Programs["Count"].TestRun(Flow(6)));
        Assert.Equal(Pass, obj.Programs["Count"].TestRun(Flow(17)));
        Assert.Equal(2ul, flows[Tuple(6)]);
        Assert.Equal(1ul, flows[Tuple(17)]);

        Assert.Equal(Pass, obj.Programs["Forget"].TestRun(Flow(6)));
        Assert.False(flows.TryGetValue(Tuple(6), out _));
        Assert.Equal(1ul, flows[Tuple(17)]);
    }

    [KernelFact]
    public void An_IPv6_trie_matches_the_longest_prefix_and_is_changed_by_the_program_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("WideKeys"));
        var routes = obj.Maps["routes"].AsTyped<Ipv6LpmKey, uint>();
        var routed = obj.Maps["routed"].AsTyped<uint, uint>();

        uint Lookup(string address)
        {
            Assert.Equal(Drop, obj.Programs["Route"].TestRun(Frame(address)));
            return routed[0u];
        }

        routes[Prefix("2001:db8::", 32)] = 1;
        Assert.Equal(Drop, obj.Programs["Add"].TestRun(Frame("2001:db8:0:0:1::", first: 80, second: 2)));
        Assert.True(routes.TryGetValue(Prefix("2001:db8:0:0:1::", 80), out var added));
        Assert.Equal(2u, added);

        Assert.Equal(2u, Lookup("2001:db8::1:0:0:9")); // the /80, past the first eight bytes
        Assert.Equal(1u, Lookup("2001:db8::2:0:0:9")); // not the /80, so the /32
        Assert.Equal(0xFFFFu, Lookup("2001:db9::1"));

        Assert.Equal(Drop, obj.Programs["Remove"].TestRun(Frame("2001:db8:0:0:1::", first: 80)));
        Assert.Equal(1u, routes[Prefix("2001:db8:0:0:1::", 80)]); // a trie's lookup falls back to the /32
        Assert.Equal(1u, Lookup("2001:db8::1:0:0:9"));
    }

    private static string Text(Ipv6LpmKey key) => $"{new IPAddress(MemoryMarshal.AsBytes(new ReadOnlySpan<Ipv6LpmKey>(in key))[4..])}/{key.PrefixLength}";

    [Fact]
    public void The_IPv6_key_is_the_prefix_length_and_then_the_address_as_it_is_in_a_packet()
    {
        var key = Prefix("2001:db8:a000:1:abcd:ef01:2345:6789", 128);

        var expected = new byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(expected, 128);
        IPAddress.Parse("2001:db8:a000:1:abcd:ef01:2345:6789").GetAddressBytes().CopyTo(expected, 4);
        Assert.Equal(expected, MemoryMarshal.AsBytes(new ReadOnlySpan<Ipv6LpmKey>(in key)).ToArray());
    }

    [KernelFact]
    public void An_IPv6_trie_matches_prefixes_of_every_shape_bit_by_bit_from_the_first_byte_of_the_packet()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("WideKeys"));
        var routes = obj.Maps["routes"].AsTyped<Ipv6LpmKey, uint>();
        var routed = obj.Maps["routed"].AsTyped<uint, uint>();

        uint Lookup(string address)
        {
            Assert.Equal(Drop, obj.Programs["Route"].TestRun(Frame(address)));
            return routed[0u];
        }

        // Lengths that end inside a byte, in each half of the address, and at the boundaries.
        routes[Prefix("2001:db8:a000::", 36)] = 2;
        routes[Prefix("2001:db8:a000:1::", 64)] = 3;
        routes[Prefix("2001:db8:a000:1:abc0::", 76)] = 4;
        routes[Prefix("2001:db8:a000:1:abcd:ef01:2345:6789", 128)] = 5;

        Assert.Equal(0xFFFFu, Lookup("2001:db8:b000::1")); // the 33rd to 36th bits are not the /36's
        Assert.Equal(0xFFFFu, Lookup("fd00::1"));

        routes[Prefix("::", 0)] = 1;

        Assert.Equal(5u, Lookup("2001:db8:a000:1:abcd:ef01:2345:6789")); // /128
        Assert.Equal(4u, Lookup("2001:db8:a000:1:abcd:ef01:2345:6788")); // the last bit differs, so the /76
        Assert.Equal(4u, Lookup("2001:db8:a000:1:abcf:ffff:ffff:ffff")); // the low half of the 10th byte is past the /76
        Assert.Equal(3u, Lookup("2001:db8:a000:1:abd0::"));              // the 76 bits differ, so the /64
        Assert.Equal(2u, Lookup("2001:db8:a000:2:abcd:ef01:2345:6789")); // the 64 bits differ, so the /36
        Assert.Equal(2u, Lookup("2001:db8:afff:ffff::"));                // the low half of the 5th byte is past the /36
        Assert.Equal(1u, Lookup("2001:db8:b000::1"));                    // only the /0
        Assert.Equal(1u, Lookup("fd00::1"));
    }

    [KernelFact]
    public void The_host_lists_and_deletes_the_IPv6_prefixes_it_wrote()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("WideKeys"));
        var routes = obj.Maps["routes"].AsTyped<Ipv6LpmKey, uint>();
        Ipv6LpmKey[] keys = [Prefix("::", 0), Prefix("2001:db8:a000::", 36), Prefix("2001:db8:a000:1::", 64), Prefix("2001:db8:a000:1::42", 128)];
        for (var i = 0; i < keys.Length; i++)
            routes[keys[i]] = (uint)i + 1;

        // The keys the kernel gives back are the ones written, bytes and all.
        Assert.Equal(
            keys.Select((key, i) => $"{Text(key)}={i + 1}").Order(),
            routes.Enumerate().Select(entry => $"{Text(entry.Key)}={entry.Value}").Order());

        // A lookup from user space is a longest-prefix match too.
        Assert.Equal(4u, routes[Prefix("2001:db8:a000:1::42", 128)]);
        Assert.Equal(3u, routes[Prefix("2001:db8:a000:1::43", 128)]);
        Assert.Equal(2u, routes[Prefix("2001:db8:a000:9::", 128)]);

        routes[keys[2]] = 30;
        Assert.Equal(30u, routes[Prefix("2001:db8:a000:1::43", 128)]);

        Assert.True(routes.Delete(keys[2]));
        Assert.False(routes.Delete(keys[2]));
        Assert.Equal(2u, routes[Prefix("2001:db8:a000:1::43", 128)]);
        Assert.True(routes.Delete(keys[0]));
        Assert.False(routes.TryGetValue(Prefix("fd00::1", 128), out _));
    }

    [KernelTheory]
    [InlineData("::", 0)]
    [InlineData("2001:db8:a000::", 36)]
    [InlineData("2001:db8:a000:1::", 64)]
    [InlineData("2001:db8:a000:1:abc0::", 76)]
    [InlineData("2001:db8:a000:1:abcd:ef01:2345:6789", 128)]
    public void The_program_adds_and_removes_IPv6_prefixes_and_the_host_sees_them_in_the_kernel(string address, int length)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("WideKeys"));
        var routes = obj.Maps["routes"].AsTyped<Ipv6LpmKey, uint>();

        Assert.Equal(Drop, obj.Programs["Add"].TestRun(Frame(address, first: (byte)length, second: 7)));
        var entry = Assert.Single(routes.Enumerate());
        Assert.Equal((Text(Prefix(address, (uint)length)), 7u), (Text(entry.Key), entry.Value));

        Assert.Equal(Drop, obj.Programs["Remove"].TestRun(Frame(address, first: (byte)length)));
        Assert.Empty(routes.Enumerate());
    }
}
