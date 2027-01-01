using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Nbpf.Compiler;
using Nbpf.Compiler.Helpers;
using Nbpf.Live;

namespace Nbpf.Analyzers;

using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;
using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

/// <summary>
/// In an editor, the compiler's diagnostics for the <c>[BpfObject]</c> classes of a project as its source is now, with the codes, severities and texts a build
/// gives them. It runs the compiler itself over the project (<see cref="LiveCompiler"/>), with the project's own <c>Nbpf…</c> properties. A build does not run
/// it: <c>Nbpf.Compiler.targets</c> removes it, and the compiler reports.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProgramAnalyzer : DiagnosticAnalyzer
{
    // One rule for each of the compiler's codes. They are not configurable: what a build reports cannot be turned down, so what the editor shows cannot either.
    private static readonly Dictionary<string, DiagnosticDescriptor> Rules = typeof(DiagnosticCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!).ToDictionary(code => code, code => new DiagnosticDescriptor(
            code, "nBPF compiler", "{0}", "Nbpf", DiagnosticSeverity.Error, isEnabledByDefault: true, customTags: WellKnownDiagnosticTags.NotConfigurable));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Rules.Values.ToImmutableArray();

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var properties = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        string Property(string name) => properties.TryGetValue("build_property." + name, out var value) ? value.Trim() : "";
        bool Off(string name) => Property(name).Equals("false", StringComparison.OrdinalIgnoreCase);

        // _NbpfRequested is NbpfEnabled as the project set it: an editor's build of its own turns NbpfEnabled off.
        if (context.Compilation is not CSharpCompilation compilation || Off("_NbpfRequested") || !ObjectSource.Classes(compilation).Concat(ObjectSource.Strays(compilation)).Any())
            return;

        var options = new CompilerOptions
        {
            CheckLoopBounds = !Off("NbpfCheckLoopBounds"), CheckHelpers = !Off("NbpfCheckHelpers"), CheckPacketBounds = !Off("NbpfCheckPacketBounds"),
        };
        if (KernelVersion.TryParse(Property("NbpfTargetKernel"), out var target))
            options = options with { TargetKernel = target };

        // Compiled when the first file is asked about, and once for the compilation. A cancelled one is not kept: the next file asked about compiles.
        var gate = new object();
        LiveBuild? build = null;
        var built = false;
        context.RegisterSemanticModelAction(model =>
        {
            lock (gate)
            {
                if (!built)
                {
                    build = LiveCompiler.Build(compilation, options, model.CancellationToken);
                    built = true;
                }
            }

            if (build is { Errors.IsEmpty: true })
                Report(compilation, build, model);
        });
    }

    // An analysis of one file reports what is in that file; what is in none of the project's is reported with the file of the first program.
    private static void Report(CSharpCompilation compilation, LiveBuild build, SemanticModelAnalysisContext context)
    {
        var tree = context.SemanticModel.SyntaxTree;
        var program = ObjectSource.Classes(compilation).Concat(ObjectSource.Strays(compilation)).First().Locations.First(l => l.IsInSource);
        foreach (var diagnostic in build.Diagnostics)
        {
            var location = LiveCompiler.Locate(compilation, diagnostic);
            if (location == Location.None)
                location = diagnostic.Location is { } at
                    ? Location.Create(at.File, default, new LinePositionSpan(new(at.Line - 1, Math.Max(at.Column - 1, 0)), new(at.Line - 1, Math.Max(at.Column - 1, 0))))
                    : program;
            if ((location.SourceTree ?? program.SourceTree) != tree)
                continue;

            var severity = diagnostic.Severity == Compiler.DiagnosticSeverity.Error ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
            context.ReportDiagnostic(Diagnostic.Create(Rules[diagnostic.Code], location, severity, additionalLocations: null, properties: null, diagnostic.Message));
        }
    }
}
