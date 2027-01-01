using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Nbpf.Compiler.Tests;

using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

/// <summary>
/// The skeleton generator run over a compilation: a host struct is used for the object's struct only when it lies in memory as that one does. The host's struct is
/// declared in the compilation, or read from an assembly it references, where <c>StructLayout</c> is not an attribute.
/// </summary>
public sealed class SkeletonHostStructTests
{

    private static CSharpCompilation Compile(string assembly, string source, params MetadataReference[] references) =>
        SkeletonCompile.Compilation(assembly, source, references);

    private static CSharpCompilation Host(string source, params MetadataReference[] references) => Compile("Host", source, [.. SkeletonCompile.Loader, .. references]);

    private static MetadataReference Library(string assembly, string source)
    {
        var library = new MemoryStream();
        var emitted = Compile(assembly, source).Emit(library);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        return MetadataReference.CreateFromImage(library.ToArray());
    }

    private static string Shared(string declaration) => "using System.Runtime.InteropServices;\nnamespace Shared;\n" + declaration;

    /// <summary>The object's <c>FlowKey</c> is two <c>uint</c>s, <c>Source</c> then <c>Destination</c>; its <c>OddFields</c> is packed.</summary>
    private SkeletonHarness.Run WithHost(string declaration, bool referenced, string fixture = "FlowCounts") =>
        SkeletonHarness.Generate(referenced ? Host("", Library("Library", Shared(declaration))) : Host(Shared(declaration)), fixture);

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
            var run = WithHost(declaration, referenced);

            var error = Assert.Single(run.Diagnostics);
            Assert.Equal(("NBPFGEN002", DiagnosticSeverity.Error), (error.Id, error.Severity));
            Assert.Contains("'Shared.FlowKey'", error.GetMessage());
            Assert.Contains(difference, error.GetMessage());
            Assert.Equal(!referenced, error.Location.IsInSource);
            Assert.DoesNotContain("global::Shared.FlowKey", run.Text);
            Assert.Contains("public struct FlowKey", run.Text);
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
            var run = WithHost(declaration, referenced, fixture);

            Assert.Empty(run.Diagnostics);
            Assert.Contains("global::Shared.", run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }

