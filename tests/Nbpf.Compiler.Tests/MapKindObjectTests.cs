using System.Buffers.Binary;
using Nbpf.Btf;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The maps beyond tables, in the compiled object: each map's BTF definition and the sections the loader reads.</summary>
public class MapKindObjectTests
{
    /// <summary>An object of the fixtures without mistakes that the fixtures' own target cannot have: a newer helper, or one its program type may not call.</summary>
    internal static byte[] Newer(string name, CompilerOptions options)
    {
        var diagnostics = new DiagnosticBag();
        using var assemblies = new AssemblySet();
        var assembly = assemblies.Open(typeof(Nbpf.Compiler.NegativeFixtures.UserRingMaps).Assembly.Location);
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, options).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    private static Dictionary<string, BtfMapDef> Maps(byte[] bytes) =>
        BtfMapDefReader.Read(BtfReader.Read(ElfReader.Read(bytes).FindSection(".BTF")!.Data)).ToDictionary(m => m.Name);

    private static (uint Type, uint MaxEntries, uint Key, uint Value, uint Flags) Shape(BtfMapDef m) => (m.MapType, m.MaxEntries, m.KeySize, m.ValueSize, m.MapFlags);

    [Fact]
    public void Redirect_socket_and_cgroup_maps_are_defined_as_libbpf_defines_them()
    {
        var maps = Maps(ObjectWriterTests.WriteObject("RedirectMaps"));

        Assert.Equal((4u, 0u, 4u, 4u, 0u), Shape(maps["events"]));
        Assert.Equal((14u, 8u, 4u, 4u, 0u), Shape(maps["ports"]));
        Assert.Equal((25u, 8u, 4u, 8u, 0u), Shape(maps["routes"]));
        Assert.Equal((16u, 8u, 4u, 8u, 0u), Shape(maps["cpus"]));
        Assert.Equal((17u, 8u, 4u, 4u, 0u), Shape(maps["sockets"]));
        Assert.Equal((15u, 4u, 4u, 8u, 0u), Shape(maps["socks"]));
        Assert.Equal((18u, 4u, 8u, 8u, 0u), Shape(maps["namedSocks"]));
        Assert.Equal((8u, 4u, 4u, 4u, 0u), Shape(maps["cgroups"]));
        Assert.Equal((27u, 4096u, 0u, 0u, 0u), Shape(maps["ring"]));
        Assert.Equal((20u, 4u, 4u, 8u, 0u), Shape(Maps(ObjectWriterTests.WriteObject("ReusePortMaps"))["workers"]));
    }

    [Fact]
    public void A_map_of_maps_describes_its_inner_maps_in_values()
    {
        var maps = Maps(ObjectWriterTests.WriteObject("RedirectMaps"));

        var arrays = maps["arrays"];
        Assert.Equal((12u, 4u, 4u), (arrays.MapType, arrays.MaxEntries, arrays.KeySize));
        Assert.Equal((2u, 2u, 4u, 8u, 0u), Shape(BtfMapDefReader.ReadInner(arrays)!.Value));

        var tenants = maps["tenants"];
        Assert.Equal((13u, 4u, 4u), (tenants.MapType, tenants.MaxEntries, tenants.KeySize));
        Assert.Equal((1u, 16u, 4u, 8u, 0u), Shape(BtfMapDefReader.ReadInner(tenants)!.Value));

        Assert.Equal((27u, 4096u, 0u, 0u, 0u), Shape(BtfMapDefReader.ReadInner(maps["rings"])!.Value));
    }

    [Fact]
    public void Programs_of_device_and_CPU_maps_are_in_their_sections()
    {
        var sections = ElfReader.Read(ObjectWriterTests.WriteObject("RedirectMaps")).Sections.Select(s => s.Name).ToList();

        Assert.Contains("xdp/devmap", sections);
        Assert.Contains("xdp/cpumap", sections);
    }

