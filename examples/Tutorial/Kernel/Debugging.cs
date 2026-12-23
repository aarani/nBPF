using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Debugging
{
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        var uid = (uint)Bpf.GetCurrentUidGid();

        // A line in the kernel's trace log, in the style of C's printf.
        Bpf.TracePrintk("exec by user %d\n", uid);
        return 0;
    }
}