    /// <summary>A struct of the object's name and layout that the class could not write the name of, or use as a map's type: the class writes its own.</summary>
    [Theory]
    [InlineData("public class Outer<T> { public struct FlowKey { public uint Source; public uint Destination; } }")]
    [InlineData("public class Outer<T> { public static class Inner { public struct FlowKey { public uint Source; public uint Destination; } } }")]
    [InlineData("public struct Outer<T> { public struct FlowKey { public uint Source; public uint Destination; } }")]
    [InlineData("public struct FlowKey<T> { public uint Source; public uint Destination; }")]
    [InlineData("public ref struct FlowKey { public uint Source; public uint Destination; }")]
    [InlineData("[System.Obsolete(\"Use another\", true)] public struct FlowKey { public uint Source; public uint Destination; }")]
    [InlineData("[System.Obsolete(\"Use another\", true)] public static class Outer { public struct FlowKey { public uint Source; public uint Destination; } }")]
    public void A_host_struct_the_class_could_not_name_is_not_picked(string declaration)
    {
        foreach (var referenced in new[] { false, true })
        {
            var run = WithHost(declaration, referenced);

            Assert.Empty(run.Diagnostics);
            Assert.Contains("public struct FlowKey", run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }

    [Fact]
    public void A_struct_nested_in_a_class_that_is_not_generic_is_used()
    {
        foreach (var referenced in new[] { false, true })
        {
            var run = WithHost("public static class Outer { public struct FlowKey { public uint Source; public uint Destination; } }", referenced);

            Assert.Contains("global::Shared.Outer.FlowKey", run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }

    [Theory]
    [InlineData("public static class Outer { public static class Middle { public struct FlowKey { public uint Source; public uint Destination; } } }", "Outer.Middle.FlowKey")]
    [InlineData("public struct Outer { public uint Other; public interface Middle { public struct FlowKey { public uint Source; public uint Destination; } } }", "Outer.Middle.FlowKey")]
    public void A_struct_nested_two_types_deep_is_used(string declaration, string name)
    {
        foreach (var referenced in new[] { false, true })
        {
            var run = WithHost(declaration, referenced);

            Assert.Contains("global::Shared." + name, run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }

    [Fact]
    public void A_struct_whose_name_two_references_declare_or_only_an_alias_reaches_is_not_picked()
    {
        var declaration = Shared("public struct FlowKey { public uint Source; public uint Destination; }");
        var aliased = Library("One", declaration).WithAliases(["other"]);

        foreach (var references in new[] { new[] { Library("One", declaration), Library("Two", declaration) }, [aliased] })
        {
            var run = SkeletonHarness.Generate(Host("", references), "FlowCounts");

            Assert.Contains("public struct FlowKey", run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }

        // Declared in the project itself, the name is the project's, whatever a reference has.
        var own = SkeletonHarness.Generate(Host(declaration, Library("One", declaration)), "FlowCounts");
        Assert.Contains("global::Shared.FlowKey", own.Text);
        SkeletonCompile.AssertCompiles(own.Compilation);
    }

    [Fact]
    public void A_struct_without_the_objects_packing_is_an_error()
    {
        var run = WithHost("public struct OddFields { public byte A; public ushort B; public uint C; public ulong D; }", referenced: false, "FailedReads");

        Assert.Contains("field 'B' is 2 bytes at offset 2 in the host and 2 bytes at offset 1 in the object", Assert.Single(run.Diagnostics).GetMessage());
    }

    private const string Sample = "public struct Sample { public uint Id; private uint _padding; public ulong Value; }";

    private static readonly Lazy<TestProgram> Padded = new(() => TestProgram.Compile("Padded", "Samples", "namespace Shared;\n" + Sample + """

        [Nbpf.Kernel.BpfObject]
        public static partial class Samples
        {
            [Nbpf.Kernel.MaxEntries(1)] static Nbpf.Kernel.ArrayMap<uint, Sample> samples;

            [Nbpf.Kernel.Xdp]
            public static Nbpf.Kernel.XdpAction Count(Nbpf.Kernel.XdpContext ctx) => Nbpf.Kernel.XdpAction.Pass;
        }
        """));

    /// <summary>The program's struct has a private field that pads it, which its object has as a member: the host's is the same struct, wherever the host gets it from.</summary>
    [Fact]
    public void A_shared_struct_with_a_private_padding_field_is_the_hosts_own()
    {
        var btf = Nbpf.Btf.BtfReader.Read(Nbpf.Elf.ElfReader.Read(Padded.Value.Object).FindSection(".BTF")!.Data);
        Assert.Equal(["Id", "_padding", "Value"], btf.Types.OfType<Nbpf.Btf.IBtfStruct>().Single(t => t.Name == "Sample").Members.Select(m => m.Name).ToArray());

        // Declared in the host, and declared in the program's own project, which the host references.
        foreach (var compilation in new[] { Host(Shared(Sample)), Host("", Padded.Value.Reference), Host("", Library("Library", Shared(Sample))) })
        {
            var run = SkeletonHarness.Generate(compilation, ("Samples", Padded.Value.Object));

            Assert.Empty(run.Diagnostics);
            Assert.Contains("BpfMap<uint, global::Shared.Sample> Samples", run.Text);
            Assert.DoesNotContain("public struct Sample", run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }

    /// <summary>Padding the object has no member for, which a host struct may spell out where the program's leaves it to the alignment.</summary>
    [Fact]
    public void A_host_struct_with_padding_the_object_has_no_member_for_is_used()
    {
        var program = TestProgram.Compile("Aligned", "Samples", """
            namespace Shared;
            public struct Sample { public uint Id; public ulong Value; }

            [Nbpf.Kernel.BpfObject]
            public static partial class Samples
            {
                [Nbpf.Kernel.MaxEntries(1)] static Nbpf.Kernel.ArrayMap<uint, Sample> samples;

                [Nbpf.Kernel.Xdp]
                public static Nbpf.Kernel.XdpAction Count(Nbpf.Kernel.XdpContext ctx) => Nbpf.Kernel.XdpAction.Pass;
            }
            """);

        foreach (var compilation in new[] { Host(Shared(Sample)), Host("", Library("Library", Shared(Sample))) })
        {
            var run = SkeletonHarness.Generate(compilation, ("Samples", program.Object));

            Assert.Empty(run.Diagnostics);
            Assert.Contains("BpfMap<uint, global::Shared.Sample> Samples", run.Text);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }

    /// <summary>A private field where the object has a member changes nothing about the layout, and one too many does: that is still an error.</summary>
    [Fact]
    public void A_private_field_is_part_of_the_layout_that_must_be_the_objects()
    {
        foreach (var referenced in new[] { false, true })
        {
            var same = WithHost("public struct FlowKey { public uint Source; private uint Destination; }", referenced);
            Assert.Empty(same.Diagnostics);
            Assert.Contains("global::Shared.FlowKey", same.Text);
            SkeletonCompile.AssertCompiles(same.Compilation);

            var other = WithHost("public struct FlowKey { public uint Source; private uint _padding; public uint Destination; }", referenced);
            var error = Assert.Single(other.Diagnostics);
            Assert.Equal("NBPFGEN002", error.Id);
            Assert.Contains("field 'Destination' is 4 bytes at offset 8 in the host and 4 bytes at offset 4 in the object", error.GetMessage());
            Assert.DoesNotContain("global::Shared.FlowKey", other.Text);
        }
    }

    /// <summary>The framework's assemblies are not searched, which are <c>System</c> and those named <c>System.</c> something: a project of the user's own may start so.</summary>
    [Theory]
    [InlineData("SystemMonitor.Shared")]
    [InlineData("Systems")]
    [InlineData("MicrosoftGraphClient")]
    public void A_reference_whose_name_only_starts_like_the_frameworks_is_searched(string assembly)
    {
        var shared = SkeletonHarness.Generate(Host("", Library(assembly, Shared("public struct FlowKey { public uint Source; public uint Destination; }"))), "FlowCounts");

        Assert.Empty(shared.Diagnostics);
        Assert.Contains("global::Shared.FlowKey", shared.Text);
        SkeletonCompile.AssertCompiles(shared.Compilation);

        var mislaid = SkeletonHarness.Generate(Host("", Library(assembly, Shared("public struct FlowKey { public ulong Source; public ulong Destination; }"))), "FlowCounts");

        Assert.Equal("NBPFGEN002", Assert.Single(mislaid.Diagnostics).Id);
    }

    [Fact]
    public void A_struct_that_matches_is_taken_over_one_of_the_same_name_that_does_not()
    {
        var run = WithHost(
            "public static class Other { public struct FlowKey { public ulong Source; public ulong Destination; } } public struct FlowKey { public uint Source; public uint Destination; }",
            referenced: false);

        Assert.Empty(run.Diagnostics);
        Assert.Contains("global::Shared.FlowKey", run.Text);
    }

    /// <summary>A struct the program and the host share is one declaration, so none of the compiler's own objects may be refused its types.</summary>
    [Fact]
    public void The_structs_the_fixtures_were_compiled_from_are_all_accepted()
    {
        var fixtures = typeof(Fixtures.XdpDrop).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<Nbpf.Kernel.BpfObjectAttribute>() is not null && t.Name != "BadMapFlags")
            .Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();
        var references = new[] { IlCorpus.FixturesPath, IlCorpus.KernelPath, typeof(Nbpf.Kernel.Structs.Iphdr).Assembly.Location, typeof(Nbpf.Kernel.Structs.Ipv6hdr).Assembly.Location }
            .Distinct().Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();

        var run = SkeletonHarness.Generate(Host("", references), fixtures);

        Assert.Empty(run.Diagnostics);
        foreach (var shared in new[] { "Compiler.Fixtures.FlowKey", "Compiler.Fixtures.ParsedPacket", "Compiler.Fixtures.Containers", "Compiler.Fixtures.TimerState", "Kernel.Structs.Iphdr", "Kernel.Structs.Ipv6hdr" })
            Assert.Contains($"global::Nbpf.{shared}", run.Text);
    }
}
