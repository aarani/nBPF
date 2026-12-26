using Nbpf.Core.Insns;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// What an object is refused for when it is opened, as libbpf refuses it, before anything is read out of it or made in the kernel. No kernel is
/// needed: a load that got further would need one, and would fail otherwise.
/// </summary>
public class ObjectRefusalTests
{
    private static CraftedObject Object(ElfSymbolBinding binding)
    {
        var elf = new CraftedObject();
        var program = elf.Code("xdp", Asm.MovImm(Reg.R0, 2), Asm.Exit());
        elf.Define("drop", program, 0, 16, ElfSymbolType.Func, binding);
        // Not BTF: whoever reads it says so, so a refusal that does not was made first.
        elf.Data(".BTF", [1, 2, 3, 4]);
        return elf;
    }

    [Fact]
    public void A_big_endian_object_is_refused_as_that()
    {
        var bytes = Object(ElfSymbolBinding.Global).Build(bigEndian: true);
        Assert.Equal(ElfEndianness.Big, ElfReader.Read(bytes).Endianness);

        var refused = Assert.Throws<NotSupportedException>(() => BpfObject.Load(bytes));
        Assert.Contains("big-endian", refused.Message);
    }

    [Fact]
    public void A_static_function_in_a_program_section_is_refused_by_name()
    {
        var bytes = Object(ElfSymbolBinding.Local).Build();

        var refused = Assert.Throws<NotSupportedException>(() => BpfObject.Load(bytes));
        Assert.Contains("'xdp': program 'drop' is static", refused.Message);
        Assert.Contains(
            "'drop' is static", Assert.Throws<NotSupportedException>(() => BpfLinker.Link(ElfReader.Read(bytes), new Dictionary<string, int>())).Message);
    }

    [Fact]
    public void Global_programs_and_static_subprograms_are_linked()
    {
        var elf = new CraftedObject();
        var program = elf.Code("xdp", new BpfInsn(0x85, 0, (Reg)Asm.PseudoCall, 0, -1), Asm.Exit());
        elf.Define("drop", program, 0, 16);
        var text = elf.Code(".text", Asm.MovImm(Reg.R0, 2), Asm.Exit());
        elf.Define("verdict", text, 0, 16, ElfSymbolType.Func, ElfSymbolBinding.Local);
        elf.Relocate(program, 0, elf.SectionSymbol(text), BpfRelocationType.Bpf64_32);

        var linked = Assert.Single(BpfLinker.Link(ElfReader.Read(elf.Build()), new Dictionary<string, int>()));

        Assert.Equal(("drop", 4), (linked.Name, linked.Insns.Length));
    }
}
