namespace Nbpf.Playground.Tests;

public class SessionTests
{
    public static TheoryData<string> Chapters => new("Hello", "Counter", "Events", "Family", "Firewall", "Packets", "Timing", "Debugging");

    private static PlaygroundSession Open(Dictionary<string, string> files) => new(Workspace.References.Value, Workspace.Work(), files);

    private static string Describe(IEnumerable<Problem> problems) => string.Join("\n", problems.Select(p => $"{p.Path}({p.Range.Line + 1}): {p.Code} {p.Message}"));

    [Theory]
    [MemberData(nameof(Chapters))]
    public async Task Every_chapter_of_the_tutorial_builds_with_its_application(string chapter)
    {
        var result = await Open(Workspace.Chapter(chapter)).CheckAsync();

        Assert.True(result.Problems.All(p => p.Severity != "error"), Describe(result.Problems));
        Assert.Equal(9, result.Objects.Count); // one for each chapter, and the firewall of the how-to page on running as a service
    }

    [Fact]
    public async Task An_error_with_no_place_in_the_source_is_shown_at_the_top_of_its_project()
    {
        var files = Workspace.Chapter("Counter");
        files["Host/Program.cs"] = "// " + files["Host/Program.cs"].Replace("\n", "\n// ");

        var result = await Open(files).CheckAsync();

        // No entry point: the C# compiler says so of the assembly, not of a line.
        var problem = Assert.Single(result.Problems, p => p.Severity == "error");
        Assert.True(problem is { Code: "CS5001", Path: "Host/Program.cs" } && problem.Range.Line == 0, Describe(result.Problems));
    }

    [Fact]
    public async Task An_error_found_only_when_the_kernel_assembly_is_written_is_shown()
    {
        // A name is C# at any length, and metadata holds 1024 bytes of one.
        var source = string.Join('\n',
            "public static class Late",
            "{",
            $"    public static int {new string('a', 1100)};",
            "}");

        var result = await Open(new Dictionary<string, string> { ["Kernel/Late.cs"] = source }).CheckAsync();

        var problem = Assert.Single(result.Problems, p => p.Severity == "error");
        Assert.True(problem is { Code: "CS7013", Path: "Kernel/Late.cs" } && problem.Range.Line == 2, Describe(result.Problems));
    }

    [Fact]
    public async Task What_the_skeleton_generator_refuses_is_a_problem_of_the_application()
    {
        // The object's FlowKey is not public, so the application writes its own, and gets the order of the fields wrong.
        var kernel = string.Join('\n',
            "using Nbpf.Kernel;",
            "",
            "struct FlowKey",
            "{",
            "    public uint Source;",
            "    public uint Destination;",
            "}",
            "",
            "[BpfObject(License = \"GPL\")]",
            "public static partial class Flows",
            "{",
            "    [MaxEntries(16)] static HashMap<FlowKey, ulong> counts;",
            "",
            "    [Tracepoint(\"sched\", \"sched_process_exec\")]",
            "    public static int OnExec(TracepointContext ctx)",
            "    {",
            "        FlowKey key = default;",
            "        key.Source = (uint)Bpf.GetCurrentUidGid();",
            "        counts.Update(key, 1);",
            "        return 0;",
            "    }",
            "}");
        var host = string.Join('\n',
            "Console.WriteLine(typeof(FlowKey));",
            "",
            "public struct FlowKey",
            "{",
            "    public uint Destination;",
            "    public uint Source;",
            "}");

        var result = await Open(new Dictionary<string, string> { ["Kernel/Flows.cs"] = kernel, ["Host/Program.cs"] = host }).CheckAsync();

        var problem = Assert.Single(result.Problems, p => p.Severity == "error");
        Assert.True(problem is { Code: "NBPFGEN002", Path: "Host/Program.cs" } && problem.Range.Line == 2, Describe(result.Problems));
    }
}
