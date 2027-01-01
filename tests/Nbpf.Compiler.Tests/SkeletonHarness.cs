using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Nbpf.SourceGen;

namespace Nbpf.Compiler.Tests;

using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;

/// <summary>The skeleton generator run over a compilation as a build runs it, with each object's base64 text as an additional file.</summary>
internal static class SkeletonHarness
{
    /// <summary>What the generator wrote and said, and the compilation with what it wrote.</summary>
    internal sealed record Run(string Text, IReadOnlyList<Diagnostic> Diagnostics, Compilation Compilation);

    /// <summary>An additional file: nothing is on disk, since the generator reads the text the compiler hands it and no file.</summary>
    internal sealed class File(string path, string content) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(content);
    }

    /// <summary>An object as the build hands it over, from the project <paramref name="assembly"/>.</summary>
    internal static File Object(string name, byte[] bytes, string assembly = "Programs") => new($"/obj/nbpf/{assembly}/{name}.bpf.o.base64", Convert.ToBase64String(bytes));

    private sealed class Options(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
    }

    /// <summary>What the targets make the compiler see: the project's root namespace, and the project each object is from (its folder here).</summary>
    internal sealed class Configuration(string rootNamespace, Dictionary<string, string>? properties = null) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(new(properties ?? []) { ["build_property.RootNamespace"] = rootNamespace });
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText text) => new Options(new()
        {
            ["build_metadata.AdditionalFiles.NbpfAssembly"] = text.Path.Split('/') is [.., var assembly, _] ? assembly : "",
        });
    }

    /// <summary>A driver with the generator and these additional files.</summary>
    internal static GeneratorDriver Driver(IEnumerable<AdditionalText> files, CSharpCompilation compilation, string rootNamespace = "App", bool trackSteps = false,
        Dictionary<string, string>? properties = null) =>
        CSharpGeneratorDriver.Create([new SkeletonGenerator().AsSourceGenerator()], files, (CSharpParseOptions?)compilation.SyntaxTrees.FirstOrDefault()?.Options,
            new Configuration(rootNamespace, properties), new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: trackSteps));

    /// <summary>What the driver wrote compiles in the project it wrote it for.</summary>
    internal static void AssertGeneratedCompiles(GeneratorDriver driver, CSharpCompilation compilation) => SkeletonCompile.AssertCompiles(compilation.AddSyntaxTrees(
        driver.GetRunResult().GeneratedTrees.Select(tree => CSharpSyntaxTree.ParseText(tree.ToString(), (CSharpParseOptions?)compilation.SyntaxTrees.FirstOrDefault()?.Options))));

    internal static Run Generate(CSharpCompilation compilation, params AdditionalText[] files)
    {
        var driver = Driver(files, compilation).RunGeneratorsAndUpdateCompilation(compilation, out var updated, out _);
        var result = driver.GetRunResult();
        return new Run(string.Concat(result.GeneratedTrees.Select(t => t.ToString())), result.Diagnostics, updated);
    }

    internal static Run Generate(CSharpCompilation compilation, params string[] fixtures) =>
        Generate(compilation, fixtures.Select(fixture => (AdditionalText)Object(fixture, ObjectWriterTests.WriteObject(fixture))).ToArray());

    internal static Run Generate(CSharpCompilation compilation, params (string Name, byte[] Bytes)[] built) =>
        Generate(compilation, built.Select(o => (AdditionalText)Object(o.Name, o.Bytes)).ToArray());
}
