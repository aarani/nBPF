// SPDX-License-Identifier: GPL-2.0-only
// Sums up what .github/workflows/rhel8-kernel.yml measured on the stock RHEL 8 kernel, and says whether it measured it:
//
//   dotnet run eng/rhel8-report.cs -- artifacts/rhel8/results
//
// The directory holds, for each run in the guest (loader, compiler, probes), its TRX file, console log and kernel
// log, and the helper probe file under helper-probes/; and, for each test the workflow runs alone because it panics
// the kernel (panic-<test>), the console log, and the others only where the guest got to the end. The summary goes
// to standard output and, on GitHub, to the step summary. It exits 1 only if the measurement did not happen:
// something is missing, or a suite did not run to its end. Failed tests, and a test that panics the kernel where one
// was expected to, are the result, not an error.
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var results = args.Length == 1 ? args[0] : throw new ArgumentException("usage: rhel8-report.cs <results directory>");
XNamespace trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
var missing = new List<string>();
var summary = new StringBuilder();

var probes = Directory.Exists(Path.Combine(results, "helper-probes"))
    ? Directory.GetFiles(Path.Combine(results, "helper-probes"), "*.txt").Where(f => new FileInfo(f).Length > 0).ToArray()
    : [];
if (probes.Length != 1)
    missing.Add($"the helper probe file: {probes.Length} under helper-probes/");

// The guest says which kernel it booted on its console (eng/qemu-init.sh).
var release = Directory.GetFiles(results, "*.console.log")
    .SelectMany(File.ReadLines)
    .Select(line => Regex.Match(line, @"nbpf guest: kernel (\S+)"))
    .FirstOrDefault(match => match.Success)?.Groups[1].Value;
if (release is null)
    missing.Add("the kernel's release: no guest reported one");

summary.AppendLine($"## Stock RHEL 8 kernel: {release ?? "did not boot"}").AppendLine();
summary.AppendLine("| Suite | Passed | Failed | Skipped |").AppendLine("|---|---|---|---|");
var failures = new StringBuilder();

foreach (var (run, suite) in new[] { ("loader", "Loader"), ("compiler", "Compiled programs"), ("probes", "Helper probe dump") })
{
    var dmesg = Path.Combine(results, run + ".dmesg.log");
    if (!File.Exists(dmesg) || new FileInfo(dmesg).Length == 0)
        missing.Add($"{run}: the guest's kernel log");

    var file = Path.Combine(results, run + ".trx");
    if (!File.Exists(file))
    {
        var panicked = Panic(run);
        missing.Add($"{run}: the test results (the suite did not end)" + (panicked is null ? "" : $": {panicked}"));
        summary.AppendLine($"| {suite} | did not run to its end | | |");
        continue;
    }

    var document = XDocument.Load(file);
    var tests = document.Descendants(trx + "UnitTestResult")
        .Select(r => (Name: (string)r.Attribute("testName")!, Outcome: (string)r.Attribute("outcome")!))
        .ToList();
    var passed = tests.Count(t => t.Outcome == "Passed");
    var skipped = tests.Count(t => t.Outcome == "NotExecuted");
    var failed = tests.Where(t => t.Outcome is not ("Passed" or "NotExecuted")).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
    summary.AppendLine($"| {suite} | {passed} | {failed.Count} | {skipped} |");

    // A test host that crashed or hung still leaves a TRX file, of the tests that had finished.
    var aborted = document.Descendants(trx + "RunInfo")
        .Where(info => (string?)info.Attribute("outcome") == "Error")
        .Select(info => info.Value.Trim())
        .FirstOrDefault(text => Regex.IsMatch(text, "aborted|crashed|catastrophic", RegexOptions.IgnoreCase));
    if (aborted is not null)
        missing.Add($"{run}: the run was aborted: {aborted}");
    if (tests.Count == 0)
        missing.Add($"{run}: no test ran");

    if (failed.Count > 0)
    {
        failures.AppendLine().AppendLine($"### Failed: {suite}").AppendLine();
        foreach (var name in failed)
            failures.AppendLine($"- `{name}`");
    }
}

summary.Append(failures);

// The tests left out of the loader suite because they panic the kernel, each run alone.
var alone = Directory.GetFiles(results, "panic-*.console.log").Order(StringComparer.Ordinal).ToList();
if (alone.Count > 0)
{
    summary.AppendLine().AppendLine("### Tests run alone, since they panic the kernel").AppendLine();
    foreach (var file in alone)
    {
        var run = Path.GetFileName(file)[..^".console.log".Length];
        var resultFile = Path.Combine(results, run + ".trx");
        var outcomes = File.Exists(resultFile)
            ? XDocument.Load(resultFile).Descendants(trx + "UnitTestResult").Select(r => (string)r.Attribute("outcome")!).ToList()
            : [];
        var outcome = Panic(run) is { } panic ? $"panicked: {panic}"
            : outcomes.Count > 0 ? "did not panic: " + string.Join(", ", outcomes)
            : null;
        if (outcome is null)
            missing.Add($"{run}: neither a result nor a panic");
        summary.AppendLine($"- `{run["panic-".Length..]}` {outcome ?? "did not run"}");
    }
}

var warnings = Directory.GetFiles(results, "*.dmesg.log")
    .SelectMany(file => File.ReadLines(file).Select(line => (Run: Path.GetFileName(file).Split('.')[0], Line: line)))
    .Where(l => Regex.IsMatch(l.Line, @"WARNING: CPU:|BUG: |Oops|general protection fault"))
    .ToList();
if (warnings.Count > 0)
{
    summary.AppendLine().AppendLine($"### Kernel warnings in the guest's logs: {warnings.Count}").AppendLine().AppendLine("```");
    foreach (var (run, line) in warnings.Take(20))
        summary.AppendLine($"{run}: {line}");
    summary.AppendLine("```");
}

if (missing.Count > 0)
{
    summary.AppendLine().AppendLine("### The measurement is incomplete").AppendLine();
    foreach (var what in missing)
        summary.AppendLine($"- {what}");
}

Console.Write(summary);
if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } step)
    File.AppendAllText(step, summary.ToString());
return missing.Count == 0 ? 0 : 1;

// What the console says of a run's panic, if it had one: what the kernel tripped on, where, and the tests that had
// started and not ended (tests/Nbpf.Core.Tests/KernelLogTestNames.cs).
string? Panic(string run)
{
    var console = Path.Combine(results, run + ".console.log");
    if (!File.Exists(console))
        return null;
    var lines = File.ReadAllLines(console);
    if (!lines.Any(line => line.Contains("Kernel panic")))
        return null;

    string? Find(string pattern) => lines.Select(line => Regex.Match(line, pattern)).FirstOrDefault(m => m.Success)?.Groups[1].Value.Trim();
    var running = new List<string>();
    foreach (var line in lines)
    {
        var match = Regex.Match(line, @"nbpf test (start|end): (\S+)");
        if (!match.Success)
            continue;
        if (match.Groups[1].Value == "start")
            running.Add(match.Groups[2].Value);
        else
            running.Remove(match.Groups[2].Value);
    }

    return $"{Find(@"(BUG: .*|general protection fault.*)") ?? "Kernel panic"}, RIP {Find(@"RIP: 0010:(\S+)") ?? "unknown"}" +
           $"; running then: {(running.Count == 0 ? "no test" : string.Join(", ", running))}";
}
