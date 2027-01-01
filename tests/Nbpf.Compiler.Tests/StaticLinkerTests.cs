using Nbpf.Btf;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What libbpf's static linker (<c>bpftool gen object</c>) asks of an object, checked of every fixture on any machine; eng/interop-bpftool.sh has the linker itself
/// link and load them. A global or weak symbol needs a variable or function of its name in the BTF, one that is not static, or the linker refuses the object; and a
/// name the compiler made up must not be global, or two of its objects could not be linked.
/// </summary>
public class StaticLinkerTests
{
    private static readonly Lazy<IReadOnlyList<(string Name, IElfObject Elf, IBtfTypeGraph Btf)>> Fixtures = new(() =>
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-link-" + Guid.NewGuid().ToString("N"));
        try
        {
            var error = new StringWriter();
            Assert.True(Cli.Run(["obj", IlCorpus.FixturesPath, "--out", directory], new StringWriter(), error) == 0, error.ToString());
            return Directory.GetFiles(directory, "*.bpf.o").Order(StringComparer.Ordinal).Select(path =>
            {
                var elf = ElfReader.Read(File.ReadAllBytes(path));
                return (Path.GetFileName(path)[..^".bpf.o".Length], elf, BtfReader.Read(elf.FindSection(".BTF")!.Data));
            }).ToList();
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    });

    private static IEnumerable<ElfSymbol> NonLocal(IElfObject elf) => elf.Symbols.Where(s => s.Name.Length > 0 && s.Binding != ElfSymbolBinding.Local);

    [Fact]
    public void Every_global_symbol_of_every_fixture_has_a_variable_or_function_in_the_BTF()
    {
        var missing = new List<string>();
        foreach (var (name, elf, btf) in Fixtures.Value)
        {
            var described = btf.Types
                .Select(t => t switch
                {
                    IBtfVar { Linkage: not BtfLinkage.Static } variable => variable.Name,
                    IBtfFunc { Linkage: not BtfLinkage.Static } function => function.Name,
                    _ => null,
                })
                .ToHashSet();
            missing.AddRange(NonLocal(elf).Where(s => !described.Contains(s.Name)).Select(s => $"{name}: {s.Name}"));
        }

        Assert.Empty(missing);
        Assert.True(Fixtures.Value.Count > 100);
    }

    [Fact]
    public void The_license_is_a_variable_of_a_data_section_of_its_name()
    {
        foreach (var (name, elf, btf) in Fixtures.Value)
        {
            var section = Assert.IsAssignableFrom<IBtfDatasec>(btf.Find("license", BtfKind.Datasec));
            var variable = Assert.Single(section.Variables);
            var symbol = Assert.Single(elf.Symbols, s => s.Name == variable.Variable.Name);
            Assert.True(symbol.Binding == ElfSymbolBinding.Global && symbol.SectionIndex == elf.FindSection("license")!.Index, name);
            Assert.Equal((0u, (uint)elf.FindSection("license")!.Data.Length), (variable.Offset, variable.Size));
            Assert.Equal(section.SizeBytes, variable.Size);
        }
    }

    [Fact]
    public void A_kernel_variable_has_the_type_the_pinned_kernel_gives_it_as_clang_writes_it()
    {
        // The linker compares this with another object's declaration of the variable, member by member.
        var btf = BtfReader.Read(ElfReader.Read(KernelHelperTests.NewerKernel("NewerKsyms")).FindSection(".BTF")!.Data);
        var variables = btf.Types.OfType<IBtfVar>().ToDictionary(v => v.Name);

        var queue = Assert.IsAssignableFrom<IBtfStruct>(variables["runqueues"].Type);
        Assert.Equal("rq", queue.Name);
        Assert.True(queue.Members.Count > 50, $"struct rq has {queue.Members.Count} members");
        Assert.Contains(queue.Members, m => m.Name == "cfs" && m.Type is IBtfStruct { Name: "cfs_rq", Members.Count: > 0 }); // held by value: in full
        var idle = Assert.Single(queue.Members, m => m.Name == "idle"); // struct task_struct *: what it points at is there by name alone
        Assert.IsAssignableFrom<IBtfStruct>(Assert.IsAssignableFrom<IBtfPtr>(idle.Type).Pointee);
        Assert.Empty(((IBtfStruct)((IBtfPtr)idle.Type).Pointee!).Members);
        Assert.IsAssignableFrom<IBtfInt>(variables["bpf_prog_active"].Type);
    }

    [Fact]
    public void A_string_literal_is_the_objects_own()
    {
        var literals = Fixtures.Value.SelectMany(f => f.Elf.Symbols.Where(s => s.Name.StartsWith("__str", StringComparison.Ordinal)).Select(s => (f.Btf, Symbol: s))).ToList();

        Assert.NotEmpty(literals);
        foreach (var (btf, symbol) in literals)
        {
            Assert.Equal(ElfSymbolBinding.Local, symbol.Binding);
            Assert.All(btf.Types.OfType<IBtfVar>().Where(v => v.Name == symbol.Name), v => Assert.Equal(BtfLinkage.Static, v.Linkage));
        }
    }

    [Fact]
    public void The_USDT_spec_map_is_weak_as_libbpfs_is_and_other_maps_are_not()
    {
        var maps = Fixtures.Value
            .SelectMany(f => f.Elf.FindSection(".maps") is { } section ? NonLocal(f.Elf).Where(s => s.SectionIndex == section.Index) : [])
            .ToList();

        Assert.Contains(maps, s => s.Name == "__bpf_usdt_specs");
        Assert.All(maps, s => Assert.Equal(s.Name == "__bpf_usdt_specs" ? ElfSymbolBinding.Weak : ElfSymbolBinding.Global, s.Binding));
    }
}
