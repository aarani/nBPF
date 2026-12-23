using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A map declares the flags it is created with, <c>[MapFlags(MapCreateFlags.NoPrealloc)]</c>, which reach the kernel as the object's <c>map_flags</c>.</summary>
public class MapFlagsTests
{
    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void The_flags_are_the_values_the_header_defines_for_map_creation_and_for_xdp()
    {
        Assert.Equal(1u, (uint)MapCreateFlags.NoPrealloc);
        Assert.Equal(2u, (uint)MapCreateFlags.NoCommonLru);
        Assert.Equal(8u, (uint)MapCreateFlags.Rdonly);
        Assert.Equal(0x80u, (uint)MapCreateFlags.RdonlyProg);
        Assert.True(typeof(MapCreateFlags).IsDefined(typeof(FlagsAttribute), false));
        Assert.Equal([0, 1, 2, 3, 4], new[] { XdpAction.Aborted, XdpAction.Drop, XdpAction.Pass, XdpAction.Tx, XdpAction.Redirect }.Select(a => (int)a));
    }

    [Fact]
    public void The_object_carries_each_maps_flags_in_its_definition_and_a_trie_always_has_no_preallocation()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "MapCreation");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("map sparse: hash<uint, ulong>, max_entries 8", output);

        var bytes = ObjectWriterTests.WriteObject("MapCreation");
        var elf = Nbpf.Elf.ElfReader.Read(bytes);
        var defs = Nbpf.Btf.BtfMapDefReader.Read(Nbpf.Btf.BtfReader.Read(elf.FindSection(".BTF")!.Data)).ToDictionary(d => d.Name);
        Assert.Equal(1u, defs["sparse"].MapFlags);
        Assert.Equal(1u | 0x80u, defs["locked"].MapFlags);
        Assert.Equal(0u, defs["plain"].MapFlags);
        Assert.Equal(0x100u, defs["queue"].MapFlags);
        Assert.Equal(8u, defs["stack"].MapFlags);

        var lpm = Nbpf.Btf.BtfMapDefReader.Read(Nbpf.Btf.BtfReader.Read(Nbpf.Elf.ElfReader.Read(ObjectWriterTests.WriteObject("LpmRoutes")).FindSection(".BTF")!.Data)).Single(d => d.Name == "routes");
        Assert.Equal(1u, lpm.MapFlags);
    }

    [KernelFact]
    public void The_kernel_creates_the_maps_with_the_flags_in_the_object()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapCreation"));

        Assert.Equal(1u, obj.Maps["sparse"].Flags);
        Assert.Equal(1u | 0x80u, obj.Maps["locked"].Flags);
        Assert.Equal(0u, obj.Maps["plain"].Flags);
        Assert.Equal(0x100u, obj.Maps["queue"].Flags);
        Assert.Equal(8u, obj.Maps["stack"].Flags);
    }

    [KernelFact]
    public void A_flag_the_kernel_does_not_allow_for_the_maps_type_refuses_the_object_in_the_kernel()
    {
        // BPF_F_NO_PREALLOC means nothing for an array, which the kernel's map creation says with EINVAL.
        Assert.ThrowsAny<Exception>(() => BpfObject.Load(ObjectWriterTests.WriteObject("BadMapFlags")));
    }
}
