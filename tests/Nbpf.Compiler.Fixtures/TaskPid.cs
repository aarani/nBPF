using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The M10 tracer bullet: the first program that reads kernel memory. On every sys_enter_getpgid it reads the running
/// thread's <c>task_struct.pid</c> and <c>tgid</c> through a <c>KPtr</c>, and compares them with what
/// <c>bpf_get_current_pid_tgid</c> says, which is the kernel's own answer. The offsets of those two fields differ
/// between kernels (2264 and 2268 on Ubuntu's 5.4, 2464 and 2468 on its 6.8) and between builds of one, so the two agree
/// only where the loader's CO-RE relocation has corrected the offsets this object was compiled with. Only the calls
/// whose argument is <c>MarkerPid</c> are counted, which are the test's own: the host reads the counters one at a time,
/// so nothing else may move them, and another process's thread need not weigh what its group's leader does. A process
/// id to compare with would differ inside a PID namespace; an argument of the call does not.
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
    /// <remarks>
    /// Slot 4: calls where an enum field (<c>task.Vtime.State</c>, an <c>enum vtime_state</c>) was in the enum's range; only if the host set
    /// <c>EnumCheck</c>, because that member exists only on kernels built with it, and without the check the read is never reached (the verifier
    /// knows a read-only constant) so a poisoned relocation does no harm. The object still carries the enum-typed member, so every kernel has
    /// to accept it. Slot 5: calls where the first 8 bytes of <c>task.Comm</c>, an array read one element at a time, were <c>ExpectedComm</c>.
    /// </remarks>
    /// <remarks>
    /// Slot 6: calls where three more kinds of field were what a live thread has: a void pointer (<c>task.Stack</c>) that is not null, a bit-field
    /// (<c>task.InExecve</c>) that is clear, and an element of an array of structures (<c>task.PidLinks(0)</c>, whose <c>Pprev</c> is not null
    /// for a thread that is on its pid's list).
    /// </remarks>
    /// <remarks>
    /// Slot 7: calls where a bit-field that is set read as 1 (<c>task.SchedResetOnFork</c>, which the test sets on its own thread with
    /// sched_setscheduler). A clear bit reads as 0 whatever the shifts were, and the live thread's other bit-fields are all clear, so this is the
    /// check on a real kernel that the unit and the shifts pick out the right bit.
    /// </remarks>
    /// <remarks>
    /// Slot 8: calls where fields in another package were what a live process has: <c>task.Mm</c> is in the core, and <c>MapCount</c> and <c>TotalVm</c>
    /// of the <c>mm_struct</c> it points to are in <c>Nbpf.Kernel.Types.Mm</c>, which a program references only if it reads them.
    /// </remarks>
    [MaxEntries(9)] static ArrayMap<uint, ulong> counts;

    static readonly int EnumCheck = 0;
    static readonly ulong ExpectedComm = 0;
    static readonly int MarkerPid = 0;

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Run(Tracepoints.Syscalls.SysEnterGetpgid ctx)
    {
        if ((int)ctx.Pid != MarkerPid)
            return 0;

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

        if (EnumCheck != 0 && (uint)task.Vtime.State <= 4)
        {
            var inRange = counts.Lookup(4);
            if (!inRange.IsNull)
                Atomic.Add(ref inRange.Value, 1);
        }

        var comm = (ulong)task.Comm(0) | (ulong)task.Comm(1) << 8 | (ulong)task.Comm(2) << 16 | (ulong)task.Comm(3) << 24
            | (ulong)task.Comm(4) << 32 | (ulong)task.Comm(5) << 40 | (ulong)task.Comm(6) << 48 | (ulong)task.Comm(7) << 56;
        if (comm == ExpectedComm)
        {
            var named = counts.Lookup(5);
            if (!named.IsNull)
                Atomic.Add(ref named.Value, 1);
        }

        if (!task.Stack.IsNull && task.InExecve == 0 && !task.PidLinks(0).Pprev.IsNull)
        {
            var kinds = counts.Lookup(6);
            if (!kinds.IsNull)
                Atomic.Add(ref kinds.Value, 1);
        }

        if (task.SchedResetOnFork == 1)
        {
            var reset = counts.Lookup(7);
            if (!reset.IsNull)
                Atomic.Add(ref reset.Value, 1);
        }

        var mm = task.Mm;
        if (!mm.IsNull && mm.MapCount > 0 && mm.TotalVm > 0)
        {
            var mapped = counts.Lookup(8);
            if (!mapped.IsNull)
                Atomic.Add(ref mapped.Value, 1);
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
