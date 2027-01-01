using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Nbpf.Compiler.Tests;

/// <summary>A program project as an editor has it: a compilation of its source files, which is not built.</summary>
internal static class SourceProject
{
    /// <summary>What a program project references: the framework, the authoring surface and every package of the kernel types that is built.</summary>
    internal static readonly MetadataReference[] References = [.. SkeletonCompile.Framework,
        .. Directory.GetFiles(AppContext.BaseDirectory, "Nbpf.Kernel*.dll").Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];

    internal static SyntaxTree Tree(string path, string source) =>
        CSharpSyntaxTree.ParseText(SourceText.From(source, System.Text.Encoding.UTF8), CSharpParseOptions.Default.WithPreprocessorSymbols("TRACE", "DEBUG"), path);

    internal static CSharpCompilation Of(string assembly, IEnumerable<SyntaxTree> trees, params MetadataReference[] more) => CSharpCompilation.Create(assembly, trees,
        [.. References, .. more], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>The project of a folder of this repository, as its build compiles it: its sources and the usings the SDK writes for it.</summary>
    internal static CSharpCompilation Folder(string project, params MetadataReference[] more)
    {
        var directory = Path.Combine(Root, project);
        var assembly = Path.GetFileName(project);
        var usings = Directory.GetFiles(Path.Combine(directory, "obj"), assembly + ".GlobalUsings.g.cs", SearchOption.AllDirectories).First();
        return Of(assembly, Directory.GetFiles(directory, "*.cs").Order(StringComparer.Ordinal).Append(usings).Select(path => Tree(path, File.ReadAllText(path))), more);
    }

    internal static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent!;
        return directory.FullName;
    }
}
