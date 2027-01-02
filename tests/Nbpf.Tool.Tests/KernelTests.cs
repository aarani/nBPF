using System.Text;
using System.Text.RegularExpressions;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Tests;

public class KernelTests
{
    private static readonly KernelList List = KernelList.Default;

    private static string[] Releases(string spec, bool compiled, string? target = null) =>
        [.. KernelSelection.Select(List, spec, compiled, target is null ? null : Version.Parse(target)).Select(k => k.SeriesName)];

    // ------------------------------------------------------------ one list, which KERNELS.md, the workflow and the tool agree on

    [Fact]
    public void The_tool_has_the_list_and_the_pins_of_the_checkout()
    {
        var checkout = KernelList.Parse(Repository.Text("eng/supported-kernels.tsv"), Repository.Text("eng/kernel/versions.tsv"));

        Assert.Equal(checkout.Supported, List.Supported);
        Assert.Equal(checkout.Pinned, List.Pinned);
    }

    [Fact]
    public void KERNELS_md_says_of_each_series_what_the_list_says()
    {
        var table = new Dictionary<string, Support>();
        foreach (Match row in Regex.Matches(Repository.Text("KERNELS.md"), @"^\| (?<series>[0-9][0-9., ]*?) \| (?<loader>[^|]+?) \| (?<compiled>[^|]+?) \|$", RegexOptions.Multiline))
        {
            Assert.Equal("supported", row.Groups["loader"].Value);
            var support = row.Groups["compiled"].Value == "supported" ? Support.Compiled : Support.Loader;
            foreach (var series in row.Groups["series"].Value.Split(',', StringSplitOptions.TrimEntries))
                table.Add(series, support);
        }

        Assert.Equal(
            List.Supported.Select(k => (k.SeriesName, k.Support!.Value)),
            table.OrderBy(t => Version.Parse(t.Key)).Select(t => (t.Key, t.Value)));
    }

    [Fact]
    public void Live_kernels_boots_the_pinned_release_of_each_series_and_runs_the_compiled_programs_where_they_are_supported()
    {
        var workflow = Repository.Text(".github/workflows/live-kernels.yml");
        var booted = Regex.Matches(workflow, @"^ +- kernel: ""?(?<release>[0-9.]+)""?\n +compiler-tests: (?<compiled>true|false)$", RegexOptions.Multiline)
            .Select(m => (Release: m.Groups["release"].Value, Compiled: m.Groups["compiled"].Value == "true"))
            .ToList();

        Assert.Equal(List.Supported.Select(k => (k.Release, k.Support == Support.Compiled)), booted);
    }

    [Fact]
    public void The_arm64_kernels_the_workflow_builds_are_those_of_the_supported_series()
    {
        var workflow = Repository.Text(".github/workflows/live-kernels.yml");
        var line = Assert.Single(Regex.Matches(workflow, @"^ +arm64: \[(?<list>[^\]]+)\]$", RegexOptions.Multiline));

        Assert.Equal(
            List.Supported.Select(k => k.Release),
            line.Groups["list"].Value.Split(',', StringSplitOptions.TrimEntries).Select(v => v.Trim('"')));
    }

    [Fact]
    public void A_series_of_which_nothing_is_pinned_is_an_error()
    {
        Assert.Throws<FormatException>(() => KernelList.Parse("5.4 loader", "6.1.1 abc"));
    }

    // ------------------------------------------------------------ the choice

    [Fact]
    public void All_is_every_series_that_is_supported_for_what_is_run()
    {
        Assert.Equal(["5.4", "5.10", "5.15", "6.1", "6.6", "6.12", "6.18", "7.3", "7.4"], Releases("all", compiled: false, target: "5.4"));
        Assert.Equal(["5.15", "6.1", "6.6", "6.12", "6.18", "7.3", "7.4"], Releases("all", compiled: true));
    }

    [Fact]
    public void A_project_that_targets_a_newer_kernel_is_not_run_on_older_ones()
    {
        Assert.Equal(["6.6", "6.12", "6.18", "7.3", "7.4"], Releases("all", compiled: true, target: "6.2"));
    }

    [Theory]
    [InlineData(null, "5.15")]
    [InlineData("6.1", "6.1")]
    [InlineData("6.2", "6.6")]
    public void The_target_is_the_oldest_supported_series_it_loads_on(string? target, string series)
    {
        Assert.Equal([series], Releases("target", compiled: true, target));
    }

    [Fact]
    public void Kernels_are_named_by_series_or_release()
    {
        Assert.Equal(["6.1", "7.4", "6.8"], Releases("6.1,7.4,6.8.12,6.1.196", compiled: true));
        Assert.Throws<ToolException>(() => Releases("9.9", compiled: true));
        Assert.Throws<ToolException>(() => Releases("all", compiled: true, target: "9.0"));
    }

    // ------------------------------------------------------------ the recipe

    [Fact]
    public void The_recipe_is_the_checkouts_build_script_fragments_and_pins()
    {
        var files = Directory.GetFiles(Repository.PathOf("eng/kernel"), "*.config")
            .Append(Repository.PathOf("eng/kernel/versions.tsv"))
            .Append(Repository.PathOf("eng/build-kernel.sh"))
            .Select(path => (Path.GetRelativePath(Repository.Root, path).Replace('\\', '/'), File.ReadAllBytes(path)));

        Assert.Equal(Recipe.Hash(files), Recipe.Current);
        Assert.Matches("^[0-9a-f]{16}$", Recipe.Current);
    }

    [Fact]
    public void The_recipe_does_not_depend_on_line_ends_or_order_and_does_on_names_and_content()
    {
        string Hash(params (string, string)[] files) => Recipe.Hash(files.Select(f => (f.Item1, Encoding.UTF8.GetBytes(f.Item2))));

        Assert.Equal(Hash(("a", "1\n2\n"), ("b", "3")), Hash(("b", "3"), ("a", "1\r\n2\r\n")));
        Assert.NotEqual(Hash(("a", "1")), Hash(("a", "2")));
        Assert.NotEqual(Hash(("a", "1")), Hash(("b", "1")));
        Assert.Equal($"6.1.196-arm64-{Recipe.Current}", Recipe.Tag("6.1.196", GuestArchitecture.Arm64));
    }
}
