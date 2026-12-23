using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The public pipeline (<see cref="BpfCompiler"/>), and what a diagnostic tells an editor about where it belongs.</summary>
public class BpfCompilerTests
{
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    private static (ObjectCompilation Result, DiagnosticBag Diagnostics, int IrFunctions) Compile(string path, string name, CompileStage through = CompileStage.Object)
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(Frontend.ObjectModelReader.Read(set.Open(path), diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var functions = -1;
        var result = BpfCompiler.Compile(model, diagnostics, through: through, onIr: module => functions = module.Functions.Count);
        return (result, diagnostics, functions);
    }

    [Theory]
    [InlineData(CompileStage.Ir, false, false)]
    [InlineData(CompileStage.Code, true, false)]
    [InlineData(CompileStage.Object, true, true)]
    public void Each_stage_produces_what_it_and_the_stages_before_it_make(CompileStage through, bool code, bool objectFile)
    {
        var (result, diagnostics, functions) = Compile(IlCorpus.FixturesPath, "XdpDrop", through);

        Assert.Empty(diagnostics);
        Assert.Equal(1, functions);
        Assert.Equal(code, result.Code is not null);
        Assert.Equal(objectFile, result.ObjectFile is not null);
    }

    [Fact]
    public void An_object_with_errors_hands_out_its_IR_and_nothing_after_it()
    {
        var (result, diagnostics, functions) = Compile(NegativePath, "NullChecks");

        Assert.True(diagnostics.HasErrors);
        Assert.True(functions > 0);
        Assert.Null(result.Code);
        Assert.Null(result.ObjectFile);
    }

    [Fact]
    public void A_diagnostic_on_a_statement_says_where_the_statement_ends()
    {
        var (_, diagnostics, _) = Compile(NegativePath, "NullChecks");

        Assert.All(diagnostics, d =>
        {
            var at = d.Location!.Value;
            Assert.True(at.EndLine > at.Line || (at.EndLine == at.Line && at.EndColumn > at.Column), d.ToString());
            Assert.Null(d.Member);
        });
    }

    [Fact]
    public void A_diagnostic_on_a_declaration_names_what_it_is_about()
    {
        var (_, diagnostics, _) = Compile(NegativePath, "BadDeclarations");

        var unplaced = diagnostics.Where(d => d.Location is null).ToList();
        Assert.Equal(3, unplaced.Count);
        const string type = "Nbpf.Compiler.NegativeFixtures.BadDeclarations";
        Assert.Equal(type + ".noSize", unplaced.Single(d => d.Code == DiagnosticCodes.MapNeedsMaxEntries).Member);
        Assert.Equal(type + ".Count", unplaced.Single(d => d.Code == DiagnosticCodes.StaticProperty).Member);
        Assert.StartsWith(type + ".", unplaced.Single(d => d.Code == DiagnosticCodes.UnsupportedGlobal).Member);
    }
}
