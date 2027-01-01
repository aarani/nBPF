using System.Buffers.Binary;
using System.Text;
using Nbpf.Tool.Guest;
using Nbpf.Tool.Kernels;
using Nbpf.Tool.Projects;
using Nbpf.Tool.Qemu;
using Nbpf.Tool.Run;

namespace Nbpf.Tool.Tests;

public class ReportTests
{
    private static readonly ProgramObject[] Programs =
    [
        new("/p/Counter.bpf.o", new Version(5, 15), "/c/Nbpf.Compiler.dll"),
        new("/p/Firewall.bpf.o", new Version(5, 15), "/c/Nbpf.Compiler.dll"),
    ];

    private static readonly TestAssembly[] Tests = [new("Tests", "/p/Tests.dll", new Version(5, 15), false)];

    private static string Trx(params (string Name, string Outcome)[] results) =>
        "<?xml version=\"1.0\"?><TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\"><Results>"
        + string.Concat(results.Select(r =>
            $"<UnitTestResult testName=\"{r.Name}\" outcome=\"{r.Outcome}\">"
            + (r.Outcome == "Failed" ? "<Output><ErrorInfo><Message>Assert.Equal() Failure</Message><StackTrace>at T() in /p/T.cs:line 9</StackTrace></ErrorInfo></Output>" : "")
            + "</UnitTestResult>"))
        + "</Results></TestRun>";

    private static (KernelReport Report, string Text) Read(string verify, int? verifyExit, string? trx, int testExit = 0, bool done = true)
    {
        var plan = GuestJob.Create(Programs, Tests, new RunOptions(), new ToolDirectories("/tool", "/vstest"), p => p);
        var outcome = new MachineOutcome { Done = done };
        outcome.Step("verify").Output.Write(Encoding.UTF8.GetBytes(verify));
        outcome.Step("verify").ExitCode = verifyExit;
        outcome.Step("tests-0").ExitCode = testExit;
        if (trx is not null)
            outcome.Files["tests-0/results.trx"] = Encoding.UTF8.GetBytes(trx);

        var report = new KernelReport { Release = "5.15.227", Architecture = GuestArchitecture.X64, Accelerator = Accelerator.Kvm };
        KernelReport.Read(report, outcome, plan, Programs, Tests);
        var text = new StringWriter();
        report.Write(text);
        return (report, text.ToString());
    }

    private const string BothAccepted = "verified Counter.bpf.o: 1 program(s) accepted by kernel 5.15.227-nbpf\nverified Firewall.bpf.o: 1 program(s) accepted by kernel 5.15.227-nbpf\n";

    [Fact]
    public void A_kernel_that_takes_every_object_and_passes_every_test_passes()
    {
        var (report, text) = Read(BothAccepted, 0, Trx(("A", "Passed"), ("B", "NotExecuted")));

        Assert.True(report.Passed);
        Assert.Equal((2, 2), (report.Verify!.Accepted, report.Verify.Objects));
        Assert.Equal((1, 0, 1), (report.Tests[0].Passed, report.Tests[0].Failed, report.Tests[0].Skipped));
        Assert.Contains("passed", text.Split('\n')[0]);
    }

    [Fact]
    public void A_refusal_is_an_error_at_the_line_and_names_the_kernel()
    {
        var verify = "verified Counter.bpf.o: 1 program(s) accepted by kernel 5.15.227-nbpf\n"
            + @"C:\src\Firewall.cs(12,9): error NBPF7001: a map value is used without a null check." + "\n"
            + "nbpf-compiler: Other: the kernel says no\n";

        var (report, text) = Read(verify, 1, Trx(("A", "Passed")));

        Assert.False(report.Passed);
        Assert.Equal(
            [
                @"C:\src\Firewall.cs(12,9): error NBPF7001: a map value is used without a null check. [Linux 5.15.227]",
                "dotnet-nbpf : error NBPFQEMU1: Other: the kernel says no [Linux 5.15.227]",
            ],
            report.Verify!.Refusals);
        Assert.Contains("1 of 2 object(s) accepted", text);
        Assert.Contains("FAILED", text);
    }

    [Fact]
    public void A_failed_test_is_shown_with_its_message()
    {
        var (report, text) = Read(BothAccepted, 0, Trx(("Drops_it", "Failed"), ("Passes_it", "Passed")), testExit: 1);

        Assert.False(report.Passed);
        Assert.Equal("Drops_it", Assert.Single(report.Tests[0].Failures).Name);
        Assert.Contains("failed: Drops_it [Linux 5.15.227]", text);
        Assert.Contains("Assert.Equal() Failure", text);
        Assert.Null(report.Tests[0].Error);
    }

    [Theory]
    [InlineData(null, 1, "ended with exit code 1")]
    [InlineData(null, 0, "no test ran")]
    public void A_run_that_says_nothing_of_any_test_does_not_pass(string? trx, int exit, string says)
    {
        var (report, _) = Read(BothAccepted, 0, trx, testExit: exit);

        Assert.False(report.Passed);
        Assert.Contains(says, report.Tests[0].Error);
    }

    [Fact]
    public void A_machine_that_ends_without_results_or_a_step_that_fails_without_a_refusal_does_not_pass()
    {
        var (report, text) = Read("Unhandled exception\n", null, null, done: false);

        Assert.False(report.Passed);
        Assert.Contains("ended without results", report.Errors[0]);
        Assert.Contains("did not finish", report.Verify!.Error);
        Assert.Contains("Unhandled exception", text);

        var (crashed, _) = Read("Unhandled exception\n", 134, Trx(("A", "Passed")));
        Assert.False(crashed.Passed);
        Assert.Contains("exit code 134", crashed.Verify!.Error);
    }

    [Fact]
    public void The_summary_has_a_line_for_each_kernel()
    {
        var (report, _) = Read(BothAccepted, 0, Trx(("A", "Passed")));
        var text = new StringWriter();

        KernelReport.WriteSummary([report], text);

        Assert.Matches(@"5\.15\.227\s+x86_64\s+2/2 accepted\s+1 passed, 0 failed, 0 skipped\s+0 s\s+passed", text.ToString());
    }
}
