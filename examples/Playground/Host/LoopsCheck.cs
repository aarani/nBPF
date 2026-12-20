using Nbpf.Core;

namespace Playground.Host;

/// <summary>
/// Runs each program of <c>LoopsSkeleton</c> with BPF_PROG_TEST_RUN, on a packet whose first byte is <c>n</c>, and compares what it
/// left in the <c>results</c> map with the same computation in C#. A loop the compiler or the kernel got wrong shows up as a number
/// that differs.
/// </summary>
static class LoopsCheck
{
    const uint Drop = 1, Pass = 2;

    static readonly byte[] Inputs = [0, 1, 5, 17, 31, 32, 33, 200, 255];

    /// <summary>The input whose result is printed.</summary>
    const byte Sample = 17;

    // The same computations as Kernel/Loops.cs, in the same order and with the same integer widths.
    static (string Name, XdpProgram Program, Func<uint, ulong> Expected)[] Programs(LoopsSkeleton loops) =>
    [
        ("Counted", loops.Counted, _ => { ulong s = 0; for (uint i = 0; i < 16; i++) s += i * 3; return s; }),
        ("Masked", loops.Masked, n => { ulong s = 0; for (uint i = 0; i < (n & 31u); i++) s += i * 3 + n; return s; }),
        ("Checked", loops.Checked, n => { ulong s = 0; for (uint i = 0; i < n; i++) s += i * 3 + n; return s; }),
        ("DownCount", loops.DownCount, n => { ulong s = 0; for (var i = n & 15u; i > 0; i--) s += i * 5; return s; }),
        ("Strided", loops.Strided, n => { ulong s = 0; for (uint i = 0; i < 100; i += 7) s += i + n; return s; }),
        ("Nested", loops.Nested, n => { ulong s = 0; for (uint i = 0; i < 8; i++) for (uint j = 0; j < 8; j++) s += i * j + n; return s; }),
        ("Collatz", loops.Collatz, n =>
        {
            var x = n + 3; var steps = 0;
            while (x != 1 && steps < 100)
            {
                var odd = x & 1;
                x = odd * (3 * x + 1) + (1 - odd) * (x / 2);
                steps++;
            }

            return (ulong)steps;
        }),
        ("Fnv", loops.Fnv, _ =>
        {
            var hash = 14695981039346656037UL;
            foreach (var b in Frame(0)[14..34]) hash = (hash ^ b) * 1099511628211UL;
            return hash;
        }),
    ];

    /// <summary>A 64 byte frame: <c>n</c>, then a pattern, so that the hash has something to chew on.</summary>
    static byte[] Frame(byte n)
    {
        var frame = new byte[64];
        for (var i = 0; i < frame.Length; i++) frame[i] = (byte)(i * 7 + 1);
        frame[0] = n;
        return frame;
    }

    public static bool Run()
    {
        using var loops = Skeletons.TryLoad("Loops", () => LoopsSkeleton.Load());
        if (loops is null) return false;

        var programs = Programs(loops);
        var results = loops.Results;
        var failures = 0;
        Console.WriteLine($"  {"program",-10} {"runs",5}   result for n = {Sample}");

        for (uint slot = 0; slot < programs.Length; slot++)
        {
            var (name, program, expected) = programs[slot];
            var shown = "";
            var bad = new List<string>();
            foreach (var n in Inputs)
            {
                // Checked gives up above 32 without writing anything: its verdict is Pass and the slot stays as it was.
                var gaveUp = name == "Checked" && n > 32;
                var wantVerdict = gaveUp ? Pass : Drop;
                var want = gaveUp ? 0UL : expected(n);

                results.Update(slot, 0UL);
                var verdict = program.TestRun(Frame(n));
                var got = results[slot];

                if (n == Sample) shown = gaveUp ? "(gave up: pass)" : got.ToString();
                if (verdict != wantVerdict || got != want)
                    bad.Add($"n={n}: got verdict {verdict} and {got}, expected {wantVerdict} and {want}");
            }

            failures += bad.Count;
            Console.WriteLine($"  {name,-10} {Inputs.Length,5}   {shown,-20} {(bad.Count == 0 ? "ok" : "WRONG")}");
            foreach (var line in bad) Console.WriteLine($"      {line}");
        }

        Console.WriteLine(failures == 0
            ? $"  all {programs.Length * Inputs.Length} runs match C#"
            : $"  {failures} of {programs.Length * Inputs.Length} runs differ from C#");
        return failures == 0;
    }
}
