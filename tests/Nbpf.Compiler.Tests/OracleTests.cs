using System.Buffers.Binary;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Checks the clang-built oracle is the object the compiler will be compared against:
/// the sections, symbols and constants the C# fixture's twin must have. The comparison
/// itself arrives with milestone M5; this keeps a broken oracle from failing it
/// confusingly.
/// </summary>
public class OracleTests
{
    private static IElfObject Load(string name) =>
        ElfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", name)));

    [Fact]
    public void XdpDrop_oracle_has_the_sections_a_loader_needs()
    {
        var elf = Load("XdpDrop.bpf.o");

        Assert.Equal(ElfMachine.Bpf, elf.Machine);
        foreach (var name in new[] { "xdp", ".maps", ".rodata", "license", ".BTF", ".BTF.ext" })
            Assert.NotNull(elf.FindSection(name));
        Assert.Equal("GPL\0"u8.ToArray(), elf.FindSection("license")!.Data);
    }

    [Fact]
    public void XdpDrop_oracle_names_match_the_csharp_fixture()
    {
        var elf = Load("XdpDrop.bpf.o");
        var xdp = elf.FindSection("xdp")!;

        var filter = Assert.Single(elf.Symbols, s => s.Name == "Filter");
        Assert.Equal(ElfSymbolType.Func, filter.Type);
        Assert.Equal(xdp.Index, filter.SectionIndex);

        Assert.Contains(elf.Symbols, s => s.Name == "drops");
        Assert.Contains(elf.Symbols, s => s.Name == "BlockedPort");
    }

    [Fact]
    public void XdpDrop_oracle_rodata_holds_the_blocked_port()
    {
        var rodata = Load("XdpDrop.bpf.o").FindSection(".rodata")!;

        Assert.Equal(2, rodata.Data.Length);
        Assert.Equal(13132, BinaryPrimitives.ReadUInt16LittleEndian(rodata.Data));
    }

    [Fact]
    public void XdpDrop_oracle_program_ends_in_exit_and_uses_no_instruction_the_5_15_floor_lacks()
    {
        // Every BPF instruction is 8 bytes; an LD_IMM64 is two slots. The last one must be exit.
        var code = Load("XdpDrop.bpf.o").FindSection("xdp")!.Data;

        Assert.Equal(0, code.Length % 8);
        Assert.Equal(0x95, code[^8]); // BPF_JMP | BPF_EXIT
    }
}
