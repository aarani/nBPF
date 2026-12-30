using System.Text.RegularExpressions;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Every diagnostic has a negative fixture that raises it: every class of <c>Nbpf.Compiler.NegativeFixtures</c> is compiled as far as it goes, and the codes
/// that come out have to be all the codes there are. A new <see cref="DiagnosticCodes"/> constant fails here until a fixture raises it. The few that no C#
/// program can raise from a fixture are listed with the test that does.
/// </summary>
public partial class DiagnosticCoverageTests
{
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    /// <summary>The codes a negative fixture cannot raise, each with the test file that raises it instead.</summary>
    private static readonly Dictionary<string, string> RaisedElsewhere = new()
    {
        [nameof(DiagnosticCodes.UnoptimizedAssembly)] = "BuildIntegrationTests.cs", // only a Debug build of a whole project has it
        [nameof(DiagnosticCodes.UnknownHelper)] = "DiagnosticsTests.cs", // every stub of the surface is in the table: the IR is built by hand
        [nameof(DiagnosticCodes.BackendLimit)] = "DiagnosticsTests.cs", // the checker refuses first what the backend cannot lower: built by hand too
        // The kernel's own refusals, translated from the verifier's log: they are not raised by compiling.
        [nameof(DiagnosticCodes.VerifierRefused)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierHelper)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierLoop)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierLicense)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierStack)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierNull)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierReference)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierContext)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierUninitialized)] = "VerifierDiagnosticsTests.cs",
        [nameof(DiagnosticCodes.VerifierPacket)] = "VerifierDiagnosticsTests.cs",
    };

    /// <summary>What compiling each class of the negative fixtures reports, by the class's simple name; and under "", what is said of them all together.</summary>
    private static readonly Lazy<Dictionary<string, List<Diagnostic>>> Reported = new(() =>
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var result = new Dictionary<string, List<Diagnostic>>();
        foreach (var type in assembly.Types.Where(t => !t.FullName.Contains('+')
                     && t.CustomAttributes.Any(a => a.TypeName is "Nbpf.Kernel.BpfObjectAttribute" or "Nbpf.Kernel.StructOpsAttribute")))
        {
            var diagnostics = new DiagnosticBag();
            foreach (var model in ObjectModelReader.Read(assembly, diagnostics, t => t == type))
            {
                // HelperUse's helpers are newer than the default target, and each is refused for another reason than that.
                var options = model.Name.EndsWith(".HelperUse", StringComparison.Ordinal) ? new CompilerOptions { TargetKernel = new KernelVersion(6, 8) } : CompilerOptions.Default;
                var module = new IlToIr(model, diagnostics, options).BuildModule();
                if (diagnostics.HasErrors)
                    continue;
                var compiled = BackendCompiler.Compile(module, diagnostics);
                if (!diagnostics.HasErrors)
                    ObjectWriter.Write(compiled, model, diagnostics);
            }

            result.Add(type.FullName[(type.FullName.LastIndexOf('.') + 1)..], [.. diagnostics]);
        }

        var all = new DiagnosticBag();
        BpfCompiler.CheckObjectNames(ObjectModelReader.Read(assembly, new DiagnosticBag()), all);
        result.Add("", [.. all]);
        return result;
    });

    [Fact]
    public void Every_diagnostic_has_a_negative_fixture_that_raises_it()
    {
        var codes = typeof(DiagnosticCodes).GetFields().Where(f => f.IsLiteral).ToDictionary(f => f.Name, f => (string)f.GetRawConstantValue()!);
        var raised = Reported.Value.Values.SelectMany(d => d).Select(d => d.Code).ToHashSet();
        Assert.True(codes.Count >= 40);

        var missing = codes.Where(c => !raised.Contains(c.Value) && !RaisedElsewhere.ContainsKey(c.Key)).Select(c => $"{c.Value} ({c.Key})").Order().ToList();
        Assert.True(missing.Count == 0, $"no negative fixture raises {string.Join(", ", missing)}: add one to Nbpf.Compiler.NegativeFixtures");

        // An exception that is no longer one is removed, and each is raised where it says.
        Assert.Empty(RaisedElsewhere.Keys.Where(name => raised.Contains(codes[name])));
        var tests = Path.GetDirectoryName(SourceFile())!;
        Assert.All(RaisedElsewhere, pair =>
        {
            var source = File.ReadAllText(Path.Combine(tests, pair.Value));
            Assert.True(source.Contains($"DiagnosticCodes.{pair.Key}", StringComparison.Ordinal) || source.Contains(codes[pair.Key], StringComparison.Ordinal),
                $"{pair.Value} does not raise {codes[pair.Key]} ({pair.Key})");
        });
    }

    // ------------------------------------------------------------ the edge cases

    [GeneratedRegex(@"// error (NBPF\d+(?: NBPF\d+)*)")]
    private static partial Regex Marker();

    private static List<Diagnostic> Edges => Reported.Value.Where(r => r.Key.StartsWith("Edge", StringComparison.Ordinal) || r.Key == "StrayStructOps")
        .SelectMany(r => r.Value).ToList();

    [Fact]
    public void Each_edge_case_is_reported_at_exactly_its_marked_line()
    {
        var located = Edges.Where(d => d.Location is not null).ToList();
        var file = located[0].Location!.Value.File;
        var expected = File.ReadAllLines(file)
            .SelectMany((text, i) => Marker().Match(text) is { Success: true } marker ? marker.Groups[1].Value.Split(' ').Select(code => (Line: i + 1, Code: code)) : [])
            .Order()
            .ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, located.Select(d => (Line: d.Location!.Value.Line, d.Code)).Order().ToList());
        Assert.All(located, d => Assert.EndsWith("EdgeCases.cs", d.Location!.Value.File));
    }

    [Fact]
    public void Each_edge_case_with_no_line_names_what_it_is_about()
    {
        (string Code, string Words)[] expected =
        [
            (DiagnosticCodes.UnsupportedGlobal, "notAPerCpuPointer' is [Ksym] and has type 'int'"),
            (DiagnosticCodes.UnsupportedType, "map 'Nbpf.Compiler.NegativeFixtures.EdgeDeclarations.noLayoutKey' has keys of type 'System.Decimal'"),
            (DiagnosticCodes.UnsupportedType, "map 'Nbpf.Compiler.NegativeFixtures.EdgeTypes.typed' has values of type"),
            (DiagnosticCodes.Signature, "StrayStructOps' is marked [StructOps] and is not nested in a [BpfObject] class"),
            (DiagnosticCodes.UnsupportedType, "the kernel BTF the compiler knows has no 'struct no_such_structure'"),
            (DiagnosticCodes.StaticState, "'Members.Field' is a field"),
            (DiagnosticCodes.DisallowedCall, "'NoBody' has no body to compile"),
        ];
        var locationless = Edges.Where(d => d.Location is null).ToList();

        Assert.Equal(expected.Length, locationless.Count);
        Assert.All(expected, e => Assert.Single(locationless, d => d.Code == e.Code && d.Message.Contains(e.Words, StringComparison.Ordinal)));
        // An editor finds them by name.
        Assert.All(locationless, d => Assert.NotNull(d.Member));
    }

    private static string SourceFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
