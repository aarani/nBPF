using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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

    // ------------------------------------------------------------ what the classes are called

    private static SkeletonHarness.File XdpDrop(string assembly, string name = "XdpDrop") => SkeletonHarness.Object(name, ObjectWriterTests.XdpDropObject.Value, assembly);

    /// <summary>The class written for each project's object, by the resource it reads.</summary>
    private static Dictionary<string, string> Classes(SkeletonHarness.Run run) => run.Compilation.SyntaxTrees
        .SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
        .Where(c => c.Identifier.Text.Contains("Skeleton"))
        .ToDictionary(c => Regex.Match(c.ToString(), "GetManifestResourceStream\\(\"(.*?)\"").Groups[1].Value, c => c.Identifier.Text);

    [Fact]
    public void Two_projects_with_an_object_of_one_name_each_have_a_class_with_the_projects_name()
    {
        SkeletonHarness.File[] files = [XdpDrop("Firewall"), XdpDrop("Traffic.Monitor"), XdpDrop("Firewall", "Counter")];

        var run = Generate(files);

        Assert.Empty(run.Diagnostics);
        Assert.Equal(new Dictionary<string, string>
        {
            ["Nbpf/Firewall/XdpDrop.bpf.o"] = "FirewallXdpDropSkeleton",
            ["Nbpf/Traffic.Monitor/XdpDrop.bpf.o"] = "TrafficMonitorXdpDropSkeleton",
            // Only one object is called that.
            ["Nbpf/Firewall/Counter.bpf.o"] = "CounterSkeleton",
        }, Classes(run));
        SkeletonCompile.AssertCompiles(run.Compilation);
        Assert.Equal(Classes(run), Classes(Generate(files.Reverse().ToArray())));
    }

    [Fact]
    public void A_name_with_the_projects_name_that_is_taken_too_is_numbered()
    {
        var run = Generate(XdpDrop("my-app"), XdpDrop("my_app"), XdpDrop("other", "MyAppXdpDrop"), XdpDrop("Last", "xdp_drop"));

        Assert.Equal(new Dictionary<string, string>
        {
            ["Nbpf/other/MyAppXdpDrop.bpf.o"] = "MyAppXdpDropSkeleton",
            ["Nbpf/Last/xdp_drop.bpf.o"] = "LastXdpDropSkeleton",
            ["Nbpf/my-app/XdpDrop.bpf.o"] = "MyAppXdpDropSkeleton2",
            ["Nbpf/my_app/XdpDrop.bpf.o"] = "MyAppXdpDropSkeleton3",
        }, Classes(run));
        SkeletonCompile.AssertCompiles(run.Compilation);
    }

    [Fact]
    public void One_projects_object_given_from_two_places_has_one_class()
    {
        var first = XdpDrop("Firewall");

        var run = Generate(first, new SkeletonHarness.File("/elsewhere" + first.Path, first.GetText().ToString()));

        Assert.Equal("XdpDropSkeleton", Assert.Single(Classes(run)).Value);
        SkeletonCompile.AssertCompiles(run.Compilation);
    }

    // A project's name need not be anything Roslyn allows in the name of a source it is given.
    [Theory]
    [InlineData("A&B")]
    [InlineData("A'B")]
    [InlineData("A=B")]
    [InlineData("a\"b")]
    [InlineData("100% <new>!")]
    public void A_project_with_any_name_has_its_class(string assembly)
    {
        var run = Generate(XdpDrop(assembly));

        Assert.Empty(run.Diagnostics);
        Assert.Contains($"GetManifestResourceStream({SymbolDisplay.FormatLiteral($"Nbpf/{assembly}/XdpDrop.bpf.o", quote: true)})", run.Text);
        SkeletonCompile.AssertCompiles(run.Compilation);
    }

    [Fact]
    public void Projects_whose_names_come_to_one_source_name_each_have_their_class()
    {
        // The two characters Roslyn refuses become one, and it compares the names without case.
        var run = Generate(XdpDrop("a&b"), XdpDrop("a=b"), XdpDrop("a_b"), XdpDrop("Lib"), XdpDrop("lib"));

        Assert.Empty(run.Diagnostics);
        Assert.Equal(5, Classes(run).Values.Distinct().Count());
        SkeletonCompile.AssertCompiles(run.Compilation);
    }

    // ------------------------------------------------------------ what runs again

    private static readonly string[] Objects = ["XdpDrop", "FlowCounts"];

    /// <summary>The host's sources: one that declares the struct FlowCounts shares with it, and one that has nothing to do with any object.</summary>
    private static CSharpCompilation Application(string shared, string unrelated) =>
        SkeletonCompile.Compilation("Host", "", SkeletonCompile.Loader).RemoveAllSyntaxTrees().AddSyntaxTrees(
            CSharpSyntaxTree.ParseText("namespace Shared;\n" + shared, path: "Shared.cs"), CSharpSyntaxTree.ParseText(unrelated, path: "Unrelated.cs"));

    private const string Key = "public struct FlowKey { public uint Source; public uint Destination; }";

    private static CSharpCompilation Edit(CSharpCompilation compilation, string path, string text) =>
        compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(t => t.FilePath == path), CSharpSyntaxTree.ParseText(text, path: path));

    private static IReadOnlyList<SkeletonHarness.File> Files() => Objects.Select(o => SkeletonHarness.Object(o, ObjectWriterTests.WriteObject(o))).ToList();

    private static GeneratorRunResult Results(GeneratorDriver driver) => Assert.Single(driver.GetRunResult().Results);

    private static IEnumerable<IncrementalStepRunReason> Reasons(GeneratorRunResult result, string step) =>
        result.TrackedSteps[step].SelectMany(s => s.Outputs).Select(o => o.Reason);

    /// <summary>What the outputs that wrote the classes did.</summary>
    private static IEnumerable<IncrementalStepRunReason> OutputReasons(GeneratorRunResult result) =>
        result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(s => s.Outputs).Select(o => o.Reason);

    private static void AssertNothingRanAgain(GeneratorRunResult result)
    {
        Assert.NotEmpty(OutputReasons(result));
        Assert.All(OutputReasons(result), reason => Assert.Contains(reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
        Assert.All(Reasons(result, SkeletonGenerator.SkeletonsStep), reason => Assert.Contains(reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    [Theory]
    [InlineData("public class Unrelated { public int Edited; }")]
    [InlineData("public struct Unrelated { public uint Source; public uint Destination; }")]
    [InlineData("")]
    public void An_edit_to_an_unrelated_file_writes_no_class_again(string edited)
    {
        var files = Files();
        var compilation = Application(Key, "public class Unrelated { }");
        var driver = SkeletonHarness.Driver(files, compilation, trackSteps: true).RunGenerators(compilation);
        var first = Results(driver);
        Assert.Contains("global::Shared.FlowKey", string.Concat(first.GeneratedSources.Select(s => s.SourceText.ToString())));

        var again = Results(driver.RunGenerators(Edit(compilation, "Unrelated.cs", edited)));

        AssertNothingRanAgain(again);
        Assert.All(Reasons(again, SkeletonGenerator.ObjectsStep), reason => Assert.Equal(IncrementalStepRunReason.Cached, reason));
        Assert.All(Reasons(again, SkeletonGenerator.HostsStep), reason => Assert.Equal(IncrementalStepRunReason.Unchanged, reason));
    }

    [Fact]
    public void An_edit_to_the_shared_struct_writes_again_the_classes_that_use_it_and_no_other()
    {
        var files = Files();
        var compilation = Application(Key, "");
        var driver = SkeletonHarness.Driver(files, compilation, trackSteps: true).RunGenerators(compilation);

        // Its name changes, so FlowCounts's class writes its own struct; XdpDrop's has nothing to do with it.
        var again = Results(driver.RunGenerators(Edit(compilation, "Shared.cs", "namespace Shared;\npublic struct Renamed { public uint Source; public uint Destination; }")));

        var reasons = Reasons(again, SkeletonGenerator.SkeletonsStep).ToList();
        Assert.Equal([IncrementalStepRunReason.Unchanged, IncrementalStepRunReason.Modified], reasons);
        Assert.Contains("public struct FlowKey", again.GeneratedSources.Single(s => s.HintName.Contains("FlowCounts")).SourceText.ToString());
    }

    [Fact]
    public void A_changed_object_writes_its_class_again_and_no_other()
    {
        var files = Files();
        var compilation = Application(Key, "");
        var driver = SkeletonHarness.Driver(files, compilation, trackSteps: true).RunGenerators(compilation);

        // XdpDrop's file now holds another object, under the same name.
        var changed = SkeletonHarness.Object("XdpDrop", ObjectWriterTests.WriteObject("Events"));
        var again = Results(driver.ReplaceAdditionalText(files[0], changed).RunGenerators(compilation));

        Assert.Equal([IncrementalStepRunReason.Modified, IncrementalStepRunReason.Cached], Reasons(again, SkeletonGenerator.ObjectsStep));
        Assert.Equal([IncrementalStepRunReason.Modified, IncrementalStepRunReason.Cached], Reasons(again, SkeletonGenerator.SkeletonsStep));
        Assert.Contains("MinFirst", again.GeneratedSources.Single(s => s.HintName.Contains("XdpDrop")).SourceText.ToString());
    }

    [Fact]
    public void An_object_written_again_with_other_instructions_and_the_same_description_writes_no_class()
    {
        var files = Files();
        var compilation = Application(Key, "");
        var driver = SkeletonHarness.Driver(files, compilation, trackSteps: true).RunGenerators(compilation);

        // A symbol table entry's size is no part of what the object says: other bytes, the same description.
        var bytes = ObjectWriterTests.WriteObject("XdpDrop");
        var elf = Nbpf.Elf.ElfReader.Read(bytes);
        var program = elf.Symbols.Single(s => s.Name == "Filter");
        var symbols = elf.Sections.Single(s => s.Type == Nbpf.Elf.ElfSectionType.SymTab);
        bytes[(int)symbols.Offset + program.Index * 24 + 16] ^= 8;
        var again = Results(driver.ReplaceAdditionalText(files[0], SkeletonHarness.Object("XdpDrop", bytes)).RunGenerators(compilation));

        Assert.Equal([IncrementalStepRunReason.Unchanged, IncrementalStepRunReason.Cached], Reasons(again, SkeletonGenerator.ObjectsStep));
        AssertNothingRanAgain(again);
    }

    [Theory]
    [InlineData("XdpDrop")]
    [InlineData("Events")]
    [InlineData("TypedEvents")]
    [InlineData("FlowCounts")]
    [InlineData("RedirectMaps")]
    [InlineData("CongestionControl")]
    public void Two_readings_of_one_object_are_equal(string fixture)
    {
        var bytes = ObjectWriterTests.WriteObject(fixture);

        var once = ObjectDescription.Read(fixture, bytes);
        var again = ObjectDescription.Read(fixture, bytes.ToArray());

        Assert.NotSame(once, again);
        Assert.Equal(once, again);
        Assert.Equal(once.GetHashCode(), again.GetHashCode());
    }

    [Fact]
    public void An_object_that_says_the_same_with_other_instructions_is_equal_and_one_that_says_something_else_is_not()
    {
        static ObjectDescription Read(string body, string key = "uint") => ObjectDescription.Read("Counter", TestProgram.Compile("Kernel", "Counter", $$"""
            using Nbpf.Kernel;

            public struct Seen { public uint Source; public ulong Count; }

            [BpfObject]
            public static partial class Counter
            {
                [MaxEntries(4)] static HashMap<{{key}}, Seen> seen;

                [Xdp]
                public static XdpAction Count(XdpContext ctx) => {{body}};
            }
            """).Object);

        var first = Read("XdpAction.Pass");

        Assert.Equal(first, Read("ctx.Packet.TryRead(0, out ushort type) && type == 8 ? XdpAction.Drop : XdpAction.Pass"));
        Assert.NotEqual(first, Read("XdpAction.Pass", key: "ulong"));
        Assert.NotEqual(first, first.WithPrograms([.. first.Programs, new ProgramDescription("Another", "xdp")]));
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
