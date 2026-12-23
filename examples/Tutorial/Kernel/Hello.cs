using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Hello
{
    // A global variable. It lives in the kernel, and the application can read it.
    static ulong execs;

    // Runs in the kernel every time a process starts a new program.
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        Atomic.Add(ref execs, 1);
        return 0;
    }
}
