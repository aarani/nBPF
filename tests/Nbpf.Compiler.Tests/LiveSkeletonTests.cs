using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Live;
using Nbpf.SourceGen;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The skeleton generator in an editor, where a referenced project is a live compilation: the classes are of the programs as their source is now, whatever the
/// last build wrote, and only what an edit changed is compiled and written again.
/// </summary>
[Collection(LiveCompilation.Name)]
public class LiveSkeletonTests
{
    private const string Marker = "[assembly: System.Reflection.AssemblyMetadata(\"NbpfObjects\", \"true\")]";

    private const string First = """
        using Nbpf.Kernel;

        [BpfObject]
        public static class First
        {
            [MaxEntries(4)] static ArrayMap<uint, ulong> hits;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                var slot = hits.Lookup(0);
                if (!slot.IsNull) slot.Value += 1;
                return XdpAction.Pass;
            }
        }
        """;

    private const string Second = """
        using Nbpf.Kernel;

        [BpfObject]
        public static class Second
        {
            static ulong seen;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                seen += 1;
                return XdpAction.Pass;
            }
        }
        """;

    private static CSharpCompilation Program(string test, string marker = Marker) => SourceProject.Of("Kernel" + test,
        [SourceProject.Tree("/k/First.cs", First), SourceProject.Tree("/k/Second.cs", Second), SourceProject.Tree("/k/Marker.cs", marker)]);

    private static CSharpCompilation Host(CSharpCompilation program) => SkeletonCompile.Compilation("Host", "public class Application { }",
        [.. SkeletonCompile.Loader, .. SourceProject.References.Skip(SkeletonCompile.Framework.Length), program.ToMetadataReference()]);

    private static CSharpCompilation Edit(CSharpCompilation compilation, string path, Func<string, string> edit)
    {
        var tree = compilation.SyntaxTrees.Single(t => t.FilePath == path);
        return compilation.ReplaceSyntaxTree(tree, SourceProject.Tree(path, edit(tree.ToString())));
    }

    private static GeneratorDriver Driver(CSharpCompilation host, IEnumerable<AdditionalText>? files = null, bool embeds = true) =>
        SkeletonHarness.Driver(files ?? [], host, trackSteps: true, properties: embeds ? new() { ["build_property.NbpfEmbedObjects"] = "true" } : null).RunGenerators(host);

    private static string Text(GeneratorDriver driver) => string.Concat(driver.GetRunResult().Results.Single().GeneratedSources.Select(s => s.SourceText.ToString()));

    [Fact]
    public void The_classes_are_of_the_programs_as_they_are_written_with_no_build()
    {
        var program = Program("Written");
        var host = Host(program);
        var driver = Driver(host);

        Assert.Contains("public sealed class FirstSkeleton", Text(driver));
        Assert.Contains("BpfMap<uint, ulong> Hits", Text(driver));
        Assert.Contains("public ulong Seen", Text(driver));
        SkeletonHarness.AssertGeneratedCompiles(driver, host);

        // A map and a program typed into the first object, which is half way through a statement.
        var grown = Edit(program, "/k/First.cs", text => text
            .Replace("static ArrayMap<uint, ulong> hits;", "static ArrayMap<uint, ulong> hits;\n    [MaxEntries(8)] static HashMap<ulong, uint> owners;\n    static readonly ushort Limit = 5;")
            .Replace("return XdpAction.Pass;", "var x = owners.Lookup(\nreturn XdpAction.Pass;"));
        var again = driver.RunGenerators(host = Host(grown));

        Assert.Contains("BpfMap<ulong, uint> Owners", Text(again));
        Assert.Contains("public ushort? Limit", Text(again));
        SkeletonHarness.AssertGeneratedCompiles(again, host);

        // Gone from the source, gone from the classes.
        var shrunk = grown.RemoveSyntaxTrees(grown.SyntaxTrees.Single(t => t.FilePath == "/k/Second.cs"));
        Assert.DoesNotContain("SecondSkeleton", Text(again.RunGenerators(Host(shrunk))));
    }

