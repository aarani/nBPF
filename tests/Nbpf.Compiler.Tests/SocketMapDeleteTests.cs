using System.Text.RegularExpressions;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What the verifier no longer lets a program do with a socket map from Linux 7.3, and from 7.4: a warning for a target older than that, on which the program
/// loads, and an error for one that new.
/// </summary>
public partial class SocketMapDeleteTests
{
    [GeneratedRegex(@"// refused from (?<release>7\.\d): (?<kind>\w+)")]
    private static partial Regex Marker();

    private static (ObjectCompilation Result, DiagnosticBag Diagnostics) Compile(string type, System.Reflection.Assembly fixtures, CompilerOptions options)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(fixtures.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        return (BpfCompiler.Compile(model, diagnostics, options), diagnostics);
    }

    private static (ObjectCompilation Result, DiagnosticBag Diagnostics) Deletes(int major, int minor, bool check = true) =>
        Compile("SocketMapDeletes", typeof(Nbpf.Compiler.NegativeFixtures.SocketMapDeletes).Assembly,
            new CompilerOptions { TargetKernel = new KernelVersion(major, minor), CheckHelpers = check });

    /// <summary>The fixture's marked lines: the release each is refused from, and the kind of program.</summary>
    private static List<(int Line, Version From, string Kind)> Marked(DiagnosticBag diagnostics)
    {
        var file = diagnostics.First().Location!.Value.File;
        return [.. File.ReadAllLines(file).Select((text, i) => (Match: Marker().Match(text), Line: i + 1))
            .Where(l => l.Match.Success).Select(l => (l.Line, Version.Parse(l.Match.Groups["release"].Value), l.Match.Groups["kind"].Value))];
    }

    private static string At(DiagnosticBag diagnostics, int line) => diagnostics.Single(d => d.Location!.Value.Line == line).Message;

    [Theory]
    [InlineData(5, 15)]
    [InlineData(7, 2)]
    [InlineData(7, 3)]
    [InlineData(7, 4)]
    public void Each_delete_is_a_warning_below_the_release_that_refuses_it_and_an_error_from_it(int major, int minor)
    {
        var target = new Version(major, minor);
        var (result, diagnostics) = Deletes(major, minor);

        var marked = Marked(diagnostics);
        Assert.Equal(["FlowDissector", "Iterator", "SocketFilter", "Tc", "Tc", "Xdp"], marked.Select(m => m.Kind).Order());
        Assert.Equal(marked.Select(m => m.Line), diagnostics.Select(d => d.Location!.Value.Line).Order());
        Assert.All(marked, m =>
        {
            var diagnostic = diagnostics.Single(d => d.Location!.Value.Line == m.Line);
            var expected = target >= m.From
                ? (DiagnosticSeverity.Error, DiagnosticCodes.HelperWrongProgramType)
                : (DiagnosticSeverity.Warning, DiagnosticCodes.RefusedByNewerKernels);
            Assert.Equal(expected, (diagnostic.Severity, diagnostic.Code));
            Assert.Contains($"which {m.Kind} programs", diagnostic.Message);
        });
        // A warning does not stop the object, and an error does.
        Assert.Equal(marked.Any(m => target >= m.From), result.ObjectFile is null);
    }

    [Fact]
    public void The_warning_names_the_map_the_program_the_release_and_what_to_do()
    {
        var (_, diagnostics) = Deletes(5, 15);
        var marked = Marked(diagnostics);

        var first = diagnostics.Single(d => d.Location!.Value.Line == marked[0].Line);
        Assert.Equal(
            "'socks' is a socket map, which Xdp programs can delete from only before Linux 7.3: the program loads on the target kernel 5.15, and from " +
            "Linux 7.3 the kernel's verifier refuses it. Delete from a sockops, sk_lookup or sk_reuseport program, or from the host.", first.Message);
        Assert.Matches(@"SocketMapDeletes\.cs\(\d+,\d+\): warning NBPF5005: ", first.ToString());
        Assert.Equal(
            "'socks' is a socket map, which Iterator programs on another target than sockmap can delete from only before Linux 7.4: the program loads on the " +
            "target kernel 5.15, and from Linux 7.4 the kernel's verifier refuses it. Delete from an iterator on sockmap or a sockops, sk_lookup or " +
            "sk_reuseport program, or from the host.", At(diagnostics, marked.Single(m => m.Kind == "Iterator").Line));
    }

    [Fact]
    public void The_error_says_what_the_target_refuses()
    {
        var (_, diagnostics) = Deletes(7, 3);

        Assert.Equal(
            "'socks' is a socket map, which Xdp programs cannot delete from on the target kernel 7.3: from Linux 7.3 the kernel's verifier refuses the " +
            "program. Delete from a sockops, sk_lookup or sk_reuseport program, or from the host.", At(diagnostics, Marked(diagnostics)[0].Line));
    }

    [Theory]
    [InlineData(5, 15)]
    [InlineData(7, 3)]
    public void With_the_helper_check_off_nothing_is_said(int major, int minor)
    {
        var (result, diagnostics) = Deletes(major, minor, check: false);

        Assert.Empty(diagnostics);
        Assert.NotNull(result.ObjectFile);
    }

    // The kernel test's object: its tc program takes the socket out of the socket hash only where the host says it may (KernelMapKindTests).
    [Theory]
    [InlineData(5, 15, "NBPF5005")]
    [InlineData(7, 3, "NBPF5002")]
    public void The_redirect_maps_fixture_is_told_of_its_delete(int major, int minor, string code)
    {
        var (_, diagnostics) = Compile("RedirectMaps", typeof(Nbpf.Compiler.Fixtures.XdpDrop).Assembly,
            new CompilerOptions { TargetKernel = new KernelVersion(major, minor) });

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(code, diagnostic.Code);
        Assert.Contains("'namedSocks' is a socket map, which Tc programs", diagnostic.Message);
    }
}
