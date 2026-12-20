using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A struct as the key of a hash map (<c>HashMap&lt;FlowKey, ulong&gt;</c>). The hash-style maps take the key by <c>in</c>, as the longest-prefix trie always has: a by-value struct was
/// refused (NBPF2011), and a flow key is the usual shape of a hash map's key.
/// </summary>
public class StructKeyTests
{
    private const uint Pass = 2;

    private static byte[] Frame(uint source, uint destination)
    {
        var frame = new byte[64];
        BitConverter.GetBytes(source).CopyTo(frame, 0);
        BitConverter.GetBytes(destination).CopyTo(frame, 4);
        return frame;
    }

    [Fact]
    public void A_hash_map_with_a_struct_key_compiles_and_is_declared_with_the_structs_size()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("FlowCounts"));
        var btf = BtfReader.Read(elf.FindSection(".BTF")!.Data);

        var flows = BpfMapPlanner.Plan(elf, btf).Single(m => m.Name == "flows");

        Assert.Equal(BpfMapType.Hash, flows.Type);
        Assert.Equal(8u, flows.KeySize);
        Assert.Equal(8u, flows.ValueSize);
        var key = btf.Types.OfType<IBtfStruct>().Single(t => t.Name == "FlowKey");
        Assert.Equal(["Source", "Destination"], key.Members.Select(m => m.Name).ToArray());
    }

    [KernelFact]
    public void Packets_are_counted_per_key_and_a_key_can_be_deleted()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("FlowCounts"));
        var flows = obj.Maps["flows"].AsTyped<FlowKey, ulong>();

        Assert.Equal(Pass, obj.Programs["Count"].TestRun(Frame(1, 2)));
        Assert.Equal(Pass, obj.Programs["Count"].TestRun(Frame(1, 2)));
        Assert.Equal(Pass, obj.Programs["Count"].TestRun(Frame(2, 1))); // the same words the other way round is another flow

        Assert.Equal(2ul, flows[new FlowKey { Source = 1, Destination = 2 }]);
        Assert.Equal(1ul, flows[new FlowKey { Source = 2, Destination = 1 }]);

        Assert.Equal(Pass, obj.Programs["Forget"].TestRun(Frame(1, 2)));
        Assert.False(flows.TryGetValue(new FlowKey { Source = 1, Destination = 2 }, out _));
        Assert.Equal(1ul, flows[new FlowKey { Source = 2, Destination = 1 }]);
    }
}
