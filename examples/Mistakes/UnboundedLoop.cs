using Nbpf.Kernel;

// A mistake to look at: a loop the kernel could not know ends.
//
// The kernel runs a program only after its verifier has checked every path through it, and a loop with no bound has paths without end.
// To fix it, count to a constant: for (var i = 0; i < 64; i++) { ... }
[BpfObject(License = "GPL")]
public static class UnboundedLoop
{
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        while (Bpf.KtimeGetNs() % 1000 != 0) // error NBPF6001
        {
        }

        return 0;
    }
}
