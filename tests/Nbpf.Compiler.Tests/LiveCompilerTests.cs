using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Compiler.Helpers;
using Nbpf.Live;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The tests that count what is compiled, which is one count for the process: they run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class LiveCompilation
{
    public const string Name = "Live compilation";
}

/// <summary>
/// The compiler over a project that is not built (<see cref="LiveCompiler"/>), which is what an editor shows: it reports what a build of the same sources reports,
/// and compiles again only what an edit changed.
/// </summary>
[Collection(LiveCompilation.Name)]
public class LiveCompilerTests
{
    private static LiveBuild Build(CSharpCompilation compilation, CompilerOptions? options = null) =>
        LiveCompiler.Build(compilation, options ?? CompilerOptions.Default, CancellationToken.None)!;

    private static string[] Lines(LiveBuild build) => build.Diagnostics.Select(d => d.ToString()).Order(StringComparer.Ordinal).ToArray();

    /// <summary>What <c>nbpf-compiler obj</c>, which a build runs, reports for an assembly.</summary>
    private static string[] Reported(string assembly, params string[] options)
    {
        var directory = Directory.CreateTempSubdirectory("nbpf-live-").FullName;
        try
        {
            var error = new StringWriter();
            Cli.Run(["obj", assembly, "--out", directory, .. options], TextWriter.Null, error);
            return error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal).ToArray();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Every mistake of the negative fixtures, which are valid C#: the build reads the assembly they were built into, the editor their sources.
    [Theory]
    [InlineData("5.15", true, true, true)]
    [InlineData("6.6", true, true, true)]
    [InlineData("5.15", false, true, true)]
    [InlineData("5.15", true, false, true)]
    [InlineData("5.15", true, true, false)]
    public void Sources_report_what_the_assembly_built_from_them_does(string kernel, bool loops, bool helpers, bool packets)
    {
        Assert.True(KernelVersion.TryParse(kernel, out var target));
        var options = new CompilerOptions { TargetKernel = target, CheckLoopBounds = loops, CheckHelpers = helpers, CheckPacketBounds = packets };
        string[] arguments =
        [
            "--target-kernel", kernel, .. loops ? Array.Empty<string>() : ["--no-loop-check"], .. helpers ? Array.Empty<string>() : ["--no-helper-check"],
            .. packets ? Array.Empty<string>() : ["--no-packet-check"],
        ];

        var built = Reported(typeof(NegativeFixtures.LoopUnbounded).Assembly.Location, arguments);
        var edited = Lines(Build(SourceProject.Folder("tests/Nbpf.Compiler.NegativeFixtures"), options));

        Assert.Contains(built, line => line.Contains("error NBPF", StringComparison.Ordinal));
        Assert.Equal(built, edited);
    }

    public static TheoryData<string> Mistakes => new(Directory.GetFiles(Path.Combine(SourceProject.Root, "examples", "Mistakes"), "*.cs").Select(f => Path.GetFileName(f)).Order());

    [Theory]
    [MemberData(nameof(Mistakes))]
    public void A_mistake_of_the_examples_is_reported_at_the_line_it_is_marked_on(string file)
    {
        var path = Path.Combine(SourceProject.Root, "examples", "Mistakes", file);
        var source = File.ReadAllText(path);
        var marked = source.Split('\n').Select((line, i) => (Code: line.Split("// error ") is [_, var code] ? code.Trim() : null, Line: i + 1))
            .Where(m => m.Code is not null).Select(m => (m.Code!, m.Line)).ToArray();
        Assert.NotEmpty(marked);

        var build = Build(SourceProject.Of("Mistake", [SourceProject.Tree(path, source)]));

        Assert.Equal(marked, build.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => (d.Code, d.Location!.Value.Line)).Distinct().ToArray());
    }

    // ------------------------------------------------------------ what an edit compiles again

    private const string Helper = """
        public static class Rules
        {
            public static uint Slot(uint source) => source & 3;
        }
        """;

