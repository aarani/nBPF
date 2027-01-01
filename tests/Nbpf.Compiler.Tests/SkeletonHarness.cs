using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Nbpf.SourceGen;

namespace Nbpf.Compiler.Tests;

using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;

/// <summary>The skeleton generator run over a compilation as a build runs it, with the objects as its additional files.</summary>
internal sealed class SkeletonHarness : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("nbpf-skeleton-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private sealed class ObjectText(string path) : AdditionalText
    {
        public override string Path => path;
        public override SourceText? GetText(CancellationToken cancellationToken = default) => null;
    }

    /// <summary>What the generator wrote and said, and the compilation with what it wrote.</summary>
    internal sealed record Run(string Text, IReadOnlyList<Diagnostic> Diagnostics, Compilation Compilation);

    private AdditionalText Object(string name, byte[] bytes)
    {
        var path = Path.Combine(_directory, name + ".bpf.o");
        File.WriteAllBytes(path, bytes);
        return new ObjectText(path);
    }

    internal Run Generate(CSharpCompilation compilation, params string[] fixtures) =>
        Generate(compilation, fixtures.Select(fixture => (fixture, ObjectWriterTests.WriteObject(fixture))).ToArray());

    internal Run Generate(CSharpCompilation compilation, params (string Name, byte[] Bytes)[] built)
    {
        var objects = built.Select(o => Object(o.Name, o.Bytes)).ToList();
        var driver = CSharpGeneratorDriver.Create([new SkeletonGenerator().AsSourceGenerator()], objects, (CSharpParseOptions?)compilation.SyntaxTrees.FirstOrDefault()?.Options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var updated, out _);
        var result = driver.GetRunResult();
        return new Run(string.Concat(result.GeneratedTrees.Select(t => t.ToString())), result.Diagnostics, updated);
    }
}
