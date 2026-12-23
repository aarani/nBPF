using Nbpf.Kernel;

public struct FamilyEvent
{
    public uint Pid;
    public uint Parent;
    public uint Grandparent;
    public Name16 Command;
}

[BpfObject(License = "GPL")]
public static partial class Family
{
    [MaxEntries(1 << 16)] static RingBuffer<FamilyEvent> execs;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        // The kernel's own record of the running process: a task_struct.
        var task = Vmlinux.CurrentTask();

        // Each task points at the task that started it.
        var parent = task.RealParent;
        var grandparent = parent.RealParent;

        FamilyEvent e = default;
        e.Pid = (uint)task.Tgid;
        e.Parent = (uint)parent.Tgid;
        e.Grandparent = (uint)grandparent.Tgid;
        Bpf.GetCurrentComm(ref e.Command);

        execs.Output(e);
        return 0;
    }
}
