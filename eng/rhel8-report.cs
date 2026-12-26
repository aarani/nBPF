// SPDX-License-Identifier: GPL-2.0-only
// Sums up what .github/workflows/rhel8-kernel.yml measured on the stock RHEL 8 kernel, and says whether it measured it:
//
//   dotnet run eng/rhel8-report.cs -- artifacts/rhel8/results
//
// The directory holds, for each run in the guest (loader, compiler, probes), its TRX file, console log and kernel
// log, and the helper probe file under helper-probes/. The summary goes to standard output and, on GitHub, to the
// step summary. It exits 1 only if the measurement did not happen: something is missing, or a suite did not run to
// its end. Failed tests are the result, not an error.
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
        missing.Add($"{run}: the test results (the suite did not end)");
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

var warnings = Directory.GetFiles(results, "*.dmesg.log")
    .SelectMany(file => File.ReadLines(file).Select(line => (Run: Path.GetFileName(file).Split('.')[0], Line: line)))
    .Where(l => Regex.IsMatch(l.Line, @"WARNING: |BUG: |Oops|general protection fault|Kernel panic"))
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
