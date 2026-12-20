using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Kprobe and kretprobe programs on <c>do_sys_openat2</c>, the kernel function every <c>open</c> and <c>openat</c> reaches: the registers a probe is given, read through
/// <c>ctx.Regs()</c>. They count only the calls of threads whose name (<c>comm</c>) is the one the host set (<c>ExpectedLow</c> and <c>ExpectedHigh</c>), so the test's own opens
/// are exact whatever else the machine opens. Slots of <c>counts</c>: 0 entries, 1 entries whose first argument, <c>dfd</c>, was <c>AT_FDCWD</c> (-100, which is what an
/// absolute path is opened with; <c>ctx.Arg0</c>, which is x86_64's <c>Di</c> and arm64's <c>x0</c>), 2 returns. <c>fds</c> holds the descriptors the returns saw succeed (<c>ctx.ReturnValue</c>: <c>Ax</c> on x86_64, <c>x0</c> on arm64).
/// </summary>
[BpfObject(License = "GPL")]
public static partial class KprobeOpen
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(4)] static ArrayMap<uint, ulong> counts;
    [MaxEntries(256)] static HashMap<uint, ulong> fds;

    private static bool IsTheTestThread()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [Kprobe("do_sys_openat2")]
    public static int Enter(KprobeContext ctx)
    {
        if (!IsTheTestThread())
            return 0;

        var entries = counts.Lookup(0);
        var atCwd = counts.Lookup(1);
        if (entries.IsNull || atCwd.IsNull)
            return 0;

        entries.Value += 1;
        if ((uint)ctx.Arg0 == 0xFFFFFF9C)
            atCwd.Value += 1;
        return 0;
    }

    [Kretprobe("do_sys_openat2")]
    public static int Return(KprobeContext ctx)
    {
        if (!IsTheTestThread())
            return 0;

        var returns = counts.Lookup(2);
        if (returns.IsNull)
            return 0;

        returns.Value += 1;
        long fd = (long)ctx.ReturnValue;
        if (fd >= 0)
        {
            ulong seen = 1;
            fds.Update((uint)fd, in seen);
        }

        return 0;
    }
}
