using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The M10 tracer bullet: the first program that reads kernel memory. On every sys_enter_getpgid it reads the running
/// thread's <c>task_struct.pid</c> and <c>tgid</c> through a <c>KPtr</c>, and compares them with what
/// <c>bpf_get_current_pid_tgid</c> says, which is the kernel's own answer. The offsets of those two fields differ
/// between kernels (2264 and 2268 on Ubuntu's 5.4, 2464 and 2468 on its 6.8) and between builds of one, so the two agree
/// only where the loader's CO-RE relocation has corrected the offsets this object was compiled with. Every process's
/// calls are counted, so the test cannot depend on which process it was, or on the PID namespace it runs in.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TaskPid
{
    /// <summary>
    /// Slot 0: calls. Slot 1: calls where both fields read through the task agreed with the helper. Slot 2: calls where the pid of
    /// the thread group's leader, reached through a pointer field (<c>task.GroupLeader.Pid</c>), was the tgid.
    /// </summary>
    /// <remarks>
    /// Slot 3: calls where the load weight of the task's scheduling entity, an embedded structure inside an embedded structure
    /// (<c>task.Se.Load.Weight</c>, addresses only until the last read), was not zero and the same as the thread group leader's.
    /// </remarks>
    [MaxEntries(4)] static ArrayMap<uint, ulong> counts;

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Run(TracepointContext ctx)
    {
        var task = Vmlinux.CurrentTask();
        var current = Bpf.GetCurrentPidTgid();

        var calls = counts.Lookup(0);
        if (!calls.IsNull)
            Atomic.Add(ref calls.Value, 1);

        if ((uint)task.Pid == (uint)current && (uint)task.Tgid == (uint)(current >> 32))
        {
            var agreed = counts.Lookup(1);
            if (!agreed.IsNull)
                Atomic.Add(ref agreed.Value, 1);
        }

        if ((uint)task.GroupLeader.Pid == (uint)task.Tgid)
        {
            var led = counts.Lookup(2);
            if (!led.IsNull)
                Atomic.Add(ref led.Value, 1);
        }

        var weight = task.Se.Load.Weight;
        if (weight != 0 && weight == task.GroupLeader.Se.Load.Weight)
        {
            var same = counts.Lookup(3);
            if (!same.IsNull)
                Atomic.Add(ref same.Value, 1);
        }

        return 0;
    }
}
