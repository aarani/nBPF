using Xunit;

namespace Nbpf.Btf.Tests;

/// <summary>CO-RE candidates from modules' BTF: looked for only where the kernel's own BTF has no type of the name (libbpf's <c>bpf_core_find_cands</c>).</summary>
public class CoreReloModuleTests
{
    /// <summary>The program's <c>struct private</c>, with <c>b</c> first, and the kernel's int, which the modules are split from.</summary>
    private static (IBtfTypeGraph Local, int Private) Local()
    {
        var local = new BtfBlobBuilder();
        var i32 = local.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var type = local.AddStruct("nbpf_private___local", 4, new BtfBlobBuilder.Member("b", i32, 0));
        return (BtfReader.Read(local.Build()), type);
    }

    private static (BtfBlobBuilder Builder, int Int) Vmlinux()
    {
        var builder = new BtfBlobBuilder();
        return (builder, builder.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed));
    }

    private static IBtfTypeGraph Module(BtfBlobBuilder vmlinux, IBtfTypeGraph graph, int i32, uint offsetOfB)
    {
        var module = new BtfBlobBuilder(vmlinux);
        module.AddStruct("nbpf_private", (int)(offsetOfB / 8) + 4,
            new BtfBlobBuilder.Member("a", i32, 0), new BtfBlobBuilder.Member("b", i32, offsetOfB));
        return BtfReader.ReadSplit(module.Build(), graph);
    }

    private static CoreReloResult Resolve(BtfCoreReloKind kind, IBtfTypeGraph local, int type, IBtfTypeGraph target, params IBtfTypeGraph[] modules) =>
        new CoreReloResolver().Resolve(new BtfCoreRelo(0, (uint)type, kind == BtfCoreReloKind.TypeExists ? "0" : "0:0", kind), local, target, () => modules);

    [Fact]
    public void A_type_only_a_module_has_is_relocated_against_the_module()
    {
        var (local, type) = Local();
        var (vmlinux, i32) = Vmlinux();
        var graph = BtfReader.Read(vmlinux.Build());

        var offset = Resolve(BtfCoreReloKind.FieldByteOffset, local, type, graph, Module(vmlinux, graph, i32, offsetOfB: 64));
        var exists = Resolve(BtfCoreReloKind.TypeExists, local, type, graph, Module(vmlinux, graph, i32, offsetOfB: 64));

        Assert.Equal((8UL, false), (offset.NewValue, offset.Poison));
        Assert.Equal(1UL, exists.NewValue);
    }

    [Fact]
    public void The_kernels_own_type_is_taken_and_the_modules_are_not_asked()
    {
        var (local, type) = Local();
        var (vmlinux, i32) = Vmlinux();
        vmlinux.AddStruct("nbpf_private", 8, new BtfBlobBuilder.Member("a", i32, 0), new BtfBlobBuilder.Member("b", i32, 32));
        var graph = BtfReader.Read(vmlinux.Build());

        var result = new CoreReloResolver().Resolve(
            new BtfCoreRelo(0, (uint)type, "0:0", BtfCoreReloKind.FieldByteOffset), local, graph,
            () => throw new InvalidOperationException("the modules were asked"));

        Assert.Equal(4UL, result.NewValue);
    }

    [Fact]
    public void Modules_that_disagree_are_ambiguous()
    {
        var (local, type) = Local();
        var (vmlinux, i32) = Vmlinux();
        var graph = BtfReader.Read(vmlinux.Build());

        var error = Assert.Throws<CoreReloException>(() => Resolve(
            BtfCoreReloKind.FieldByteOffset, local, type, graph, Module(vmlinux, graph, i32, 32), Module(vmlinux, graph, i32, 64)));

        Assert.Contains("disagree", error.Message);
    }

    [Fact]
    public void A_type_neither_has_does_not_exist()
    {
        var (local, type) = Local();
        var (vmlinux, _) = Vmlinux();

        var result = Resolve(BtfCoreReloKind.TypeExists, local, type, BtfReader.Read(vmlinux.Build()));

        Assert.Equal(0UL, result.NewValue);
    }
}
