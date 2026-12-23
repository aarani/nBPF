using Nbpf.Kernel;

[BpfObject(License = "GPL")]
public static partial class Timing
{
    // The kernel's CLONE_THREAD flag: the new task is a thread of the same process.
    const ulong CloneThread = 0x10000;

    // Thread id -> when its call to kernel_clone began. The entry probe writes it, the return probe takes it out.
    [MaxEntries(8192)] static HashMap<uint, ulong> started;

    static ulong processes;
    static ulong threads;
    static ulong failures;
    static ulong totalNanos;

    // Runs when kernel_clone is entered. The parameter is the function's own first argument.
    [Kprobe("kernel_clone")]
    public static int Enter(KPtr<Vmlinux.KernelCloneArgs> args)
    {
        if ((args.Flags & CloneThread) != 0)
            Atomic.Add(ref threads, 1);
        else
            Atomic.Add(ref processes, 1);

        var tid = (uint)Bpf.GetCurrentPidTgid();
        var now = Bpf.KtimeGetNs();
        started.Update(tid, now);
        return 0;
    }

    // Runs when kernel_clone returns. The parameter is what it returned: the new task's id, or a negative error.
    [Kretprobe("kernel_clone")]
    public static int Return(int child)
    {
        var tid = (uint)Bpf.GetCurrentPidTgid();
        var since = started.Lookup(tid);
        if (since.IsNull)
            return 0; // The call began before this program was attached.

        var took = Bpf.KtimeGetNs() - since.Value;
        started.Delete(tid);

        if (child < 0)
            Atomic.Add(ref failures, 1);
        else
            Atomic.Add(ref totalNanos, took);
        return 0;
    }
}
