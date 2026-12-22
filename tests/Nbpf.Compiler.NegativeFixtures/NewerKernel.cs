using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A buffer of a thread name's size.</summary>
public struct Sixteen
{
    public ulong Low, High;
}

/// <summary>What the loop's callback adds up.</summary>
public struct Progress
{
    public ulong Sum;
    public ulong Stop;
}

/// <summary>
/// No mistakes: helpers newer than the 5.15 the fixtures are compiled for, so the tests compile this for 6.8 and run it where the kernel is new enough. Slots of
/// <c>seen</c>: 0 how many times <c>bpf_loop</c> ran its callback, 1 the sum of the indexes, 2 whether <c>bpf_strncmp</c> matched the thread's name, 3 whether
/// <c>bpf_trace_vprintk</c> wrote a line.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerKernel
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    private static long Add(uint index, ref Progress progress)
    {
        progress.Sum += index;
        return index == progress.Stop ? 1 : 0;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Fentry("bpf_fentry_test1")]
    public static int Run(FentryContext ctx)
    {
        Sixteen comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (Bpf.Strncmp(in comm, "nbpf-newer") != 0)
            return 0;

        Store(2, 1);
        Progress progress = default;
        progress.Stop = 9;
        Store(0, (ulong)Bpf.Loop(1_000_000, Add, ref progress));
        Store(1, progress.Sum);
        Store(3, Bpf.TracePrintk("nbpf %d %d %d %d\n", 1, 2, 3, 4) > 0 ? 1UL : 0);
        return 0;
    }
}
