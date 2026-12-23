using Nbpf.Btf;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A map declared <c>[PinByName]</c> is libbpf's <c>__uint(pinning, LIBBPF_PIN_BY_NAME)</c> in the object, which the loader pins and reuses.</summary>
public class KernelPinnedMapTests
{
    private static readonly byte[] Clang = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", "PinnedMaps.bpf.o"));

    private static List<(string, uint, uint, uint, uint, uint, uint)> Definitions(byte[] bytes) =>
        BtfMapDefReader.Read(BtfReader.Read(ElfReader.Read(bytes).FindSection(".BTF")!.Data))
            .Select(d => (d.Name, d.MapType, d.MaxEntries, d.KeySize, d.ValueSize, d.MapFlags, d.Pinning))
            .OrderBy(d => d.Name, StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void The_map_definitions_say_pinning_as_clang_writes_it()
    {
        var ours = Definitions(ObjectWriterTests.WriteObject("PinnedMaps"));

        Assert.Equal(Definitions(Clang), ours);
        Assert.Equal(["own_count", "recent", "shared_counts", "sparse"], ours.Select(d => d.Item1));
        Assert.Equal([0u, 1u, 1u, 1u], ours.Select(d => d.Item7));
    }

    [KernelFact(Pinning = true)]
    public void The_pinned_maps_are_taken_again_by_the_next_load()
    {
        var root = Path.Combine(Core.BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}");
        var options = new BpfLoadOptions { PinRootPath = root };
        try
        {
            var bytes = ObjectWriterTests.WriteObject("PinnedMaps");
            using (var first = BpfObject.Load(bytes, options))
            {
                first.Programs["Count"].TestRun(new byte[64]);
                first.Maps["recent"].AsSequence<ulong>().Push(7);
                Assert.Equal(Path.Combine(root, "shared_counts"), first.Maps["shared_counts"].PinnedPath);
                Assert.Null(first.Maps["own_count"].PinnedPath);
            }

            using var second = BpfObject.Load(bytes, options);
            Assert.All(["shared_counts", "sparse", "recent"], name => Assert.True(second.Maps[name].Reused, name));
            Assert.False(second.Maps["own_count"].Reused);
            second.Programs["Count"].TestRun(new byte[64]);
            Assert.Equal(2UL, second.Maps["shared_counts"].AsTyped<uint, ulong>()[0]);
            Assert.Equal(1UL, second.Maps["own_count"].AsTyped<uint, ulong>()[0]);
            // What the first load's run and host pushed is still queued, ahead of what the second run pushed.
            var recent = second.Maps["recent"].AsSequence<ulong>();
            foreach (var expected in new ulong[] { 1, 7, 1 })
            {
                Assert.True(recent.TryPop(out var queued));
                Assert.Equal(expected, queued);
            }
            Assert.False(recent.TryPop(out _));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
