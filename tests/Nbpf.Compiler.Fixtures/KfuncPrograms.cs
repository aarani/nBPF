using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Kernel functions (kfuncs, 6.2): the thread's own process looked up with <c>bpf_task_from_pid</c> under RCU, read and released. Slot 0 of <c>seen</c> is whether its
/// <c>tgid</c> was the process's.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class KfuncTasks
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Fentry("bpf_fentry_test1")]
    public static int OnTest(FentryContext ctx)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        var process = (int)(Bpf.GetCurrentPidTgid() >> 32);
        Kfuncs.BpfRcuReadLock();
        var task = Kfuncs.BpfTaskFromPid(process);
        Kfuncs.BpfRcuReadUnlock();
        if (task.IsNull)
            return 0;

        var entry = seen.Lookup(0);
        if (!entry.IsNull)
            entry.Value = task.Tgid == process ? 1UL : 0;
        Kfuncs.BpfTaskRelease(task);
        return 0;
    }
}

/// <summary>A packet's first bytes through a dynptr (<c>bpf_dynptr_from_skb</c> and <c>bpf_dynptr_slice</c>, 6.4).</summary>
[BpfObject(License = "GPL")]
public static partial class KfuncPacket
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Slice(SkBuffContext skb)
    {
        BpfDynptr packet = default;
        if (Kfuncs.BpfDynptrFromSkb(skb, 0, ref packet) != 0)
            return TcAction.Ok;

        ulong buffer = 0;
        var first = Kfuncs.BpfDynptrSlice(in packet, 0, ref buffer);
        var entry = seen.Lookup(0);
        if (!first.IsNull && !entry.IsNull)
            entry.Value = first.Value;
        return TcAction.Ok;
    }
}

/// <summary>A map value with a work queue item in it.</summary>
public struct WorkState
{
    public BpfWq Work;
    public ulong Ran;
}

/// <summary>
/// The kfuncs written by hand: the context as the kernel has it (<c>bpf_cast_to_kern_ctx</c>), a structure at an address (<c>bpf_rdonly_cast</c>), and a work queue
/// whose callback runs later (<c>bpf_wq_*</c>, 6.10). Slots of <c>seen</c>: 0 whether the <c>sk_buff</c>'s length is the context's, 1 whether the cast task is this thread.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class KfuncCasts
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, WorkState> works;

    private static long Ran(ref uint key, ref WorkState value)
    {
        value.Ran += 1;
        return 0;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Cast(SkBuffContext skb)
    {
        Store(0, Kfuncs.BpfCastToKernCtx(skb).Len == skb.Len ? 1UL : 0);
        var task = Kfuncs.BpfRdonlyCast<Vmlinux.TaskStruct>(Bpf.GetCurrentTask());
        // The test names its thread "nbpf-casts" (a tc program has no helper for the process id on every kernel).
        Store(1, task.Comm(0) == 'n' && task.Comm(5) == 'c' ? 1UL : 0);

        var state = works.Lookup(0);
        if (state.IsNull)
            return TcAction.Ok;

        ref var s = ref state.Value;
        if (Kfuncs.BpfWqInit(ref s.Work, works, 0) == 0)
        {
            Kfuncs.BpfWqSetCallback<uint, WorkState>(ref s.Work, Ran, 0);
            Kfuncs.BpfWqStart(ref s.Work, 0);
        }

        return TcAction.Ok;
    }
}
