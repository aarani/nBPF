using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// An assembly's objects compiled one at a time and put together (<see cref="BpfCompiler.CompileAll"/>), which is what the command line and the editor both
/// run, report what compiling them into one bag reports, in the same order.
/// </summary>
public class CompileAllTests
{
    private static string[] Shared(LoadedAssembly assembly)
    {
        var diagnostics = new DiagnosticBag();
        var models = ObjectModelReader.Read(assembly, diagnostics);
        BpfCompiler.CheckObjectNames(models, diagnostics);
        var files = models.Select(model => BpfCompiler.Compile(model, diagnostics).ObjectFile?.Length ?? 0).ToList();
        return [.. diagnostics.Select(d => d.ToString()), .. files.Select(length => length.ToString())];
    }

    private static string[] Isolated(LoadedAssembly assembly)
    {
        var diagnostics = new DiagnosticBag();
        var results = BpfCompiler.CompileAll(assembly, diagnostics);
        return [.. diagnostics.Select(d => d.ToString()), .. results.Select(r => (r.ObjectFile?.Length ?? 0).ToString())];
    }

    [Theory]
    [InlineData(typeof(Fixtures.XdpDrop))]
    [InlineData(typeof(NegativeFixtures.LoopUnbounded))]
    public void Objects_compiled_apart_report_what_objects_compiled_together_do(Type marker)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(marker.Assembly.Location);

        Assert.Equal(Shared(assembly), Isolated(assembly));
    }

    [Fact]
    public void An_assembly_in_memory_is_compiled_with_its_lines()
    {
        var path = typeof(NegativeFixtures.LoopUnbounded).Assembly.Location;
        using var files = new AssemblySet();
        using var memory = new AssemblySet();
        memory.AddSearchDirectory(Path.GetDirectoryName(path)!);

        var loaded = memory.Add(File.ReadAllBytes(path), File.ReadAllBytes(Path.ChangeExtension(path, ".pdb")));

        var expected = Isolated(files.Open(path));
        Assert.Contains(expected, line => line.Contains("LoopBounds.cs(", StringComparison.Ordinal));
        Assert.Equal(expected, Isolated(loaded));
    }
}
