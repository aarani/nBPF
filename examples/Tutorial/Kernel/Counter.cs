using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Counter
{
    // User id -> how many programs that user has started.
    [MaxEntries(1024)] static HashMap<uint, ulong> byUser;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        // The helper returns the group id in the high 32 bits and the user id in the low 32.
        var uid = (uint)Bpf.GetCurrentUidGid();

        var count = byUser.Lookup(uid);
        if (count.IsNull)
        {
            // The first program this user starts: there is no entry yet, so make one.
            byUser.Update(uid, 1);
        }
        else
        {
            Atomic.Add(ref count.Value, 1);
        }

        return 0;
    }
}