    private const string First = """
        using Nbpf.Kernel;

        [BpfObject]
        public static class First
        {
            [MaxEntries(4)] static ArrayMap<uint, ulong> hits;

            [Xdp]
            public static XdpAction Count(XdpContext ctx)
            {
                var slot = hits.Lookup(Rules.Slot(ctx.IngressIfindex));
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

    private const string Other = "public static class Other { public const int Value = 1; }";

    private static CSharpCompilation Project(string unique) => SourceProject.Of("Programs" + unique,
    [
        SourceProject.Tree("/p/First.cs", First), SourceProject.Tree("/p/Second.cs", Second), SourceProject.Tree("/p/Rules.cs", Helper), SourceProject.Tree("/p/Other.cs", Other),
    ]);

    private static CSharpCompilation Edit(CSharpCompilation compilation, string path, Func<string, string> edit)
    {
        var tree = compilation.SyntaxTrees.Single(t => t.FilePath == path);
        return compilation.ReplaceSyntaxTree(tree, SourceProject.Tree(path, edit(tree.ToString())));
    }

    private static (long Compiled, long Emitted) Counted(Action action)
    {
        var (compiled, emitted) = (LiveCompiler.Compiled, LiveCompiler.Emitted);
        action();
        return (LiveCompiler.Compiled - compiled, LiveCompiler.Emitted - emitted);
    }

    [Fact]
    public void Only_the_objects_that_use_what_changed_are_compiled_again()
    {
        var compilation = Project("Again");
        Assert.Equal((2, 1), Counted(() => Assert.Empty(Build(compilation).Diagnostics)));

        // A file no program uses.
        Assert.Equal((0, 0), Counted(() => Build(Edit(compilation, "/p/Other.cs", text => text.Replace("= 1", "= 2")))));
        // Inside one object.
        Assert.Equal((1, 1), Counted(() => Build(Edit(compilation, "/p/Second.cs", text => text.Replace("seen += 1", "seen += 2")))));
        // A type one object uses, in a file of its own.
        Assert.Equal((1, 1), Counted(() => Build(Edit(compilation, "/p/Rules.cs", text => text.Replace("& 3", "& 1")))));
        // Back to what it was: nothing is new.
        Assert.Equal((0, 0), Counted(() => Build(Project("Again"))));
    }

    [Fact]
    public void What_was_said_of_a_statement_stays_on_it_when_the_code_above_it_grows_without_compiling_again()
    {
        var compilation = Edit(Project("Moved"), "/p/First.cs", text => text.Replace("if (!slot.IsNull) slot.Value += 1;", "slot.Value += 1;"));
        var first = Assert.Single(Build(compilation).Diagnostics);
        Assert.Equal("NBPF1001", first.Code);

        var moved = Edit(compilation, "/p/First.cs", text => text.Replace("[BpfObject]", "// one\n// two\n[BpfObject]"));
        LiveBuild? again = null;
        Assert.Equal((0, 0), Counted(() => again = Build(moved)));

        var diagnostic = Assert.Single(again!.Diagnostics);
        Assert.Equal(first.Location!.Value.Line + 2, diagnostic.Location!.Value.Line);
        Assert.Equal(first.Location.Value.Column, diagnostic.Location.Value.Column);
        var line = LiveCompiler.Locate(moved, diagnostic).GetLineSpan().StartLinePosition.Line + 1;
        Assert.Equal(diagnostic.Location.Value.Line, line);
    }

    [Fact]
    public void A_diagnostic_that_names_a_declaration_is_at_the_declaration()
    {
        var compilation = SourceProject.Of("Declared", [SourceProject.Tree("/p/P.cs", First.Replace("[MaxEntries(4)] ", "").Replace("Rules.Slot(ctx.IngressIfindex)", "0"))]);

        var diagnostic = Assert.Single(Build(compilation).Diagnostics, d => d.Code == DiagnosticCodes.MapNeedsMaxEntries);

        var location = LiveCompiler.Locate(compilation, diagnostic);
        Assert.Equal("hits", location.SourceTree!.ToString().Substring(location.SourceSpan.Start, location.SourceSpan.Length));
    }

    // ------------------------------------------------------------ the shapes a host's classes are written from

    private static string Described(LiveObject built) => built.ObjectFile is null ? "none"
        : string.Join("; ", Nbpf.SourceGen.ObjectDescription.Read(built.Name, built.ObjectFile) is var d
            ? [.. d.Programs.Select(p => p.Name), .. d.Maps.Select(m => m.Name), .. d.Globals.Select(g => g.Name)] : Array.Empty<string>());

    [Theory]
    [InlineData("hits.Lookup(", "statement half typed")]
    [InlineData("var x = Missing();", "a name that is not there")]
    [InlineData("var s = new string('a', 1);", "what BPF refuses")]
    public void A_body_that_does_not_compile_leaves_the_objects_their_shapes(string statement, string unique)
    {
        var compilation = Edit(Project("Stubbed " + unique), "/p/First.cs", text => text.Replace("return XdpAction.Pass;", statement + "\nreturn XdpAction.Pass;"));

        var shapes = LiveCompiler.Shapes(compilation, CancellationToken.None);

        Assert.Equal(["Count; hits", "Count; seen"], shapes.Select(Described).ToArray());
    }

    [Fact]
    public void A_declaration_that_does_not_compile_leaves_no_object()
    {
        var compilation = Edit(Project("Undeclared"), "/p/First.cs", text => text.Replace("ArrayMap<uint, ulong> hits", "ArrayMap<uint, Missing> hits"));

        Assert.All(LiveCompiler.Shapes(compilation, CancellationToken.None), shape => Assert.Null(shape.ObjectFile));
        // There is nothing for the compiler to report on: the C# compiler's errors are the editor's to show.
        var build = Build(compilation);
        Assert.Empty(build.Diagnostics);
        Assert.Contains(build.Errors, error => error.Id == "CS0246");
    }

    [Fact]
    public void An_error_in_a_file_an_object_does_not_use_is_not_remembered_as_the_objects()
    {
        var compilation = Project("Elsewhere");
        var broken = Edit(compilation, "/p/Other.cs", _ => "public static class Other { public static Missing Value; }");

        Assert.All(LiveCompiler.Shapes(broken, CancellationToken.None), shape => Assert.Null(shape.ObjectFile));
        // Put right, the objects are as they were before anyone asked, and are made.
        Assert.All(LiveCompiler.Shapes(Edit(broken, "/p/Other.cs", _ => Other), CancellationToken.None), shape => Assert.NotNull(shape.ObjectFile));
    }

    // A [StructOps] class that no [BpfObject] class holds is a mistake of the assembly's, not of an object's.
    [Fact]
    public void A_mistake_outside_every_object_comes_and_goes_with_the_code_that_makes_it()
    {
        const string Stray = "[Nbpf.Kernel.StructOps(\"tcp_congestion_ops\")] public static class Stray { }";
        var compilation = Project("Stray");
        Assert.Empty(Build(compilation).Diagnostics);

        var stray = compilation.AddSyntaxTrees(SourceProject.Tree("/p/Stray.cs", Stray));
        var diagnostic = Assert.Single(Build(stray).Diagnostics);
        Assert.Contains("is not nested in a [BpfObject] class", diagnostic.Message);
        Assert.Equal("/p/Stray.cs", LiveCompiler.Locate(stray, diagnostic).SourceTree!.FilePath);
        Assert.Empty(Build(compilation).Diagnostics);

        // With no object at all in the project, a build reports it all the same.
        var alone = SourceProject.Of("Alone", [SourceProject.Tree("/p/Stray.cs", Stray)]);
        Assert.Single(Build(alone).Diagnostics);
    }

    // An object quotes the source line of each instruction. In an editor the file on disk is what was last saved, and the project's text is what is typed.
    [Fact]
    public void The_lines_an_object_quotes_are_the_projects_text_and_not_the_files()
    {
        var directory = Directory.CreateTempSubdirectory("nbpf-live-").FullName;
        try
        {
            var path = Path.Combine(directory, "Second.cs");
            File.WriteAllText(path, Second.Replace("seen += 1;", "seen += 100;"));

            var built = Assert.Single(Build(SourceProject.Of("Quoted", [SourceProject.Tree(path, Second)])).Objects);

            var strings = System.Text.Encoding.UTF8.GetString(built.ObjectFile!);
            Assert.Contains("seen += 1;", strings);
            Assert.DoesNotContain("seen += 100;", strings);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void A_project_with_no_program_compiles_nothing()
    {
        var compilation = SourceProject.Of("Nothing", [SourceProject.Tree("/p/Other.cs", Other)]);

        Assert.Equal((0, 0), Counted(() => Assert.Null(LiveCompiler.Build(compilation, CompilerOptions.Default, CancellationToken.None))));
        Assert.Empty(LiveCompiler.Shapes(compilation, CancellationToken.None));
    }

    /// <summary>The shapes come from one place: the object a build writes, the one compiled from the live sources, and the one compiled with the bodies stubbed say the same.</summary>
    [Fact]
    public void Every_fixture_has_the_same_description_built_live_and_stubbed()
    {
        var sources = SourceProject.Folder("tests/Nbpf.Compiler.Fixtures");
        var directory = Directory.CreateTempSubdirectory("nbpf-live-").FullName;
        try
        {
            Assert.Equal(0, Cli.Run(["obj", IlCorpus.FixturesPath, "--out", directory], TextWriter.Null, TextWriter.Null));
            var live = LiveCompiler.Shapes(sources, CancellationToken.None);
            var stubbed = LiveCompiler.Shapes(Stubs.Of(sources, CancellationToken.None).WithAssemblyName("Stubbed"), CancellationToken.None);

            Assert.NotEmpty(live);
            foreach (var (built, shape) in live.Zip(stubbed))
            {
                var file = Path.Combine(directory, built.Name + ".bpf.o");
                var expected = Description(built.Name, File.ReadAllBytes(file));
                Assert.Equal((built.Name, expected), (built.Name, Description(built.Name, built.ObjectFile!)));
                Assert.Equal((shape.Name, expected), (shape.Name, Description(shape.Name, shape.ObjectFile!)));
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Nbpf.SourceGen.ObjectDescription Description(string name, byte[] bytes)
    {
        var description = Nbpf.SourceGen.ObjectDescription.Read(name, bytes);
        // Where a global is in its section is no part of the class, and the string literals of the programs' bodies are no globals of the host's.
        return description.WithGlobals(description.Globals.Select(g => g with { Offset = 0 }));
    }
}
