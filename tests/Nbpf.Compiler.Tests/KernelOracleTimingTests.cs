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
/// </summary>
public class KernelOracleTimingTests(ITestOutputHelper output)
{
    private const uint Repeat = 500_000;
    private const int Rounds = 5;

    /// <summary>
    /// The mean time of a run in nanoseconds: what the kernel reports (whole nanoseconds) and the time the call took, divided by the runs. And whether the
    /// kernel compiled the program to machine code, which is what the time is of then.
    /// </summary>
    private readonly record struct Timing(uint Kernel, double Wall, uint Action, bool Jited);

    private static Timing Time(BpfProgram program, byte[] frame)
    {
        var options = new BpfTestRunOptions { Data = frame, Repeat = Repeat };
        program.TestRun(options); // once for nothing: the first runs fill a map and warm the caches
        var (kernel, wall, action) = (uint.MaxValue, double.MaxValue, 0u);
        for (var round = 0; round < Rounds; round++)
        {
            var started = Stopwatch.GetTimestamp();
            var result = program.TestRun(options);
            var elapsed = Stopwatch.GetElapsedTime(started);
            // The least of the rounds: what the program costs when nothing else had the processor.
            kernel = Math.Min(kernel, result.DurationNanoseconds);
            wall = Math.Min(wall, elapsed.TotalNanoseconds / Repeat);
            action = result.ReturnValue;
        }

        return new Timing(kernel, wall, action, program.GetInfo().JitedLength > 0);
    }

    private static string Measure(OraclePair pair, byte[] bytes, out Timing timing)
    {
        timing = default;
        string? pins = null;
        try
        {
            using var obj = OraclePair.Load(bytes, out pins);
            timing = Time(obj.Programs[pair.Program], pair.Frame);
            return "";
        }
        catch (Exception e) when (e is BpfException or IOException or UnauthorizedAccessException)
        {
            // A program type this kernel does not test-run, or no bpffs to pin under: the row says so.
            return e.Message.Split('\n')[0];
        }
        finally
        {
            if (pins is not null && Directory.Exists(pins))
                Directory.Delete(pins, recursive: true);
        }
    }

    [KernelFact]
    public void The_oracle_pairs_are_timed_against_clang()
    {
        var invariant = CultureInfo.InvariantCulture;
        var table = new StringBuilder();
        table.AppendLine(invariant, $"### clang against nBPF, BPF_PROG_TEST_RUN on Linux {Environment.OSVersion.Version}");
        table.AppendLine();
        table.AppendLine(invariant, $"Mean nanoseconds of one run, the least of {Rounds} rounds of {Repeat} runs: as the kernel reports it, and (in brackets) the call's time over the runs.");
        table.AppendLine();
        table.AppendLine("| program | frame | clang ns | nBPF ns | nBPF / clang |");
        table.AppendLine("|---|---|---:|---:|---:|");

        var disagreements = new List<string>();
        var (timed, jited) = (0, 0);
        foreach (var pair in OraclePair.All)
        {
            var clangProblem = Measure(pair, pair.ClangObject(), out var clang);
            var oursProblem = Measure(pair, pair.CompiledObject(), out var ours);
            if (clangProblem.Length > 0 || oursProblem.Length > 0)
            {
                table.AppendLine(invariant, $"| {pair.Object}.{pair.Program} | {pair.FrameName} | not run: {(clangProblem.Length > 0 ? clangProblem : oursProblem)} | | |");
                continue;
            }

            timed++;
            jited += clang.Jited && ours.Jited ? 1 : 0;
            if (clang.Action != ours.Action)
                disagreements.Add($"{pair.Object}.{pair.Program} on {pair.FrameName}: clang's program returns {clang.Action}, the compiled one {ours.Action}");
            var ratio = clang.Wall > 0 ? (ours.Wall / clang.Wall).ToString("0.00", invariant) : "";
            table.AppendLine(invariant, $"| {pair.Object}.{pair.Program} | {pair.FrameName} | {clang.Kernel} ({clang.Wall:0.0}) | {ours.Kernel} ({ours.Wall:0.0}) | {ratio} |");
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
