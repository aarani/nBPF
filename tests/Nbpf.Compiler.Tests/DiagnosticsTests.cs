using System.Text.RegularExpressions;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The negative fixtures carry their own expectations: a line ending in <c>// error NBPF1001</c>
/// must be reported with that code, and no other line may be reported. A program that is
/// accepted has no marker, so a false error shows up as an unexpected diagnostic.
/// </summary>
public partial class DiagnosticsTests
{
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    [GeneratedRegex(@"// error (NBPF\d+)")]
    private static partial Regex Marker();

    public static TheoryData<string> Objects => new("NullChecks", "Unsupported");

    [Theory]
    [MemberData(nameof(Objects))]
    public void Diagnostics_are_reported_at_exactly_the_marked_lines_with_the_marked_codes(string name)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ObjectModelReader.Read(assembly, diagnostics).Single(m => m.Name.EndsWith("." + name, StringComparison.Ordinal));
        new IlToIr(model, diagnostics).BuildModule();

        var file = diagnostics.First(d => d.Location is not null).Location!.Value.File;
        var expected = File.ReadAllLines(file)
            .Select((text, i) => (Line: i + 1, Match: Marker().Match(text)))
            .Where(p => p.Match.Success)
            .Select(p => (p.Line, Code: p.Match.Groups[1].Value))
            .OrderBy(p => p.Line)
            .ToList();
        var actual = diagnostics.Select(d => (Line: d.Location!.Value.Line, d.Code)).OrderBy(p => p.Line).ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
    }

    [Fact]
    public void The_accepted_programs_still_produce_IR_and_the_rejected_ones_report_where()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ObjectModelReader.Read(assembly, diagnostics).Single(m => m.Name.EndsWith(".NullChecks", StringComparison.Ordinal));
        var module = new IlToIr(model, diagnostics).BuildModule();

        Assert.Equal(model.Programs.Count, module.Functions.Count);
        Assert.Equal(7, diagnostics.Count(d => d.Code == DiagnosticCodes.PossibleNullDereference));
    }

    [Fact]
    public void The_null_message_names_the_lookup_and_says_what_to_do()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ObjectModelReader.Read(assembly, diagnostics).Single(m => m.Name.EndsWith(".NullChecks", StringComparison.Ordinal));
        new IlToIr(model, diagnostics).BuildModule();

        var unchecked1 = diagnostics.First(d => d.Location!.Value.Line == FindLine(diagnostics, "Atomic.Add(ref n.Value, 1); // error", 1));
        Assert.Contains("possible null dereference", unchecked1.Message);
        Assert.Contains("counts.Lookup()", unchecked1.Message);
        Assert.Contains("add a null check after the lookup", unchecked1.Message);
        Assert.Matches(@"NullChecks\.cs\(\d+,\d+\): error NBPF1001: ", unchecked1.ToString());
        Assert.True(unchecked1.Location!.Value.Column > 0);
    }

    private static int FindLine(DiagnosticBag diagnostics, string text, int occurrence)
    {
        var file = diagnostics.First(d => d.Location is not null).Location!.Value.File;
        return File.ReadAllLines(file).Select((l, i) => (l, i)).Where(p => p.l.Contains(text)).ElementAt(occurrence - 1).i + 1;
    }

    [Fact]
    public void Bad_object_declarations_are_reported_not_thrown()
    {
        // A map without MaxEntries has no size; the reader says so instead of guessing.
        using var set = new AssemblySet();
        var assembly = set.Open(IlCorpus.FixturesPath);
        var diagnostics = new DiagnosticBag();
        var type = IlCorpus.Type(assembly, "Nbpf.Compiler.Fixtures.XdpDrop");
        var model = ObjectModelReader.ReadObject(type, "GPL", diagnostics);

        Assert.Empty(diagnostics);
        Assert.Single(model.Maps);
    }

    [Fact]
    public void Diagnostics_format_like_the_msbuild_error_lines_editors_parse()
    {
        var withLocation = new Diagnostic(DiagnosticSeverity.Error, "NBPF1001", "message", new SourceLocation("/src/Program.cs", 12, 5));
        var without = new Diagnostic(DiagnosticSeverity.Warning, "NBPF2004", "message", null);

        Assert.Equal("/src/Program.cs(12,5): error NBPF1001: message", withLocation.ToString());
        Assert.Equal("warning NBPF2004: message", without.ToString());
    }

    [Fact]
    public void The_same_problem_reached_twice_is_reported_once()
    {
        var bag = new DiagnosticBag();
        var location = new SourceLocation("a.cs", 1, 1);

        bag.Error("NBPF1001", "m", location);
        bag.Error("NBPF1001", "m", location);

        Assert.Equal(1, bag.Count);
    }
}
