using Nbpf.Tool.Kernels;
using Nbpf.Tool.Projects;

namespace Nbpf.Tool.Tests;

public class ProjectTests
{
    private static ProjectFacts Project(string name, bool test = false, string[]? references = null, string[]? objects = null, string? target = null) =>
        new(
            Path.GetFullPath(name), test, false, Path.GetFullPath(name + ".dll"), "net10.0", objects is not null,
            [.. (references ?? []).Select(Path.GetFullPath)], objects ?? [], objects is null ? null : "compiler", target is null ? null : Version.Parse(target));

    [Fact]
    public void A_test_project_verifies_and_targets_what_the_programs_it_references_do()
    {
        var facts = new[]
        {
            Project("Tests.csproj", test: true, references: ["Glue.csproj"]),
            Project("Glue.csproj", references: ["Kernel.csproj", "Old.csproj"]),
            Project("Kernel.csproj", objects: ["a.bpf.o"], target: "6.1"),
            Project("Old.csproj", objects: ["b.bpf.o"]),
        }.ToDictionary(p => p.Path);

        var workload = ProjectInspector.Collect(facts, [Path.GetFullPath("Tests.csproj")]);

        Assert.Equal(["a.bpf.o", "b.bpf.o"], workload.Programs.Select(p => p.Path));
        Assert.Equal([new Version(6, 1), KernelSelection.DefaultTarget], workload.Programs.Select(p => p.Target));
        Assert.Equal(new Version(6, 1), workload.Target);
        Assert.Equal(new Version(6, 1), Assert.Single(workload.Tests).Target);
    }

    [Fact]
    public void A_project_that_is_no_test_project_has_no_tests_and_one_without_programs_targets_nothing()
    {
        var facts = new[] { Project("App.csproj"), Project("Loader.Tests.csproj", test: true) }.ToDictionary(p => p.Path);

        var workload = ProjectInspector.Collect(facts, [.. facts.Keys]);

        Assert.Empty(workload.Programs);
        Assert.Equal(new Version(0, 0), Assert.Single(workload.Tests).Target);
    }

    [Fact]
    public void A_directory_is_its_solution_or_every_project_under_it()
    {
        using var directory = new TemporaryDirectory();
        directory.Write("b/B.csproj", "<Project/>");
        directory.Write("a/A.fsproj", "<Project/>");
        directory.Write("a/obj/Generated.csproj", "<Project/>");

        Assert.Equal(["A.fsproj", "B.csproj"], ProjectInspector.Resolve(directory.Path).Select(Path.GetFileName));

        directory.Write("All.slnx", "<Solution/>");
        Assert.Equal("All.slnx", Path.GetFileName(Assert.Single(ProjectInspector.Resolve(directory.Path))));
        Assert.Throws<ToolException>(() => ProjectInspector.Resolve(directory.Write("readme.txt", "")));
        Assert.Throws<ToolException>(() => ProjectInspector.Resolve(Path.Combine(directory.Path, "nothing")));
    }

    [Fact]
    public void The_newest_framework_the_guest_runs_is_chosen()
    {
        Assert.Equal("net10.0", ProjectInspector.Newest(["net8.0", "net10.0", "net11.0", "netstandard2.0", "net48"]));
        Assert.Null(ProjectInspector.Newest(["net11.0", "net48"]));
    }
}

public class TestingPlatformProjectTests
{
    [Theory]
    [InlineData(true, false, "Library", true, true, false)] // a VSTest project
    [InlineData(false, true, "Exe", false, true, true)] // MSTest, xunit v3 or TUnit without Microsoft.NET.Test.Sdk, which says nothing of being a test project
    [InlineData(true, true, "Exe", true, true, false)] // both: the SDK's test host is there, and vstest runs it
    [InlineData(true, true, "Exe", false, true, true)]
    [InlineData(false, true, "Library", false, false, false)] // a library that has the platform among its references
    [InlineData(false, false, "Exe", false, false, false)] // an application
    public void A_test_project_and_its_runner_are_told_by_what_MSBuild_and_the_output_say(
        bool testProject, bool platform, string outputType, bool testHost, bool isTest, bool runsItself)
    {
        Assert.Equal((isTest, runsItself), ProjectInspector.Classify(testProject, platform, outputType, testHost));
    }

    [Fact]
    public void A_built_assembly_is_told_by_what_is_beside_it()
    {
        using var directory = new TemporaryDirectory();
        var assembly = directory.Write("T.dll", "");
        Assert.False(ProjectInspector.OfAssembly(assembly, new Version(0, 0)).TestingPlatform);

        directory.Write("Microsoft.Testing.Platform.dll", "");
        var platform = ProjectInspector.OfAssembly(assembly, new Version(0, 0));
        Assert.Equal((true, false), (platform.TestingPlatform, platform.TrxReport));

        directory.Write("Microsoft.Testing.Extensions.TrxReport.dll", "");
        Assert.True(ProjectInspector.OfAssembly(assembly, new Version(0, 0)).TrxReport);

        directory.Write("testhost.dll", "");
        Assert.False(ProjectInspector.OfAssembly(assembly, new Version(0, 0)).TestingPlatform);
    }

    [Theory]
    [InlineData("", new string[0])]
    [InlineData("  --timeout 5m   --report-trx ", new[] { "--timeout", "5m", "--report-trx" })]
    [InlineData("--filter \"Name=a b\" --x \"\"", new[] { "--filter", "Name=a b", "--x", "" })]
    public void The_arguments_a_project_gives_its_test_application_are_split_as_a_command_line_is(string line, string[] arguments)
    {
        Assert.Equal(arguments, ProjectInspector.SplitArguments(line));
    }
}