    [Fact]
    public void Stack_trace_and_storage_maps_have_the_sizes_and_flags_the_kernel_asks_for()
    {
        var maps = Maps(ObjectWriterTests.WriteObject("TracingMaps"));

        Assert.Equal((7u, 64u, 4u, 32u * 8, 0u), Shape(maps["stacks"]));
        Assert.Equal((7u, 64u, 4u, 16u * 32, 0x20u), Shape(maps["userStacks"])); // BPF_F_STACK_BUILD_ID
        Assert.Equal((29u, 0u, 4u, 8u, 1u), Shape(maps["perTask"])); // BPF_F_NO_PREALLOC
        Assert.Equal((24u, 0u, 4u, 8u, 1u), Shape(maps["perSocket"]));
        Assert.NotNull(maps["perSocket"].KeyType); // the kernel wants a storage map's types
        Assert.NotNull(maps["perSocket"].ValueType);

        Assert.Equal((28u, 0u, 4u, 8u, 1u), Shape(Maps(Newer("InodeMaps", CompilerOptions.Default))["perInode"]));

        var bloom = Maps(ObjectWriterTests.WriteObject("BloomMaps"))["seen"];
        Assert.Equal((30u, 1000u, 0u, 8u, 0u), Shape(bloom));
        Assert.Equal(3ul, bloom.MapExtra);
    }

    [Fact]
    public void The_maps_of_newer_kernels_are_defined_for_the_kernel_the_object_is_compiled_for()
    {
        var newer = new CompilerOptions { TargetKernel = new KernelVersion(6, 2) };

        Assert.Equal((32u, 0u, 4u, 8u, 1u), Shape(Maps(Newer("CgroupStorageMaps", newer))["perCgroup"]));
        Assert.Equal((31u, 4096u, 0u, 0u, 0u), Shape(Maps(Newer("UserRingMaps", newer))["orders"]));

        // The legacy cgroup storage's helper is for cgroup programs only, so this XDP object is compiled with the helper check off.
        var legacy = Maps(Newer("LegacyCgroupStorage", new CompilerOptions { CheckHelpers = false }));
        Assert.Equal((19u, 0u, 16u, 8u, 0u), Shape(legacy["shared"]));
        Assert.Equal((21u, 0u, 16u, 8u, 0u), Shape(legacy["perCpu"]));
    }

    [Fact]
    public void The_socket_maps_verdicts_call_their_helpers()
    {
        // Only sk_skb programs may call them, so this tc object is compiled with the helper check off.
        var bytes = Newer("SocketVerdicts", new CompilerOptions { CheckHelpers = false });
        var code = ElfReader.Read(bytes).Sections.Single(s => s.Name == "tc").Data;

        var called = Enumerable.Range(0, code.Length / 8).Where(i => code[i * 8] == 0x85).Select(i => BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i * 8 + 4))).ToList();
        Assert.Contains(52, called); // bpf_sk_redirect_map
        Assert.Contains(72, called); // bpf_sk_redirect_hash
    }

    [Fact]
    public void The_arena_kfuncs_take_an_arena_and_no_other_map()
    {
        // The C# type is what refuses another map: the verifier lets one through, and the kernel then gives no page.
        var kfuncs = typeof(Nbpf.Kernel.Kfuncs).GetMethods().Where(m => m.Name.StartsWith("BpfArena", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(kfuncs);
        Assert.All(kfuncs, m => Assert.Equal(typeof(Nbpf.Kernel.Arena), m.GetParameters()[0].ParameterType));
    }

    [Fact]
    public void An_arena_has_its_globals_in_the_arena_section()
    {
        var bytes = ObjectWriterTests.WriteObject("ArenaMaps");

        var arena = Maps(bytes)["memory"];
        Assert.Equal((33u, 16u, 0u, 0u, 0x400u), Shape(arena)); // BPF_F_MMAPABLE
        var elf = ElfReader.Read(bytes);
        Assert.Equal(16ul, elf.FindSection(".addr_space.1")!.Size);
    }
}
