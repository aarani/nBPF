using System.Text.RegularExpressions;
using System.Xml.Linq;
using Nbpf.Tool.Guest;
using Nbpf.Tool.Kernels;
using Nbpf.Tool.Projects;
using Nbpf.Tool.Qemu;

namespace Nbpf.Tool.Run;

/// <summary>A test that failed.</summary>
internal sealed record FailedTest(string Name, string Message, string StackTrace);

/// <summary>The tests of one assembly on one kernel.</summary>
internal sealed record TestResult(string Name, int Passed, int Failed, int Skipped, IReadOnlyList<FailedTest> Failures, string? Error);

/// <summary>What the verify step said on one kernel.</summary>
/// <param name="Accepted">The objects the kernel took.</param>
/// <param name="Objects">The objects it was given.</param>
/// <param name="Refusals">The errors, in the form MSBuild reads, each naming the kernel.</param>
internal sealed record VerifyResult(int Accepted, int Objects, IReadOnlyList<string> Refusals, string? Error);

/// <summary>How one kernel turned out.</summary>
internal sealed partial class KernelReport
{
    public required string Release { get; init; }

    public required GuestArchitecture Architecture { get; init; }

    public required Accelerator Accelerator { get; init; }

    public TimeSpan Duration { get; set; }

    public VerifyResult? Verify { get; set; }

    public List<TestResult> Tests { get; } = [];

    /// <summary>What went wrong beyond a refusal or a failed test: no boot, a timeout, a module that did not load.</summary>
    public List<string> Errors { get; } = [];

    /// <summary>What was left out on this kernel, and why.</summary>
    public List<string> Notes { get; } = [];

    public bool Passed => Errors.Count == 0
        && (Verify is null || (Verify.Refusals.Count == 0 && Verify.Error is null))
        && Tests.All(t => t.Failed == 0 && t.Error is null);

    /// <summary>Whether anything was verified or tested on this kernel, or failed to be: not on one older than all that was to run is built for.</summary>
    public bool Ran => Verify is not null || Tests.Count > 0 || Errors.Count > 0;

    private string Result => !Ran ? "not run" : Passed ? "passed" : "FAILED";

    [GeneratedRegex(@"(^|:\s)error [A-Z]+[0-9]+:")]
    private static partial Regex ErrorLine();

    [GeneratedRegex(@"^verified .*: \d+ program\(s\) accepted by kernel ")]
    private static partial Regex Accepted();

