using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Nbpf.SourceGen;
using Xunit;

namespace Nbpf.Compiler.Tests;

using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;
using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

/// <summary>
/// The skeleton generator run over a compilation: a host struct is used for the object's struct only when it lies in memory as that one does. The host's struct is
/// declared in the compilation, or read from an assembly it references, where <c>StructLayout</c> is not an attribute.
/// </summary>
public sealed class SkeletonHostStructTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("nbpf-skeleton-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private sealed class ObjectText(string path) : AdditionalText
    {
        public override string Path => path;
        public override SourceText? GetText(CancellationToken cancellationToken = default) => null;
    }

    private static readonly MetadataReference[] Framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
        .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal))
        .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();

    private static CSharpCompilation Compile(string assembly, string source, params MetadataReference[] references) => CSharpCompilation.Create(assembly,
        [CSharpSyntaxTree.ParseText(source)], [.. Framework, .. references], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

    private (string Text, IReadOnlyList<Diagnostic> Diagnostics) Generate(CSharpCompilation compilation, params string[] fixtures)
    {
        var objects = fixtures.Select(fixture =>
        {
            var path = Path.Combine(_directory, fixture + ".bpf.o");
            File.WriteAllBytes(path, ObjectWriterTests.WriteObject(fixture));
            return (AdditionalText)new ObjectText(path);
        }).ToList();
        var result = CSharpGeneratorDriver.Create([new SkeletonGenerator().AsSourceGenerator()], objects).RunGenerators(compilation).GetRunResult();
        return (string.Concat(result.GeneratedTrees.Select(t => t.ToString())), result.Diagnostics);
    }

    /// <summary>The object's <c>FlowKey</c> is two <c>uint</c>s, <c>Source</c> then <c>Destination</c>; its <c>OddFields</c> is packed.</summary>
    private (string Text, IReadOnlyList<Diagnostic> Diagnostics) WithHost(string declaration, bool referenced, string fixture = "FlowCounts")
    {
        var source = "using System.Runtime.InteropServices;\nnamespace Shared;\n" + declaration;
        if (!referenced)
            return Generate(Compile("Host", source), fixture);

        var library = new MemoryStream();
        var emitted = Compile("Library", source).Emit(library);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        return Generate(Compile("Host", "", MetadataReference.CreateFromImage(library.ToArray())), fixture);
    }

    [Theory]
    [InlineData("public struct FlowKey { public ulong Source; public uint Destination; }", "field 'Source' is 8 bytes at offset 0 in the host and 4 bytes at offset 0 in the object")]
    [InlineData("public struct FlowKey { public uint Destination; public uint Source; }", "field 'Source' is 4 bytes at offset 4 in the host and 4 bytes at offset 0 in the object")]
    [InlineData("public struct FlowKey { public uint Source; public uint Destination; public uint Extra; }", "it is 12 bytes in the host and 8 in the object")]
    [InlineData("public struct FlowKey { public float Source; public uint Destination; }", "field 'Source' is a floating-point number in the host")]
    [InlineData("[StructLayout(LayoutKind.Auto)] public struct FlowKey { public uint Source; public uint Destination; }", "LayoutKind.Auto")]
    [InlineData("public struct FlowKey { public uint Source; public uint Destination; public string Name; }", "field 'Name': 'string' is not a value type")]
    public void A_host_struct_laid_out_differently_is_an_error_and_is_not_used(string declaration, string difference)
    {
        foreach (var referenced in new[] { false, true })
        {
            var (text, diagnostics) = WithHost(declaration, referenced);

            var error = Assert.Single(diagnostics);
            Assert.Equal(("NBPFGEN002", DiagnosticSeverity.Error), (error.Id, error.Severity));
            Assert.Contains("'Shared.FlowKey'", error.GetMessage());
            Assert.Contains(difference, error.GetMessage());
            Assert.Equal(!referenced, error.Location.IsInSource);
            Assert.DoesNotContain("global::Shared.FlowKey", text);
            Assert.Contains("public struct FlowKey", text);
        }
    }

    [Theory]
    [InlineData("FlowCounts", "public struct FlowKey { public uint Source; public uint Destination; }")]
    [InlineData("FlowCounts", "[StructLayout(LayoutKind.Explicit)] public struct FlowKey { [FieldOffset(4)] public uint Destination; [FieldOffset(0)] public uint Source; }")]
    [InlineData("FailedReads", "[StructLayout(LayoutKind.Sequential, Pack = 1)] public struct OddFields { public byte A; public ushort B; public uint C; public ulong D; }")]
    public void A_host_struct_laid_out_as_the_objects_is_used(string fixture, string declaration)
    {
        foreach (var referenced in new[] { false, true })
        {
            var (text, diagnostics) = WithHost(declaration, referenced, fixture);

            Assert.Empty(diagnostics);
            Assert.Contains("global::Shared.", text);
        }
    }

    [Fact]
    public void A_struct_without_the_objects_packing_is_an_error()
    {
        var (_, diagnostics) = WithHost("public struct OddFields { public byte A; public ushort B; public uint C; public ulong D; }", referenced: false, "FailedReads");

        Assert.Contains("field 'B' is 2 bytes at offset 2 in the host and 2 bytes at offset 1 in the object", Assert.Single(diagnostics).GetMessage());
    }

    [Fact]
    public void A_struct_that_matches_is_taken_over_one_of_the_same_name_that_does_not()
    {
        var (text, diagnostics) = WithHost(
            "public static class Other { public struct FlowKey { public ulong Source; public ulong Destination; } } public struct FlowKey { public uint Source; public uint Destination; }",
            referenced: false);

        Assert.Empty(diagnostics);
        Assert.Contains("global::Shared.FlowKey", text);
    }

    /// <summary>A struct the program and the host share is one declaration, so none of the compiler's own objects may be refused its types.</summary>
    [Fact]
    public void The_structs_the_fixtures_were_compiled_from_are_all_accepted()
    {
        var fixtures = typeof(Fixtures.XdpDrop).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<Nbpf.Kernel.BpfObjectAttribute>() is not null && t.Name != "BadMapFlags")
            .Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();
        var references = new[] { IlCorpus.FixturesPath, IlCorpus.KernelPath, typeof(Nbpf.Kernel.Structs.Iphdr).Assembly.Location, typeof(Nbpf.Kernel.Structs.Ipv6hdr).Assembly.Location }
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();

        var (text, diagnostics) = Generate(Compile("Host", "", references), fixtures);

        Assert.Empty(diagnostics);
        foreach (var shared in new[] { "Compiler.Fixtures.FlowKey", "Compiler.Fixtures.ParsedPacket", "Compiler.Fixtures.Containers", "Compiler.Fixtures.TimerState", "Kernel.Structs.Iphdr", "Kernel.Structs.Ipv6hdr" })
            Assert.Contains($"global::Nbpf.{shared}", text);
    }
}
