using System.Diagnostics;
using System.Globalization;
using System.Text;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;
using Xunit.Abstractions;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// How long the programs this compiler writes take beside clang's, in the running kernel: every oracle pair (<see cref="OraclePair.All"/>) is run many times
/// on one frame with <c>BPF_PROG_TEST_RUN</c>, and the table goes to the test's output, and to the file <c>NBPF_TIMINGS_OUT</c> names, which CI prints. The
/// numbers are a report: a shared runner's clock decides nothing, so nothing here fails on them. What does fail is a pair that gives different answers.
/// <para>The builds of a program are timed in turn, round after round, so that a runner that slows down or speeds up does so for all of them, and the
/// least of a build's rounds is kept. The absolute times are the runner's of the day; what carries from one run to another is a build's time over clang's.</para>
/// </summary>
public class KernelOracleTimingTests(ITestOutputHelper output)
{
    private const uint Repeat = 500_000;
    private const int Rounds = 7;

    /// <summary>
    /// The builds of a program that are timed, with the name of each for the table: clang's first, which the others are compared with; then this compiler's
    /// plain translation (<c>--no-optimize</c>), which is what the optimizer starts from; then what it writes by default.
    /// </summary>
    private static IReadOnlyList<(string Name, Func<OraclePair, byte[]> Object)> Builds { get; } =
    [
        ("clang", pair => pair.ClangObject()),
        ("nBPF plain", pair => pair.CompiledObject(optimize: false)),
        ("nBPF", pair => pair.CompiledObject()),
    ];

    /// <summary>
    /// The mean time of a run in nanoseconds: what the kernel reports (whole nanoseconds) and the time the call took, divided by the runs. And whether the
    /// kernel compiled the program to machine code, which is what the time is of then.
    /// </summary>
    private sealed class Timing
    {
        internal uint Kernel = uint.MaxValue;
        internal double Wall = double.MaxValue;
        internal uint Action;
        internal bool Jited;
    }

    /// <summary>Times every build of one pair, or says why it could not be run (a program type this kernel does not test-run, no bpffs to pin under).</summary>
    private static string? Measure(OraclePair pair, out List<Timing> timings)
    {
        timings = [];
        var loaded = new List<(BpfObject Object, string? Pins)>();
        try
        {
            foreach (var (_, build) in Builds)
            {
                var obj = OraclePair.Load(build(pair), out var pins);
                loaded.Add((obj, pins));
                timings.Add(new Timing());
            }

            var options = new BpfTestRunOptions { Data = pair.Frame, Repeat = Repeat };
            foreach (var (obj, _) in loaded)
                obj.Programs[pair.Program].TestRun(options); // once for nothing: the first runs fill a map and warm the caches

            for (var round = 0; round < Rounds; round++)
            {
                for (var i = 0; i < loaded.Count; i++)
                {
                    var program = loaded[i].Object.Programs[pair.Program];
                    var started = Stopwatch.GetTimestamp();
                    var result = program.TestRun(options);
                    var elapsed = Stopwatch.GetElapsedTime(started);
                    // The least of the rounds: what the program costs when nothing else had the processor.
                    timings[i].Kernel = Math.Min(timings[i].Kernel, result.DurationNanoseconds);
                    timings[i].Wall = Math.Min(timings[i].Wall, elapsed.TotalNanoseconds / Repeat);
                    timings[i].Action = result.ReturnValue;
                    timings[i].Jited = program.GetInfo().JitedLength > 0;
                }
            }

            return null;
        }
        catch (Exception e) when (e is BpfException or IOException or UnauthorizedAccessException)
        {
            return e.Message.Split('\n')[0];
        }
        finally
        {
            foreach (var (obj, pins) in loaded)
            {
                obj.Dispose();
                if (pins is not null && Directory.Exists(pins))
                    Directory.Delete(pins, recursive: true);
            }
        }
    }

    [KernelFact]
    public void The_oracle_pairs_are_timed_against_clang()
    {
        var invariant = CultureInfo.InvariantCulture;
        var table = new StringBuilder();
        table.AppendLine(invariant, $"### clang against nBPF (the plain translation, and optimized), BPF_PROG_TEST_RUN on Linux {Environment.OSVersion.Version}");
        table.AppendLine();
        table.AppendLine(invariant, $"Mean nanoseconds of one run, the least of {Rounds} rounds of {Repeat} runs, the builds taking turns: as the kernel reports it (whole");
        table.AppendLine("nanoseconds), and in brackets the call's time over the runs, which has the fraction and the cost of running a program at all. The last");
        table.AppendLine("columns are each build's time over clang's, by the kernel's figures.");
        table.AppendLine();
        table.AppendLine($"| program | frame | {string.Join(" | ", Builds.Select(b => b.Name + " ns"))} | {string.Join(" | ", Builds.Skip(1).Select(b => b.Name + " / clang"))} |");
        table.AppendLine($"|---|---|{string.Concat(Builds.Select(_ => "---:|"))}{string.Concat(Builds.Skip(1).Select(_ => "---:|"))}");

        var disagreements = new List<string>();
        var (timed, jited) = (0, 0);
        foreach (var pair in OraclePair.All)
        {
            if (Measure(pair, out var timings) is { } problem)
            {
                table.AppendLine(invariant, $"| {pair.Object}.{pair.Program} | {pair.FrameName} | not run: {problem} |{string.Concat(Enumerable.Repeat(" |", 2 * Builds.Count - 2))}");
                continue;
            }

            timed++;
            jited += timings.All(t => t.Jited) ? 1 : 0;
            var clang = timings[0];
            for (var i = 1; i < timings.Count; i++)
            {
                if (timings[i].Action != clang.Action)
                    disagreements.Add($"{pair.Object}.{pair.Program} on {pair.FrameName}: clang's program returns {clang.Action}, the {Builds[i].Name} one {timings[i].Action}");
            }

            var times = string.Join(" | ", timings.Select(t => string.Create(invariant, $"{t.Kernel} ({t.Wall:0.0})")));
            var ratios = string.Join(" | ", timings.Skip(1).Select(t => clang.Kernel > 0 ? ((double)t.Kernel / clang.Kernel).ToString("0.00", invariant) : ""));
            table.AppendLine(invariant, $"| {pair.Object}.{pair.Program} | {pair.FrameName} | {times} | {ratios} |");
        }

        table.AppendLine();
        table.AppendLine(invariant, $"{jited} of the {timed} pairs ran as machine code (the kernel's JIT); the others were interpreted.");
        output.WriteLine(table.ToString());
        if (Environment.GetEnvironmentVariable("NBPF_TIMINGS_OUT") is { Length: > 0 } path)
        {
            // The tests run from their output directory, so a path that is to be found afterwards is an absolute one.
            path = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, table.ToString());
        }

        Assert.True(timed > 0, "no pair could be run:\n" + table);
        Assert.True(disagreements.Count == 0, string.Join('\n', disagreements));
    }
}
