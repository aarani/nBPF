using System.Buffers.Binary;
using System.Net;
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
}
