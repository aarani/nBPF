using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The public pipeline (<see cref="BpfCompiler"/>), and what a diagnostic tells an editor about where it belongs.</summary>
public class BpfCompilerTests
{
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    private const string Negative = "Nbpf.Compiler.NegativeFixtures.";

    private static (ObjectCompilation Result, DiagnosticBag Diagnostics, int IrFunctions) Compile(string path, string name, CompileStage through = CompileStage.Object,
        Action<Backend.CompiledModule>? onCode = null)
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(Frontend.ObjectModelReader.Read(set.Open(path), diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var functions = -1;
        var result = BpfCompiler.Compile(model, diagnostics, through: through, onIr: module => functions = module.Functions.Count, onCode: onCode);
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

    [Theory]
    [InlineData(CompileStage.Code)]
    [InlineData(CompileStage.Object)]
    public void An_object_the_backend_refuses_a_function_of_has_no_code_and_the_rest_is_handed_out_apart(CompileStage through)
    {
        string[] lowered = [];
        var (result, diagnostics, functions) = Compile(NegativePath, "BackendLimits", through, code => lowered = [.. code.Functions.Select(f => f.Name)]);

        Assert.Equal(DiagnosticCodes.SignedDivision, Assert.Single(diagnostics).Code);
        Assert.Equal(2, functions);
        Assert.Null(result.Code);
        Assert.Null(result.ObjectFile);
        Assert.Equal(["BackendLimits.UnsignedDivisionIsFine"], lowered);
    }

    [Fact]
    public void Asm_lists_what_the_backend_could_lower_beside_its_error()
    {
        var (output, error) = (new StringWriter(), new StringWriter());

        Assert.Equal(1, Cli.Run(["asm", NegativePath, "--type", "BackendLimits"], output, error));

        Assert.Contains("NBPF4001", error.ToString());
        Assert.Contains("BackendLimits.UnsignedDivisionIsFine:", output.ToString());
        Assert.DoesNotContain("BackendLimits.SignedDivision:", output.ToString());
    }

    [Fact]
    public void A_constant_of_a_struct_ops_class_that_has_no_member_to_set_is_named()
    {
        var (_, diagnostics, _) = Compile(NegativePath, "StructOpsConstants");

        const string type = Negative + "StructOpsConstants+Members";
        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticCodes.Signature, (SourceLocation?)null), (d.Code, d.Location)));
        Assert.Equal(type + ".Nmae", diagnostics.Single(d => d.Message.Contains("has no member of that name", StringComparison.Ordinal)).Member);
        Assert.Equal(type + ".flags", diagnostics.Single(d => d.Message.Contains("twice", StringComparison.Ordinal)).Member);
    }

    [Fact]
    public void A_map_no_field_declares_is_reported_at_the_statement_that_uses_it()
    {
        var (_, diagnostics, _) = Compile(NegativePath, "InnerMapMisuse");

        var error = Assert.Single(diagnostics);
        Assert.Contains("map 'inner map' has keys of type", error.Message);
        Assert.NotNull(error.Location);
        Assert.Null(error.Member);
    }

    [Fact]
    public void Every_class_that_would_be_written_to_one_file_is_named_by_an_error_of_its_own()
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var models = Frontend.ObjectModelReader.Read(set.Open(NegativePath), diagnostics, t => t.FullName.Contains(".SameNames.", StringComparison.Ordinal));

        BpfCompiler.CheckObjectNames(models, diagnostics);

        Assert.All(diagnostics, d => Assert.Equal(DiagnosticCodes.DuplicateObjectName, d.Code));
        Assert.Equal([Negative + "SameNames.One.Twin", Negative + "SameNames.Two.TWIN"], diagnostics.Select(d => d.Member).Order(StringComparer.Ordinal));
        Assert.Contains("as '" + Negative + "SameNames.Two.TWIN', Twin.bpf.o", diagnostics.Single(d => d.Member!.EndsWith(".Twin", StringComparison.Ordinal)).Message);
    }

    [Theory]
    [InlineData("ProgramNamedAsKfunc", "ProgramNamedAsKfunc.bpf_rcu_read_lock")]
    [InlineData("StructOpsProgramNamedAsKfunc", "StructOpsProgramNamedAsKfunc+tcp_reno.ssthresh")]
    public void A_program_with_a_kernel_functions_name_is_named_by_its_method(string name, string member)
    {
        var (result, diagnostics, _) = Compile(NegativePath, name);

        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticCodes.AmbiguousName, Negative + member), (error.Code, error.Member));
        Assert.NotNull(result.Code);
        Assert.Null(result.ObjectFile);
    }
}
