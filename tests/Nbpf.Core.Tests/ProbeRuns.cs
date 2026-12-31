using System.Diagnostics;
using Xunit.Sdk;

namespace Nbpf.Core.Tests;

/// <summary>
/// For tests that check what a kprobe, uprobe or tracepoint program counted. The kernel does not run one that fires while its CPU has
/// BPF instrumentation off, and from 5.7 a map system call of any process turns it off with only migration disabled: a thread preempted
/// inside one leaves it off for whatever runs there next. CI saw a kprobe count none of 5 calls while MapBatchTests ran. (A kprobe_multi
/// link checks the same; a uprobe stops checking in 6.0, and a uprobe_multi link never does.) What can be asserted is that the program
/// counts everything when it is not skipped, so this repeats the calls until one round of them is counted in full. From 6.7 the kernel
/// adds each of these skips to the program's RecursionMisses, and a round short by more runs than that fails at once. Before 6.7 it says
/// nothing (the field is there from 5.12, but these skips do not reach it), and only running out of rounds fails.
/// </summary>
internal static class ProbeRuns
{
    private const int Rounds = 10;

    private static readonly bool KernelCountsSkips = Environment.OSVersion.Version >= new Version(6, 7);

    /// <summary>
    /// Makes the calls of <paramref name="round"/> until every one of <paramref name="counts"/> is what one round of them should leave,
    /// and fails if that does not happen.
    /// </summary>
    public static void Count(Action round, params ProbeCount[] counts) => Count(KernelCountsSkips, round, counts);

    /// <summary><see cref="Count(Action, ProbeCount[])"/>, told whether this kernel counts the runs it skips.</summary>
    internal static void Count(bool kernelCountsSkips, Action round, params ProbeCount[] counts)
    {
        var clock = Stopwatch.StartNew();
        for (var attempt = 1; ; attempt++)
        {
            var missedBefore = counts.Select(c => c.Missed()).ToArray();
            var before = counts.Select(c => c.Read()).ToArray();
            round();

            bool complete = true, unexplained = false;
            var report = new List<string>();
            for (var i = 0; i < counts.Length; i++)
            {
                var count = counts[i];
                var after = count.Read();
                var got = count.IsState ? after : after - before[i];
                var missed = count.Missed() - missedBefore[i];
                var found = count.IsState ? (got == 0 ? "not seen" : "seen") : $"counted {got} of {count.Expected}";
                var skipped = kernelCountsSkips ? $"{missed} runs reported skipped" : "skipped runs not reported by this kernel";
                report.Add($"{count.Name}: {found}, {skipped}");

                if (got > count.Expected && !count.MayCountMore)
                    throw new XunitException($"A probe counted more than the calls made could: {report[^1]}.");
                if (got >= count.Expected)
                    continue;

                complete = false;
                // Rounded up: a shortfall of part of what a run adds is still a run.
                var runsShort = (count.Expected - got + count.MostPerRun - 1) / count.MostPerRun;
                unexplained |= kernelCountsSkips && runsShort > missed;
            }

            if (complete)
                return;
            if (unexplained || attempt == Rounds)
            {
                throw new XunitException(
                    (unexplained
                        ? "A probe's program did not count every call made, and the runs the kernel skipped do not account for it."
                        : $"A probe's program did not count every call made in any of {Rounds} rounds ({clock.Elapsed.TotalSeconds:F1} s).")
                    + " In the last round: " + string.Join("; ", report) + ".");
            }

            // Lets the thread that has instrumentation off finish, where it is waiting for the CPU this one was on.
            Thread.Sleep(10);
        }
    }
}

/// <summary>Something a probe's program leaves behind, and what one round of calls should leave of it (see <see cref="ProbeRuns"/>).</summary>
/// <param name="Name">What it is, for the failure.</param>
/// <param name="Read">Its value now.</param>
/// <param name="Missed">The program's RecursionMisses now.</param>
/// <param name="Expected">What a round adds to it, or for <paramref name="IsState"/> what it is after one.</param>
/// <param name="MostPerRun">The most one run of the program adds, which says how many runs a shortfall stands for.</param>
/// <param name="MayCountMore">Other processes' calls are counted too, so a round may add more than <paramref name="Expected"/>.</param>
/// <param name="IsState">A run sets the value rather than adding to it.</param>
internal sealed record ProbeCount(
    string Name, Func<ulong> Read, Func<ulong> Missed, ulong Expected, ulong MostPerRun = 1, bool MayCountMore = false, bool IsState = false)
{
    /// <summary>A round adds exactly <paramref name="expected"/> to what <paramref name="read"/> gives.</summary>
    public static ProbeCount Exactly(BpfProgram program, string name, Func<ulong> read, ulong expected, ulong mostPerRun = 1)
        => new(name, read, Misses(program), expected, mostPerRun);

    /// <summary>A round adds <paramref name="expected"/> or more: the program counts other processes' calls too.</summary>
    public static ProbeCount AtLeast(BpfProgram program, string name, Func<ulong> read, ulong expected)
        => new(name, read, Misses(program), expected, MayCountMore: true);

    /// <summary>
    /// A run of the program makes <paramref name="ran"/> true, and it is not true before the first round. Where only the runs of several
    /// programs together make it true, the others are <paramref name="with"/>.
    /// </summary>
    public static ProbeCount Ran(BpfProgram program, string name, Func<bool> ran, params BpfProgram[] with)
        => new(name, () => ran() ? 1ul : 0ul, Misses([program, .. with]), 1, IsState: true);

    private static Func<ulong> Misses(params BpfProgram[] programs)
        => () => programs.Aggregate(0ul, (sum, program) => sum + program.GetInfo().RecursionMisses);
}
