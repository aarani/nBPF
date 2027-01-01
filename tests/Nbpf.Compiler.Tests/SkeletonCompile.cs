using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Btf;
using Xunit;

namespace Nbpf.Compiler.Tests;

using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;
using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

/// <summary>What the skeleton tests compile generated code with.</summary>
internal static class SkeletonCompile
{
    /// <summary>The framework alone: no test assembly is in it, whose structs a host lookup would find.</summary>
    internal static readonly MetadataReference[] Framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
        .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal))
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToArray();

    /// <summary>The loader and what its public types name, which a generated class is written against.</summary>
    internal static readonly MetadataReference[] Loader = new[] { typeof(Nbpf.Core.BpfProgram), typeof(Nbpf.Btf.IBtfType), typeof(Nbpf.Elf.ElfFormatException) }
        .Select(type => (MetadataReference)MetadataReference.CreateFromFile(type.Assembly.Location)).ToArray();

    internal static CSharpCompilation Compilation(string assembly, string source, params MetadataReference[] references) => CSharpCompilation.Create(assembly,
        [CSharpSyntaxTree.ParseText(source)], [.. Framework, .. references], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

    internal static IReadOnlyList<Diagnostic> Errors(Microsoft.CodeAnalysis.Compilation compilation) =>
        compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    internal static void AssertCompiles(Microsoft.CodeAnalysis.Compilation compilation) => Assert.Empty(Errors(compilation).Select(d => d.ToString()));

    internal static void AssertCompiles(params string[] generated)
    {
        var compilation = Compilation("Skeleton", "", Loader).RemoveAllSyntaxTrees().AddSyntaxTrees(generated.Select(text => CSharpSyntaxTree.ParseText(text)));
        AssertCompiles(compilation);
    }
}

/// <summary>A struct of BTF made by a test, for names and shapes no fixture has.</summary>
internal sealed record SyntheticStruct(string Name, int SizeBytes, IReadOnlyList<BtfMember> Members) : IBtfStruct
{
    public int Id => 0;
    public BtfKind Kind => BtfKind.Struct;

    /// <summary>A struct of 4-byte members, one after another.</summary>
    internal static SyntheticStruct Of(string name, params (string Name, IBtfType Type)[] members) =>
        new(name, Math.Max(8, members.Length * 4), members.Select((m, i) => new BtfMember(m.Name, m.Type, (uint)i * 32, 0)).ToList());
}
