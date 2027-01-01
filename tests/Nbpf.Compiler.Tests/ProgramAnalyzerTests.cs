using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Nbpf.Analyzers;
using Xunit;

namespace Nbpf.Compiler.Tests;

using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;
using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

/// <summary>
/// The analyzer an editor runs (<see cref="ProgramAnalyzer"/>), run as Roslyn runs one: it reports what the build of the same program reports, and takes the
/// project's <c>Nbpf…</c> properties as the build does.
/// </summary>
[Collection(LiveCompilation.Name)]
public class ProgramAnalyzerTests
{
    private static async Task<ImmutableArray<Diagnostic>> Analyze(CSharpCompilation compilation, params (string Name, string Value)[] properties)
    {
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty,
            new SkeletonHarness.Configuration("App", properties.ToDictionary(p => "build_property." + p.Name, p => p.Value)));
        var diagnostics = await compilation.WithAnalyzers([new ProgramAnalyzer()], options).GetAnalyzerDiagnosticsAsync();
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
        return diagnostics;
    }

    private static string Text(Diagnostic diagnostic)
    {
        var at = diagnostic.Location.GetLineSpan();
        return $"{at.Path}({at.StartLinePosition.Line + 1},{at.StartLinePosition.Character + 1}): {(diagnostic.Severity == DiagnosticSeverity.Error ? "error" : "warning")} "
            + $"{diagnostic.Id}: {diagnostic.GetMessage()}";
    }

    [Fact]
    public async Task The_negative_fixtures_are_reported_as_their_build_reports_them()
    {
        var directory = Directory.CreateTempSubdirectory("nbpf-analyzer-").FullName;
        var error = new StringWriter();
        Cli.Run(["obj", typeof(NegativeFixtures.LoopUnbounded).Assembly.Location, "--out", directory], TextWriter.Null, error);
        Directory.Delete(directory, recursive: true);
        var built = error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).ToList();

        var diagnostics = await Analyze(SourceProject.Folder("tests/Nbpf.Compiler.NegativeFixtures"));

        // What a build reports of a declaration has no place in it, and the editor puts it at the declaration: compared without.
        var edited = diagnostics.Select(d => built.Contains(Text(d)) ? Text(d) : Text(d)[(Text(d).IndexOf("): ", StringComparison.Ordinal) + 3)..]);
        Assert.Equal(built.Order(StringComparer.Ordinal), edited.Order(StringComparer.Ordinal));
        Assert.All(diagnostics, d => Assert.True(d.Location.IsInSource, d.ToString()));
    }

    private const string Newer = """
        using Nbpf.Kernel;

        [BpfObject]
        public static class Newer
        {
            [MaxEntries(1)] static ArrayMap<uint, ulong> hits;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                var slot = hits.Lookup(0);
                slot.Value += 1;
                for (var i = 0UL; i < Bpf.KtimeGetNs(); i++) { }
                return XdpAction.Pass;
            }
        }
        """;

    private static CSharpCompilation Program(string assembly) => SourceProject.Of(assembly, [SourceProject.Tree("/p/Newer.cs", Newer)]);

    [Fact]
    public async Task The_projects_properties_change_what_is_checked_as_they_do_in_a_build()
    {
        Assert.Equal(["NBPF1001", "NBPF6001"], (await Analyze(Program("Checked"))).Select(d => d.Id).Order().ToArray());
        Assert.Equal(["NBPF1001"], (await Analyze(Program("Unbounded"), ("NbpfCheckLoopBounds", "False"))).Select(d => d.Id).ToArray());
        // The project turned the compiler off, which is not the same as an editor's build turning it off.
        Assert.Empty(await Analyze(Program("Off"), ("_NbpfRequested", "false")));
    }
}
