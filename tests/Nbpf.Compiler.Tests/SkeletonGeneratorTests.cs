using Nbpf.SourceGen;
using Xunit;

namespace Nbpf.Compiler.Tests;

using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

/// <summary>
/// The skeleton generator as the compiler runs it (<see cref="SkeletonGenerator"/>): what it is given, what it says of what it cannot read, and what it writes for what.
/// </summary>
public class SkeletonGeneratorTests
{
    private static SkeletonHarness.Run Generate(params SkeletonHarness.File[] files) =>
        SkeletonHarness.Generate(SkeletonCompile.Compilation("Host", "", SkeletonCompile.Loader), files);

    [Fact]
    public void An_object_is_read_from_the_base64_text_the_compiler_hands_over()
    {
        var run = Generate(SkeletonHarness.Object("XdpDrop", ObjectWriterTests.XdpDropObject.Value));

        Assert.Empty(run.Diagnostics);
        Assert.Contains("public sealed class XdpDropSkeleton", run.Text);
        Assert.Contains("GetManifestResourceStream(\"Nbpf/Programs/XdpDrop.bpf.o\")", run.Text);
        SkeletonCompile.AssertCompiles(run.Compilation);
    }

    [Theory]
    [InlineData("XdpDrop.bpf.o.base64", "not base64!", "XdpDrop.bpf.o", "Base-64")]
    [InlineData("Nothing.bpf.o.base64", "AAAA", "Nothing.bpf.o", "")]
    // The object itself, as targets older than the generator give it: there is no text of it to read.
    [InlineData("XdpDrop.bpf.o", "\u007fELF", "XdpDrop.bpf.o", "use the same version of Nbpf.Core and Nbpf.SourceGen")]
    public void A_file_that_is_no_objects_text_is_a_warning_and_has_no_class(string file, string content, string named, string reason)
    {
        var run = Generate(new SkeletonHarness.File("/obj/nbpf/Programs/" + file, content));

        var warning = Assert.Single(run.Diagnostics);
        Assert.Equal(("NBPFGEN001", DiagnosticSeverity.Warning), (warning.Id, warning.Severity));
        Assert.Contains($"'{named}'", warning.GetMessage());
        Assert.Contains(reason, warning.GetMessage());
        Assert.Empty(run.Text);
    }
}