    /// <summary>Reads what the guest sent back for a job made of <paramref name="programs"/> and <paramref name="tests"/>.</summary>
    public static void Read(KernelReport report, MachineOutcome outcome, GuestPlan plan, IReadOnlyList<ProgramObject> programs, IReadOnlyList<TestAssembly> tests)
    {
        var kernel = $"Linux {report.Release}";
        report.Errors.AddRange(outcome.Problems.Select(p => "the guest: " + p.TrimEnd()));
        if (outcome.TimedOut)
            report.Errors.Add("the machine did not finish in time and was stopped (--timeout gives it more)");
        else if (!outcome.Done)
            report.Errors.Add($"the machine ended without results (QEMU's exit code {outcome.QemuExitCode})" + (outcome.QemuErrors.Length > 0 ? ": " + outcome.QemuErrors : ""));

        var verifySteps = plan.Job.Steps.Where(s => s.Name.StartsWith(GuestJob.VerifyStep, StringComparison.Ordinal)).ToList();
        if (verifySteps.Count > 0)
        {
            var accepted = 0;
            var refusals = new List<string>();
            string? error = null;
            foreach (var planned in verifySteps)
            {
                var step = outcome.Steps.FirstOrDefault(s => s.Name == planned.Name);
                var lines = step?.Text.Split('\n').Select(l => l.TrimEnd('\r')).ToList() ?? [];
                accepted += lines.Count(l => Accepted().IsMatch(l));
                var found = lines.Where(l => ErrorLine().IsMatch(l) || l.StartsWith("nbpf-compiler: ", StringComparison.Ordinal)).ToList();
                refusals.AddRange(found.Select(l => l.StartsWith("nbpf-compiler: ", StringComparison.Ordinal)
                    ? $"dotnet-nbpf : error NBPFQEMU1: {l["nbpf-compiler: ".Length..]} [{kernel}]"
                    : $"{l} [{kernel}]"));

                // A step that failed with no refusal to show, or never ended, failed for a reason of its own: show what it said.
                if (step?.ExitCode is null || (step.ExitCode != 0 && found.Count == 0))
                    error = $"the verify step {(step?.ExitCode is { } code ? $"ended with exit code {code}" : "did not finish")}" + Tail(step?.Text);
            }

            report.Verify = new VerifyResult(accepted, programs.Count, refusals, error);
        }

        for (var i = 0; i < tests.Count; i++)
        {
            var name = GuestJob.TestStep(i);
            if (plan.Job.Steps.All(s => s.Name != name))
                continue;
            var step = outcome.Steps.FirstOrDefault(s => s.Name == name);
            var trx = outcome.Files
                .Where(f => f.Key.StartsWith(name + "/", StringComparison.Ordinal) && f.Key.EndsWith(".trx", StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Value)
                .ToList();
            report.Tests.Add(ReadTests(tests[i], step, trx));
        }
    }

    private static TestResult ReadTests(TestAssembly test, StepOutcome? step, IReadOnlyList<byte[]> reports)
    {
        int passed = 0, failed = 0, skipped = 0;
        var failures = new List<FailedTest>();
        foreach (var report in reports)
        {
            var document = XDocument.Load(new MemoryStream(report));
            XNamespace ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
            foreach (var result in document.Descendants(ns + "UnitTestResult"))
            {
                switch (result.Attribute("outcome")?.Value)
                {
                    case "Passed":
                        passed++;
                        break;
                    case "NotExecuted":
                        skipped++;
                        break;
                    default:
                        failed++;
                        var info = result.Element(ns + "Output")?.Element(ns + "ErrorInfo");
                        failures.Add(new FailedTest(
                            result.Attribute("testName")?.Value ?? "?",
                            info?.Element(ns + "Message")?.Value ?? "",
                            info?.Element(ns + "StackTrace")?.Value ?? ""));
                        break;
                }
            }
        }

        // A Testing Platform application without the TRX extension writes no report: its counts are in the summary it prints.
        var summary = test.TestingPlatform && reports.Count == 0 && step is not null ? PlatformSummary(step.Text) : null;
        if (summary is { } counted)
            (passed, failed, skipped) = counted;

        string? error = null;
        if (step?.ExitCode is null)
            error = "the tests did not finish" + Tail(step?.Text);
        else if (step.ExitCode != 0 && failed == 0)
            error = $"the test run ended with exit code {step.ExitCode}" + Tail(step.Text);
        else if (passed + failed + skipped == 0)
            error = "no test ran" + Tail(step.Text);
        else if (failed > 0 && failures.Count == 0)
            error = "what the failed run printed" + Tail(step.Text);

        return new TestResult(test.Name, passed, failed, skipped, failures, error);
    }

    [GeneratedRegex(@"\x1B\[[0-9;]*m")]
    private static partial Regex Colour();

    [GeneratedRegex(@"^Test run summary:.*\n +total: \d+\n +failed: (?<failed>\d+)\n +succeeded: (?<passed>\d+)\n +skipped: (?<skipped>\d+)", RegexOptions.Multiline)]
    private static partial Regex Summary();

    /// <summary>The counts of Microsoft.Testing.Platform's summary, the last one printed, or null when there is none.</summary>
    internal static (int Passed, int Failed, int Skipped)? PlatformSummary(string output)
    {
        var match = Summary().Matches(Colour().Replace(output, "").Replace("\r\n", "\n")).LastOrDefault();
        int Count(string name) => int.Parse(match!.Groups[name].Value, System.Globalization.CultureInfo.InvariantCulture);
        return match is null ? null : (Count("passed"), Count("failed"), Count("skipped"));
    }

    private static string Tail(string? text)
    {
        var lines = (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(30).Select(l => "    " + l.TrimEnd()).ToList();
        return lines.Count == 0 ? "" : ":\n" + string.Join('\n', lines);
    }

    /// <summary>The kernel's section of the report.</summary>
    public void Write(TextWriter output)
    {
        output.WriteLine($"== Linux {Release} ({Architecture.Name()}, {Accelerator.Name()}), {Duration.TotalSeconds:0} s: {Result}");
        foreach (var note in Notes)
            output.WriteLine($"  {note}");

        if (Verify is not null)
        {
            output.WriteLine($"  verify: {Verify.Accepted} of {Verify.Objects} object(s) accepted");
            foreach (var refusal in Verify.Refusals)
                output.WriteLine(refusal);
            if (Verify.Error is not null)
                output.WriteLine($"  error: {Verify.Error}");
        }

        foreach (var test in Tests)
        {
            var counts = $"{test.Passed} passed, {test.Failed} failed, {test.Skipped} skipped";
            output.WriteLine($"  tests {test.Name}: {counts}");
            foreach (var failure in test.Failures)
            {
                output.WriteLine($"  failed: {failure.Name} [Linux {Release}]");
                foreach (var line in (failure.Message + "\n" + failure.StackTrace).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    output.WriteLine("    " + line.TrimEnd());
            }

            if (test.Error is not null)
                output.WriteLine($"  error: {test.Error}");
        }

        foreach (var error in Errors)
            output.WriteLine($"  error: {error}");
    }

    /// <summary>One line a kernel, after every kernel has run.</summary>
    public static void WriteSummary(IReadOnlyList<KernelReport> reports, TextWriter output)
    {
        output.WriteLine();
        output.WriteLine($"{"Linux",-10} {"arch",-7} {"verify",-14} {"tests",-34} {"time",6}  result");
        foreach (var report in reports)
        {
            var verify = report.Verify is { } v ? $"{v.Accepted}/{v.Objects} accepted" : "-";
            var tests = report.Tests.Count > 0
                ? $"{report.Tests.Sum(t => t.Passed)} passed, {report.Tests.Sum(t => t.Failed)} failed, {report.Tests.Sum(t => t.Skipped)} skipped"
                : "-";
            output.WriteLine($"{report.Release,-10} {report.Architecture.Name(),-7} {verify,-14} {tests,-34} {report.Duration.TotalSeconds,4:0} s  {report.Result}");
        }
    }
}
