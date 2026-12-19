using Xunit;

namespace Nbpf.Compiler.Tests;

public class IrCommandTests
{
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void Ir_prints_the_object_and_its_functions_and_succeeds_on_a_valid_program()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "XdpDrop");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("object Nbpf.Compiler.Fixtures.XdpDrop  license GPL", output);
        Assert.Contains("map drops: array<uint, ulong>, max_entries 1", output);
        Assert.Contains("global BlockedPort: ushort (readonly) = 13132", output);
        Assert.Contains("func XdpDrop.Filter(%0: ptr) -> i32  [xdp, section xdp]", output);
        Assert.Contains("refine.nonnull", output);
    }

    [Fact]
    public void Ir_reports_errors_in_msbuild_format_on_stderr_and_exits_1()
    {
        var (code, _, error) = Run("ir", NegativePath, "--type", "NullChecks");

        Assert.Equal(1, code);
        var lines = error.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(7, lines.Length);
        Assert.All(lines, l => Assert.Matches(@"NullChecks\.cs\(\d+,\d+\): error NBPF1001: possible null dereference", l));
    }

    [Fact]
    public void Ir_can_be_narrowed_to_one_method()
    {
        var (code, output, _) = Run("ir", IlCorpus.FixturesPath, "--type", "XdpDrop", "--method", "Filter");

        Assert.Equal(0, code);
        Assert.Equal(1, output.Split('\n').Count(l => l.StartsWith("func ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Ir_usage_errors_exit_2_and_unreadable_input_exits_1()
    {
        Assert.Equal(2, Run("ir").Code);
        Assert.Equal(2, Run("ir", "a.dll", "b.dll").Code);
        Assert.Equal(2, Run("ir", "a.dll", "--bogus").Code);
        Assert.Equal(1, Run("ir", Path.Combine(AppContext.BaseDirectory, "missing.dll")).Code);
        Assert.Equal(1, Run("ir", Path.Combine(AppContext.BaseDirectory, "Oracles", "XdpDrop.bpf.o")).Code);
    }

    [Fact]
    public void An_assembly_with_no_BPF_objects_compiles_to_nothing_and_succeeds()
    {
        var (code, output, error) = Run("ir", typeof(Nbpf.Kernel.Atomic).Assembly.Location);

        Assert.Equal(0, code);
        Assert.Equal("", output);
        Assert.Equal("", error);
    }
}
