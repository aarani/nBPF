using Nbpf.Kernel;

// A mistake to look at: a map entry used without asking whether it is there.
//
// Lookup finds nothing for a key that was never stored, and the kernel does not let a program follow that nothing.
// To fix it, check first: if (count.IsNull) return 0;
[BpfObject(License = "GPL")]
public static class MissingNullCheck
{
    [MaxEntries(1024)] static HashMap<uint, ulong> byUser;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        var count = byUser.Lookup((uint)Bpf.GetCurrentUidGid());
        Atomic.Add(ref count.Value, 1); // error NBPF1001
        return 0;
    }
}
