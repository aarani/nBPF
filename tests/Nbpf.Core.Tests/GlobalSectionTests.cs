using Nbpf.Btf;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>Global data beyond .rodata, .data and .bss: the clang object of tests/Nbpf.Elf.Tests/Fixtures/global-sections.bpf.c.</summary>
public class GlobalSectionTests
{
    private static readonly byte[] Bytes =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "global-sections.bpf.o"));

    private static IElfObject Elf => ElfReader.Read(Bytes);

    private static IBtfTypeGraph Btf => BtfReader.Read(BtfDatasecFixup.Apply(Elf.FindSection(".BTF")!.Data, Elf));

    private static readonly string[] Sections =
        [".rodata", ".rodata.custom", ".rodata.str1.1", ".data.custom", ".bss.per-run_totals"];

    [Theory]
    [InlineData(".rodata.cst8", "ReadOnly")]
    [InlineData(".data.rel.ro.local", "ReadOnly")]
    [InlineData(".data.foo", "Data")]
    [InlineData(".bss.baz", "Bss")]
    [InlineData(".rodatax", null)]
    [InlineData(".rel.data", null)]
    [InlineData(".maps", null)]
    [InlineData(".kconfig", null)]
    [InlineData(".BTF", null)]
    public void Sections_are_classified_by_name(string name, string? kind) =>
        Assert.Equal(kind, GlobalDataSections.Classify(name)?.ToString());

    [Fact]
    public void Every_global_data_section_is_a_map_and_read_only_ones_are_frozen()
    {
        var specs = BpfMapPlanner.Plan(Elf, Btf);

        Assert.Equal(Sections, specs.Select(s => s.Name));
        Assert.All(specs, s =>
        {
            var readOnly = s.Name.StartsWith(".rodata", StringComparison.Ordinal);
            Assert.Equal((BpfMapType.Array, 1u, readOnly), (s.Type, s.MaxEntries, s.Freeze));
            Assert.Equal(readOnly ? BpfMapCreateFlags.RdonlyProg : BpfMapCreateFlags.None, s.Flags);
        });
        // String literals have no variables, so no type.
        Assert.Equal(0u, specs.Single(s => s.Name == ".rodata.str1.1").BtfValueTypeId);
        Assert.NotEqual(0u, specs.Single(s => s.Name == ".data.custom").BtfValueTypeId);
        Assert.Null(specs.Single(s => s.Name == ".bss.per-run_totals").InitialValue);
    }

    [Fact]
    public void References_get_the_sections_map_and_the_offset_in_it()
    {
        var fds = Sections.Select((name, i) => (name, i)).ToDictionary(s => s.name, s => 100 + s.i);

        var insns = BpfLinker.Link(Elf, fds).Single().Insns;

        var loads = new List<(int Fd, int Offset)>();
        for (var i = 0; i < insns.Length; i++)
            if (insns[i].OpCode == Asm.LdImm64OpCode && (byte)insns[i].Src == Asm.PseudoMapValue)
                loads.Add((insns[i].Imm, insns[i + 1].Imm));
        // In the program's order; the two literals share a section, the format string 4 bytes into it.
        Assert.Equal(
            [(fds[".rodata.str1.1"], 4), (fds[".data.custom"], 0), (fds[".bss.per-run_totals"], 0),
             (fds[".rodata.str1.1"], 0), (fds[".rodata.custom"], 0), (fds[".rodata"], 0)],
            loads);
    }

    [Fact]
    public void Globals_in_sections_of_their_own_are_listed()
    {
        using var handle = new BpfMapHandle();
        var maps = BpfMapPlanner.Plan(Elf, Btf).ToDictionary(s => s.Name, s => new BpfObjectMap(s, handle)
        {
            Section = new GlobalSection(handle, (int)s.ValueSize, readOnly: s.Freeze, map: false),
        });

        var globals = BpfObject.GlobalsOf(Btf, maps);

        Assert.Equal(["limit", "plain", "step", "total"], globals.Keys.Order());
        Assert.Equal(".rodata.custom", globals["limit"].Section.Name);
        Assert.Equal(".data.custom", globals["step"].Section.Name);
        Assert.Equal(".bss.per-run_totals", globals["total"].Section.Name);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void The_program_reads_and_writes_every_section()
    {
        var packet = new byte[64];
        using var obj = BpfObject.Load(Bytes, new BpfLoadOptions { Constants = new Dictionary<string, long> { ["limit"] = 200, ["plain"] = 2 } });
        var program = obj.Programs["global_sections"];

        // 1000 * 'm' + limit + total + plain.
        Assert.Equal(109_000u + 200 + 7 + 2, program.TestRun(packet));
        Assert.Equal(7ul, obj.Global<ulong>("total").Value);

        var step = obj.Global<uint>("step");
        step.Value = 10;
        Assert.Equal(109_000u + 200 + 17 + 2, program.TestRun(packet));

        Assert.Equal(200u, obj.Global<uint>("limit").Value);
        Assert.Throws<BpfPermissionException>(() => obj.Maps[".rodata.custom"].AsTyped<uint, uint>().Update(0u, 1u));
    }
}
