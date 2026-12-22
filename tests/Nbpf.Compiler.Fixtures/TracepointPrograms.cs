using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>The first 64 bytes of a path.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PathBytes
{
    public ulong A, B, C, D, E, F, G, H;
}

/// <summary>
/// Tracepoint programs that read the fields of their event through its own context type: a string of variable length and numbers (<c>sched_process_exec</c>), the
/// arguments of a system call (<c>sys_enter_openat</c>, whose record has no structure in the kernel's BTF), an array of characters (<c>sched_switch</c>), and pointers,
/// an array of bytes and numbers (<c>inet_sock_set_state</c>). Only a thread the test has named, and a script of the test's own that it runs, are recorded. Slots of
/// <c>seen</c>: 0 the length of the script's path, 1 whether the exec's <c>pid</c> is the task's, 2 openats of the current directory, 3 the flags of the last,
/// 4 switches away whose <c>prev_comm</c> was the thread's name, read one byte at a time and copied, 5 the port connected to, 6 the destination address copied out,
/// 7 the first byte of it read by index, 8 whether <c>skaddr</c> was there, 9 whether the address space of an <c>mmap_lock</c> event, a structure pointer read
/// through, had mappings,
/// 10 the <c>oom_score_adj</c> of a new thread or process, a negative number in a field of two bytes.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TracepointReads
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;
    static readonly ulong ScriptLow = 0;
    static readonly ulong ScriptHigh = 0;

    [MaxEntries(16)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, PathBytes> path;

    private static bool IsTheThread()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(Tracepoints.Sched.SchedProcessExec ctx)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ScriptLow || comm.High != ScriptHigh)
            return 0;

        PathBytes name = default;
        ctx.ReadFilename(ref name);
        path.Update(0, in name);
        Store(0, (ulong)ctx.FilenameLength);
        Store(1, ctx.Pid == (int)(uint)Bpf.GetCurrentPidTgid() ? 1UL : 0);
        return 0;
    }

    [Tracepoint("syscalls", "sys_enter_openat")]
    public static int OnOpen(Tracepoints.Syscalls.SysEnterOpenat ctx)
    {
        if (!IsTheThread() || (uint)ctx.Dfd != 0xFFFFFF9C)
            return 0;

        var opens = seen.Lookup(2);
        if (!opens.IsNull)
            opens.Value += 1;
        Store(3, ctx.Flags);
        return 0;
    }

    [Tracepoint("sched", "sched_switch")]
    public static int OnSwitch(Tracepoints.Sched.SchedSwitch ctx)
    {
        if (!IsTheThread())
            return 0;

        CommBytes prev = default;
        ctx.ReadPrevComm(ref prev);
        // The record has the 16 bytes of the name as the task has them: a kernel as old as 5.15 leaves what an earlier, longer name had after the NUL.
        // The thread's name is 11 characters, so the second word is 3 of them and the NUL.
        if (prev.Low == ExpectedLow && (prev.High & 0xFFFFFFFF) == ExpectedHigh && ctx.PrevComm(0) == (byte)ExpectedLow && ctx.PrevPid == (int)(uint)Bpf.GetCurrentPidTgid())
            Store(4, 1);
        return 0;
    }

    [Tracepoint("sock", "inet_sock_set_state")]
    public static int OnState(Tracepoints.Sock.InetSockSetState ctx)
    {
        // TCP_SYN_SENT: the connecting socket, on the thread that connects.
        if (!IsTheThread() || ctx.Newstate != 2)
            return 0;

        uint address = 0;
        ctx.ReadDaddr(ref address);
        Store(5, ctx.Dport);
        Store(6, address);
        Store(7, ctx.Daddr(0));
        Store(8, ctx.Skaddr != 0 ? 1UL : 0);
        return 0;
    }

    [Tracepoint("mmap_lock", "mmap_lock_start_locking")]
    public static int OnLock(Tracepoints.MmapLock.MmapLockStartLocking ctx)
    {
        if (!IsTheThread())
            return 0;

        var mm = ctx.Mm;
        if (!mm.IsNull && mm.MapCount > 0)
            Store(9, 1);
        return 0;
    }

    [Tracepoint("task", "task_newtask")]
    public static int OnNewTask(Tracepoints.Task.TaskNewtask ctx)
    {
        if (IsTheThread())
            Store(10, (ulong)ctx.OomScoreAdj);
        return 0;
    }
}
