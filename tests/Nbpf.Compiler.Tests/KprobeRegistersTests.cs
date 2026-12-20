using Nbpf.Btf;
using Nbpf.Compiler.Object;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// One kprobe object reads the registers of both architectures: <c>ctx.Arg0</c> asks the loader whether this kernel's <c>pt_regs</c> has <c>di</c> (x86_64's) and reads either that or arm64's
/// <c>regs[0]</c>. The loader's resolver answers for a kernel of each shape (x86_64's layout, and arm64's, whose registers are in an anonymous struct), so the object is checked
/// against both without an arm64 machine; the kernel test of <see cref="KernelKprobeTests"/> runs the x86_64 half on a real one.
/// </summary>
public class KprobeRegistersTests
{
    private static readonly Lazy<(IBtfTypeGraph Types, IReadOnlyList<BtfCoreRelo> Relos)> Object = new(() =>
    {
        var bytes = ObjectWriterTests.WriteObject("KprobeOpen");
        var elf = ElfReader.Read(bytes);
        var btf = elf.FindSection(".BTF")!.Data;
        var relos = BtfExtReader.Read(elf.FindSection(".BTF.ext")!.Data, btf).CoreRelos.SelectMany(s => s.Records).ToList();
        return (BtfReader.Read(btf), relos);
    });

    /// <summary>The members of a local struct, by the access string's index: "0:3" is member 3 of the struct the relocation's type id names.</summary>
    private static string Member(IBtfTypeGraph types, BtfCoreRelo relo)
    {
        var index = int.Parse(relo.AccessString.Split(':')[1]);
        return ((IBtfStruct)types[(int)relo.TypeId]).Members[index].Name;
    }

    private static string Struct(IBtfTypeGraph types, BtfCoreRelo relo) => ((IBtfStruct)types[(int)relo.TypeId]).Name;

    /// <summary>Linux's x86_64 <c>struct pt_regs</c> (the UAPI one, asm/ptrace.h): twenty-one 8-byte registers in this order.</summary>
    private static IBtfTypeGraph X86()
    {
        var btf = new BtfBuilder();
        var u64 = btf.Int("long unsigned int", 8, false);
        string[] names = ["r15", "r14", "r13", "r12", "bp", "bx", "r11", "r10", "r9", "r8", "ax", "cx", "dx", "si", "di", "orig_ax", "ip", "cs", "flags", "sp", "ss"];
        btf.Struct("pt_regs", names.Length * 8, names.Select((n, i) => new BtfMemberSpec(n, u64, i * 64)).ToList());
        return BtfReader.Read(btf.Build());
    }

    /// <summary>arm64's <c>struct pt_regs</c>: an anonymous union of <c>user_pt_regs</c> and an anonymous struct that holds <c>regs[31]</c>, <c>sp</c>, <c>pc</c> and <c>pstate</c>, then more.</summary>
    private static IBtfTypeGraph Arm64()
    {
        var btf = new BtfBuilder();
        var u64 = btf.Int("long unsigned int", 8, false);
        var u32 = btf.Int("unsigned int", 4, false);
        var regs = btf.Array(u64, u32, 31);
        var inner = btf.Struct("", 272, [new("regs", regs, 0), new("sp", u64, 248 * 8), new("pc", u64, 256 * 8), new("pstate", u64, 264 * 8)]);
        btf.Struct("pt_regs", 336, [new("", inner, 0), new("orig_x0", u64, 272 * 8), new("syscallno", btf.Int("int", 4, true), 280 * 8)]);
        return BtfReader.Read(btf.Build());
    }

    [Fact]
    public void The_object_asks_whether_the_kernel_has_di_and_reads_the_registers_of_either_architecture()
    {
        var (types, relos) = Object.Value;
        var exists = relos.Where(r => r.Kind == BtfCoreReloKind.FieldExists).ToList();

        Assert.NotEmpty(exists);
        Assert.All(exists, r => Assert.Equal(("pt_regs", "di"), (Struct(types, r), Member(types, r))));
        Assert.Contains(relos, r => r.Kind == BtfCoreReloKind.FieldByteOffset && Struct(types, r) == "pt_regs___arm64" && Member(types, r) == "regs");
        Assert.Contains(relos, r => r.Kind == BtfCoreReloKind.FieldByteOffset && Struct(types, r) == "pt_regs" && Member(types, r) == "ax");
    }

    [Fact]
    public void On_an_x86_64_kernel_di_exists_and_the_registers_are_at_their_offsets()
    {
        var (types, relos) = Object.Value;
        var resolver = new CoreReloResolver();
        var target = X86();

        foreach (var relo in relos.Where(r => r.Kind == BtfCoreReloKind.FieldExists))
            Assert.Equal(1ul, resolver.Resolve(relo, types, target).NewValue);

        var ax = relos.First(r => r.Kind == BtfCoreReloKind.FieldByteOffset && Struct(types, r) == "pt_regs" && Member(types, r) == "ax");
        Assert.Equal(80ul, resolver.Resolve(ax, types, target).NewValue);
        var di = relos.First(r => r.Kind == BtfCoreReloKind.FieldByteOffset && Struct(types, r) == "pt_regs" && Member(types, r) == "di");
        Assert.Equal(112ul, resolver.Resolve(di, types, target).NewValue);
    }

    [Fact]
    public void On_an_arm64_kernel_di_does_not_exist_and_regs_is_found_through_the_anonymous_struct()
    {
        var (types, relos) = Object.Value;
        var resolver = new CoreReloResolver();
        var target = Arm64();

        foreach (var relo in relos.Where(r => r.Kind == BtfCoreReloKind.FieldExists))
            Assert.Equal(0ul, resolver.Resolve(relo, types, target).NewValue);

        // The flavor type pt_regs___arm64 matches the kernel's pt_regs, and its regs member is the one inside the anonymous struct, at byte 0.
        var regs = relos.First(r => r.Kind == BtfCoreReloKind.FieldByteOffset && Struct(types, r) == "pt_regs___arm64" && Member(types, r) == "regs");
        var result = resolver.Resolve(regs, types, target);
        Assert.False(result.Poison);
        Assert.Equal(0ul, result.NewValue);
    }
}
