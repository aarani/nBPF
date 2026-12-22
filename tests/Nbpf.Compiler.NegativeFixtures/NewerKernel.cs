using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A buffer of a thread name's size.</summary>
public struct Sixteen
{
    public ulong Low, High;
}

/// <summary>What the loop's callback adds up.</summary>
public struct Progress
{
    public ulong Sum;
    public ulong Stop;
}

/// <summary>
/// No mistakes: helpers newer than the 5.15 the fixtures are compiled for, so the tests compile this for 6.8 and run it where the kernel is new enough. Slots of
/// <c>seen</c>: 0 how many times <c>bpf_loop</c> ran its callback, 1 the sum of the indexes, 2 whether <c>bpf_strncmp</c> matched the thread's name, 3 whether
/// <c>bpf_trace_vprintk</c> wrote a line.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerKernel
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    private static long Add(uint index, ref Progress progress)
    {
        progress.Sum += index;
        return index == progress.Stop ? 1 : 0;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Fentry("bpf_fentry_test1")]
    public static int Run(FentryContext ctx)
    {
        Sixteen comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (Bpf.Strncmp(in comm, "nbpf-newer") != 0)
            return 0;

        Store(2, 1);
        Progress progress = default;
        progress.Stop = 9;
        Store(0, (ulong)Bpf.Loop(1_000_000, Add, ref progress));
        Store(1, progress.Sum);
        Store(3, Bpf.TracePrintk("nbpf %d %d %d %d\n", 1, 2, 3, 4) > 0 ? 1UL : 0);
        return 0;
    }
}

/// <summary>An object a kptr keeps.</summary>
public struct Kept
{
    public ulong Value;
}

/// <summary>A map value that keeps a pointer to an object.</summary>
public struct Holder
{
    public Kptr<Kept> Slot;
}

/// <summary>
/// No mistakes: <c>bpf_kptr_xchg</c> (5.19) on an allocated object. Slot 0 of <c>seen</c> is the value of the object taken back out of the map value.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerKptr
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, Holder> holders;

    [Tc]
    public static TcAction Keep(SkBuffContext skb)
    {
        var holder = holders.Lookup(0);
        if (holder.IsNull)
            return TcAction.Ok;
        ref var h = ref holder.Value;

        var kept = Kfuncs.BpfObjNew<Kept>();
        if (!kept.IsNull)
        {
            kept.Value.Value = 42;
            var old = Bpf.KptrXchg(ref h.Slot, kept);
            if (!old.IsNull)
                Kfuncs.BpfObjDrop(old);
        }

        var taken = Bpf.KptrTake(ref h.Slot);
        if (!taken.IsNull)
        {
            var entry = seen.Lookup(0);
            if (!entry.IsNull)
                entry.Value = taken.Value.Value;
            Kfuncs.BpfObjDrop(taken);
        }

        return TcAction.Ok;
    }
}

/// <summary>Each CPU's part of a per-CPU object.</summary>
public struct PerCpuCount
{
    public ulong Count;
}

/// <summary>A map value that keeps a pointer to a per-CPU object.</summary>
public struct PerCpuHolder
{
    public PercpuKptr<PerCpuCount> Slot;
}

/// <summary>
/// No mistakes: a per-CPU object (<c>bpf_percpu_obj_new</c>, 6.8). Only what a map value keeps can be reached. Slots of <c>seen</c>: 0 what was written to this
/// CPU's copy and read back, 1 whether CPU 0's copy was given.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerPerCpu
{
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, PerCpuHolder> holders;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Count(SkBuffContext skb)
    {
        var holder = holders.Lookup(0);
        if (holder.IsNull)
            return TcAction.Ok;
        ref var h = ref holder.Value;

        var one = Kfuncs.BpfPercpuObjNew<PerCpuCount>();
        if (!one.IsNull)
        {
            var previous = Bpf.KptrXchg(ref h.Slot, one);
            if (!previous.IsNull)
                Kfuncs.BpfPercpuObjDrop(previous);
        }

        var each = Bpf.KptrRead(ref h.Slot);
        if (each.IsNull)
            return TcAction.Ok;
        var mine = Bpf.ThisCpuPtr(each);
        if (!mine.IsNull)
        {
            mine.Value.Count = 5;
            Store(0, mine.Value.Count);
        }

        if (!Bpf.PerCpuPtr(each, 0).IsNull)
            Store(1, 1);
        return TcAction.Ok;
    }
}

/// <summary>A map value that keeps a referenced task.</summary>
public struct TaskHolder
{
    public Kptr<Vmlinux.TaskStruct> Slot;
}

/// <summary>
/// No mistakes: <c>bpf_kptr_xchg</c> on a referenced kernel object, and the kernel's per-CPU variables. Slots of <c>seen</c>: 0 the pid of the task taken back
/// out of the map value, 1 that this CPU's run queue says it is this CPU's, 2 that CPU 0's says it is CPU 0's.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerKsyms
{
    [MaxEntries(3)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(1)] static ArrayMap<uint, TaskHolder> tasks;

    [Ksym] static PercpuPtr<Vmlinux.Rq> runqueues;
    [Ksym] static PercpuPtr<int> bpf_prog_active;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Keep(SkBuffContext skb)
    {
        var holder = tasks.Lookup(0);
        if (holder.IsNull)
            return TcAction.Ok;
        ref var h = ref holder.Value;

        var task = Kfuncs.BpfTaskFromPid(1);
        if (!task.IsNull)
        {
            var old = Bpf.KptrXchg(ref h.Slot, task);
            if (!old.IsNull)
                Kfuncs.BpfTaskRelease(old);
        }

        var taken = Bpf.KptrTakeKernel(ref h.Slot);
        if (!taken.IsNull)
        {
            Store(0, (ulong)taken.Pid);
            Kfuncs.BpfTaskRelease(taken);
        }

        return TcAction.Ok;
    }

    [Tc]
    public static TcAction Variables(SkBuffContext skb)
    {
        var mine = Bpf.ThisCpuStruct(runqueues);
        if (!mine.IsNull && (uint)mine.Cpu == Bpf.GetSmpProcessorId())
            Store(1, 1);
        var first = Bpf.PerCpuStruct(runqueues, 0);
        if (!first.IsNull && first.Cpu == 0)
            Store(2, 1);

        // No program of a tracing kind is running under this one.
        var active = Bpf.PerCpuPtr(bpf_prog_active, 0);
        if (!active.IsNull && active.Value > 100)
            Store(2, 0);
        return TcAction.Ok;
    }
}

/// <summary>
/// No mistakes: a ring buffer record written through the pointers <c>bpf_dynptr_data</c> (5.19) gives. Slots of <c>seen</c>: 0 and 1 the words read back.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewerDynptr
{
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;
    [MaxEntries(4096)] static RingBuffer records;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction Run(SkBuffContext skb)
    {
        BpfDynptr record = default;
        if (Bpf.RingbufReserveDynptr(records, 24, 0, ref record) == 0)
        {
            var first = Bpf.DynptrData<ulong>(in record, 0);
            var rest = Bpf.DynptrData<Sixteen>(in record, 8);
            if (!first.IsNull && !rest.IsNull)
            {
                first.Value = 0x1122334455667788;
                rest.Value.High = 42;
                ulong word = 0;
                Bpf.DynptrRead(ref word, in record, 0, 0);
                Store(0, word);
                Bpf.DynptrRead(ref word, in record, 16, 0);
                Store(1, word);
            }
        }

        Bpf.RingbufDiscardDynptr(ref record, 0);
        return TcAction.Ok;
    }
}
