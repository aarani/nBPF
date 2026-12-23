using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The probes that attach to many places, and uprobes, counting only the calls of the thread the host names (<c>ExpectedLow</c>, <c>ExpectedHigh</c>). Slots of
/// <c>counts</c>: 0 entries and 1 returns of the kprobe_multi programs, 2 the cookies they saw, added up; 3 entries and 4 returns of the
/// uprobe_multi programs, 5 and 6 the sums of the arguments and return values they saw; 7 entries and 8 returns of the uprobe programs, 9 and
/// 10 their sums; 11 the calls of <c>do_sys_openat2</c> whose first argument was <c>AT_FDCWD</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class MultiProbes
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(12)] static ArrayMap<uint, ulong> counts;

    private static void Add(uint slot, ulong value)
    {
        var found = counts.Lookup(slot);
        if (!found.IsNull)
            Atomic.Add(ref found.Value, value);
    }

    // The thread's name, not its process id: the helper that gives the id answers in the root PID namespace, which a test in a container is not in.
    private static bool IsTheTestThread()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [KprobeMulti]
    public static int KernelEntry(KprobeContext ctx)
    {
        if (!IsTheTestThread())
            return 0;
        Add(0, 1);
        Add(2, Bpf.GetAttachCookie(ctx));
        return 0;
    }

    [KretprobeMulti]
    public static int KernelReturn(KprobeContext ctx)
    {
        if (IsTheTestThread())
            Add(1, 1);
        return 0;
    }

    [KprobeMulti("do_sys_openat2")]
    public static int Open(int dfd)
    {
        if (IsTheTestThread() && dfd == -100)
            Add(11, 1);
        return 0;
    }

    [UprobeMulti]
    public static int UserEntry(int x)
    {
        if (!IsTheTestThread())
            return 0;
        Add(3, 1);
        Add(5, (ulong)x);
        return 0;
    }

    [UretprobeMulti]
    public static int UserReturn(int result)
    {
        if (!IsTheTestThread())
            return 0;
        Add(4, 1);
        Add(6, (ulong)result);
        return 0;
    }

    [Uprobe]
    public static int Enter(KprobeContext ctx, int x)
    {
        if (!IsTheTestThread())
            return 0;
        Add(7, 1);
        Add(9, (ulong)x);
        return 0;
    }

    [Uretprobe]
    public static int Leave(int result)
    {
        if (!IsTheTestThread())
            return 0;
        Add(8, 1);
        Add(10, (ulong)result);
        return 0;
    }
}

/// <summary>Probes that name what they attach to, which their sections carry to the loader. Nothing attaches them by it.</summary>
[BpfObject(License = "GPL")]
public static partial class NamedProbes
{
    [Uprobe("/usr/lib/libc.so.6", "getpid")]
    public static int Entry() => 0;

    [Uretprobe("/usr/lib/libc.so.6", "getpid+4")]
    public static int Return() => 0;

    [UprobeMulti("/usr/lib/libc.so.6", "pthread_*")]
    public static int Entries() => 0;

    [UretprobeMulti("/usr/lib/libc.so.6", "pthread_*")]
    public static int Returns() => 0;

    [KretprobeMulti("vfs_*")]
    public static int Kernel() => 0;

    [Usdt("/usr/lib/libc.so.6", "libc", "setjmp")]
    public static int Probe() => 0;
}

/// <summary>
/// A uprobe on a function that takes pointers, which are numbers to the program and read with <c>bpf_probe_read_user</c>: the second and third
/// members of the structure, and the element of the array that the index names, of <c>nbpf_usdt_args</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class UprobeMemory
{
    static int Number;
    static short Second;
    static sbyte Third;
    static ulong Element;
    static int Failures;

    [Uprobe]
    public static int Arguments(int number, ulong value, ulong pair, ulong array, long index)
    {
        Number = number;

        short second = 0;
        if (Bpf.ProbeReadUser(ref second, pair + 8) == 0)
            Second = second;
        else
            Failures += 1;

        sbyte third = 0;
        if (Bpf.ProbeReadUser(ref third, pair + 10) == 0)
            Third = third;
        else
            Failures += 1;

        ulong element = 0;
        if (Bpf.ProbeReadUser(ref element, array + (ulong)index * 8) == 0)
            Element = element;
        else
            Failures += 1;
        return 0;
    }
}