    [Fact]
    public void The_source_replaces_what_the_last_build_wrote_but_where_it_does_not_compile()
    {
        var program = Program("Replaced");
        // The last build wrote an older First, with another map, and an object that has since been removed from the project.
        var old = SkeletonHarness.Object("First", ObjectWriterTests.XdpDropObject.Value, "KernelReplaced");
        var removed = SkeletonHarness.Object("Removed", ObjectWriterTests.XdpDropObject.Value, "KernelReplaced");
        var package = SkeletonHarness.Object("FromAPackage", ObjectWriterTests.XdpDropObject.Value, "Package");

        var text = Text(Driver(Host(program), [old, removed, package]));

        Assert.Contains("BpfMap<uint, ulong> Hits", text);
        Assert.DoesNotContain("Drops", Between(text, "class FirstSkeleton", "private FirstSkeleton"));
        Assert.DoesNotContain("RemovedSkeleton", text);
        // A reference with objects and no source, as a package is, has them as before.
        Assert.Contains("FromAPackageSkeleton", text);

        // A declaration that does not compile: what the last build wrote is all there is of that object.
        var broken = Edit(program, "/k/First.cs", source => source.Replace("ArrayMap<uint, ulong> hits", "ArrayMap<uint, Missing> hits"));
        var fallen = Text(Driver(Host(broken), [old, removed]));
        Assert.Contains("Drops", Between(fallen, "class FirstSkeleton", "private FirstSkeleton"));
        Assert.DoesNotContain("RemovedSkeleton", fallen);
        Assert.DoesNotContain("FirstSkeleton", Text(Driver(Host(broken))));
    }

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        return text[start..text.IndexOf(to, start, StringComparison.Ordinal)];
    }

    [Fact]
    public void Only_what_a_build_would_write_objects_for_has_live_classes()
    {
        // Not embedded by the host, or not made by the referenced project.
        Assert.Empty(Text(Driver(Host(Program("NotEmbedded")), embeds: false)));
        Assert.Empty(Text(Driver(Host(Program("NotMade", marker: "")))));
    }

    private static (long Compiled, long Emitted, long Parsed) Counted(Action action)
    {
        var (compiled, emitted, parsed) = (LiveCompiler.Compiled, LiveCompiler.Emitted, LiveObjects.Parsed);
        action();
        return (LiveCompiler.Compiled - compiled, LiveCompiler.Emitted - emitted, LiveObjects.Parsed - parsed);
    }

    private static IEnumerable<IncrementalStepRunReason> Reasons(GeneratorDriver driver, string step) =>
        driver.GetRunResult().Results.Single().TrackedSteps[step].SelectMany(s => s.Outputs).Select(o => o.Reason);

    private static void AssertUnchanged(GeneratorDriver driver, string step) =>
        Assert.All(Reasons(driver, step), reason => Assert.Contains(reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));

    [Fact]
    public void An_edit_to_a_file_with_no_program_in_it_compiles_nothing_and_writes_nothing()
    {
        var program = Program("Unrelated");
        var host = Host(program);
        GeneratorDriver driver = null!;
        var first = Counted(() => driver = Driver(host));
        Assert.Equal((2, 2), (first.Compiled, first.Parsed));

        // In the host, and in the program's project: nothing is compiled, emitted or parsed.
        var edited = host.ReplaceSyntaxTree(host.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText("public class Application { int x; }"));
        GeneratorDriver again = null!;
        Assert.Equal((0, 0, 0), Counted(() => again = driver.RunGenerators(edited)));
        AssertUnchanged(again, SkeletonGenerator.LiveStep);
        AssertUnchanged(again, SkeletonGenerator.SkeletonsStep);

        var other = program.AddSyntaxTrees(SourceProject.Tree("/k/Other.cs", "public static class Other { }"));
        Assert.Equal((0, 0, 0), Counted(() => again = driver.RunGenerators(Host(other))));
        AssertUnchanged(again, SkeletonGenerator.LiveStep);
        AssertUnchanged(again, SkeletonGenerator.SkeletonsStep);
    }

    [Fact]
    public void An_edit_inside_one_object_compiles_and_writes_that_one_alone()
    {
        var program = Program("Inside");
        var driver = Driver(Host(program));

        // Its body only: the object says the same, and no class is written.
        var body = Edit(program, "/k/Second.cs", text => text.Replace("seen += 1", "seen += 2"));
        GeneratorDriver again = null!;
        Assert.Equal((1, 1, 1), Counted(() => again = driver.RunGenerators(Host(body))));
        AssertUnchanged(again, SkeletonGenerator.SkeletonsStep);

        // A global added to it: that class is written, and the other is not.
        var declared = Edit(program, "/k/Second.cs", text => text.Replace("static ulong seen;", "static ulong seen;\n    static ulong dropped;"));
        Assert.Equal((1, 1, 1), Counted(() => again = driver.RunGenerators(Host(declared))));
        var reasons = Reasons(again, SkeletonGenerator.SkeletonsStep).ToList();
        Assert.Contains(reasons[0], new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged });
        Assert.Equal(IncrementalStepRunReason.Modified, reasons[1]);
    }
}
