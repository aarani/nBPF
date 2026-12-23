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
        Assert.Equal(9, lines.Length);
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

    [Fact]
    public void The_target_kernel_decides_which_helpers_are_errors()
    {
        // KtimeGetTaiNs is Linux 6.1: too new for the default target (5.15), fine for 6.1.
        var (code, _, error) = Run("ir", NegativePath, "--type", "HelperTooNew");
        Assert.Equal(1, code);
        Assert.Contains("error NBPF5001: 'bpf_ktime_get_tai_ns' needs Linux 6.1 or later", error);
        Assert.Contains("the target kernel is 5.15", error);

        var (laterCode, _, laterError) = Run("ir", NegativePath, "--type", "HelperTooNew", "--target-kernel", "6.1");
        Assert.Equal(0, laterCode);
        Assert.Equal("", laterError);

        // Which program types may call a helper is only known for the kernels measured: at 6.8 it is a rule.
        var (measuredCode, _, measured) = Run("asm", NegativePath, "--type", "HelperUse", "--target-kernel", "6.8");
        Assert.Equal(1, measuredCode);
        Assert.Equal(["NBPF5002", "NBPF5003", "NBPF5003"], measured.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => System.Text.RegularExpressions.Regex.Match(l, @"NBPF\d+").Value));
        Assert.Contains("Raise the target kernel to 6.18", measured);
    }

    [Theory]
    [InlineData("ir")]
    [InlineData("asm")]
    [InlineData("obj")]
    public void A_target_kernel_that_is_not_a_version_is_a_usage_error(string command)
    {
        var (code, _, error) = Run(command, IlCorpus.FixturesPath, "--target-kernel", "newest");
        Assert.Equal(2, code);
        Assert.Contains("--target-kernel needs a kernel version such as 5.15", error);

        Assert.Equal(2, Run(command, IlCorpus.FixturesPath, "--target-kernel").Code);
    }

    [Fact]
    public void An_unbounded_loop_is_an_error_unless_the_check_is_turned_off()
    {
        var (code, _, error) = Run("ir", NegativePath, "--type", "LoopUnbounded");
        Assert.Equal(1, code);
        Assert.Contains("error NBPF6001: this loop has no bound the compiler can prove", error);
        Assert.Contains("LoopUnbounded.cs(", error);

        var (huge, _, hugeError) = Run("asm", NegativePath, "--type", "LoopHuge");
        Assert.Equal(1, huge);
        Assert.Contains("error NBPF6002: the loops in 'LoopHuge.Run' make the verifier walk about", hugeError);
        Assert.Contains("the biggest loop runs up to 2,000,000 times", hugeError);

        var (offCode, _, offError) = Run("ir", NegativePath, "--type", "LoopUnbounded", "--no-loop-check");
        Assert.Equal(0, offCode);
        Assert.Equal("", offError);

        // Together with the target kernel, in either order.
        Assert.Equal(0, Run("ir", NegativePath, "--type", "LoopHuge", "--no-loop-check", "--target-kernel", "6.8").Code);
        Assert.Equal(0, Run("ir", NegativePath, "--type", "LoopHuge", "--target-kernel", "6.8", "--no-loop-check").Code);
    }

    [Fact]
    public void The_default_target_5_15_refuses_a_helper_its_kernel_refuses_and_the_option_lets_the_kernel_decide()
    {
        // bpf_redirect_peer is not for XDP on 5.15, 6.8 or 6.18 alike (the probe files under eng/helper-probes).
        var (code, _, error) = Run("ir", NegativePath, "--type", "RefusedHelper");
        Assert.Equal(1, code);
        Assert.Contains("error NBPF5002: 'bpf_redirect_peer' cannot be called from Xdp programs", error);
        Assert.Contains("5.15.227-nbpf", error);

        Assert.Equal(0, Run("ir", NegativePath, "--type", "RefusedHelper", "--no-helper-check").Code);

        // A program that needs a newer kernel to call a helper says which: XDP gets bpf_get_current_pid_tgid only from 6.18.
        var (newer, _, newerError) = Run("ir", NegativePath, "--type", "HelperUse");
        Assert.Equal(1, newer);
        Assert.Contains("NBPF5003", newerError);
        Assert.Contains("Raise the target kernel to 6.18", newerError);
    }
}
