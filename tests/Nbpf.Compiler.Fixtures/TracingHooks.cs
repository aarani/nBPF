using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The same event through a raw tracepoint, whose pointer is probe read, and a BTF-typed one, whose pointer is loaded: <c>task_newtask</c>, which the test's thread
/// fires by starting a thread. Slots of <c>seen</c>: 0 the new task's thread group as the raw program read it, 1 its clone flags as a parameter and 2 as
/// <c>ctx.Arg(1)</c>, 3 to 5 the same from the BTF-typed program, and 6 the thread group of the thread that started it.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewTaskTracepoints
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(7)] static ArrayMap<uint, ulong> seen;

    private static bool IsTheTest()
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

    [RawTracepoint("task_newtask")]
    public static int Raw(RawTracepointContext ctx, KPtr<Vmlinux.TaskStruct> task, ulong cloneFlags)
    {
        if (!IsTheTest())
            return 0;

        Store(0, (ulong)task.Tgid);
        Store(1, cloneFlags);
        Store(2, ctx.Arg(1));
        Store(6, Bpf.GetCurrentPidTgid() >> 32);
        return 0;
    }

    [BtfTracepoint("task_newtask")]
    public static int Typed(RawTracepointContext ctx, KPtr<Vmlinux.TaskStruct> task, ulong cloneFlags)
    {
        if (!IsTheTest())
            return 0;

        Store(3, (ulong)task.Tgid);
        Store(4, cloneFlags);
        Store(5, ctx.Arg(1));
        return 0;
    }
}

/// <summary>Refuses every file the test's thread opens (<c>EPERM</c>), from the kernel's <c>security_file_open</c>.</summary>
[BpfObject(License = "GPL")]
public static partial class RefuseOpenByReturn
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(1)] static ArrayMap<uint, ulong> refused;

    private static bool IsTheTest()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [FmodRet("security_file_open")]
    public static int Open(FmodRetContext ctx, KPtr<Vmlinux.File> file, int ret)
    {
        if (ret != 0)
            return ret;
        if (!IsTheTest() || file.IsNull || (int)ctx.ReturnValue != 0)
            return 0;

        var count = refused.Lookup(0);
        if (!count.IsNull)
            Atomic.Add(ref count.Value, 1);
        return -1;
    }
}

/// <summary>Refuses every file the test's thread opens (<c>EACCES</c>), at the <c>file_open</c> security hook, and counts them from a sleepable program.</summary>
[BpfObject(License = "GPL")]
public static partial class RefuseOpenByHook
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(1)] static ArrayMap<uint, ulong> asked;

    private static bool IsTheTest()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [Lsm("file_open", Sleepable = true)]
    public static int Count(KPtr<Vmlinux.File> file)
    {
        if (IsTheTest())
        {
            var count = asked.Lookup(0);
            if (!count.IsNull)
                Atomic.Add(ref count.Value, 1);
        }

        return 0;
    }

    [Lsm("file_open")]
    public static int Open(LsmContext ctx, KPtr<Vmlinux.File> file, int ret)
    {
        if (ret != 0)
            return ret;
        return IsTheTest() && ctx.Arg(0) != 0 ? -13 : 0;
    }

    /// <summary>A hook that returns nothing.</summary>
    [Lsm("task_free")]
    public static int Freed(KPtr<Vmlinux.TaskStruct> task) => 0;
}

/// <summary>
/// Makes a test run of a program fail with <c>ENOSPC</c>, for the test's thread: a writable raw tracepoint on <c>bpf_test_finish</c>, whose buffer is the errno the
/// run returns.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class FailTestRuns
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [RawTracepoint("bpf_test_finish", Writable = true)]
    public static int Fail(ref int err)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low == ExpectedLow && comm.High == ExpectedHigh && err == 0)
            err = -28;
        return 0;
    }

    [Xdp]
    public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>An XDP program that passes every packet, for <see cref="FilterReplacement"/>'s programs to be put on.</summary>
[BpfObject(License = "GPL")]
public static partial class ReplaceableFilter
{
    [Xdp]
    public static XdpAction Filter(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>
/// Programs on <see cref="ReplaceableFilter.Filter"/>, which the loader is told: one that replaces it and drops every packet, and two that count its runs and see
/// what it returned.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class FilterReplacement
{
    static ulong replaced;
    static ulong entries;
    static ulong exits;
    static ulong lastReturn;

    [Freplace("Filter")]
    public static XdpAction Drop(XdpContext ctx)
    {
        Atomic.Add(ref replaced, 1);
        return XdpAction.Drop;
    }

    [Fentry("Filter", BpfProgram = true)]
    public static int Entered(KPtr<Vmlinux.XdpBuff> xdp)
    {
        Atomic.Add(ref entries, 1);
        return 0;
    }

    [Fexit("Filter", BpfProgram = true)]
    public static int Left(KPtr<Vmlinux.XdpBuff> xdp, XdpAction action)
    {
        Atomic.Add(ref exits, 1);
        lastReturn = (ulong)action;
        return 0;
    }
}

/// <summary>Refuses every <c>bind</c> of the cgroup it is attached to, with <c>EACCES</c>.</summary>
[BpfObject(License = "GPL")]
public static partial class RefuseBind
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> refused;

    [LsmCgroup("socket_bind")]
    public static int Bind(KPtr<Vmlinux.Socket> socket)
    {
        var count = refused.Lookup(0);
        if (!count.IsNull)
            Atomic.Add(ref count.Value, 1);
        Bpf.SetRetval(-13);
        return 0;
    }
}

/// <summary>
/// A line per task: <c>task</c>, its id and thread group for one of the process that is reading, <c>other</c> and its id for one of another, and <c>end</c> with the
/// session's number after the last. The reader is told apart by the kernel's own ids, which are not a container's.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TaskIterator
{
    [Iterator("task")]
    public static int Tasks(IteratorContext ctx, KPtr<Vmlinux.TaskStruct> task)
    {
        if (task.IsNull)
        {
            Bpf.SeqPrintf(ctx.Seq, "end %lu\n", (long)ctx.SessionId);
            return 0;
        }

        if (task.Tgid == (int)(Bpf.GetCurrentPidTgid() >> 32))
            Bpf.SeqPrintf(ctx.Seq, "task %d %d\n", task.Pid, task.Tgid);
        else
            Bpf.SeqPrintf(ctx.Seq, "other %d\n", task.Pid);
        return 0;
    }
}

/// <summary>A record of an entry of a map, as <see cref="MapIterators.Entries"/> writes it.</summary>
public struct EntryRecord
{
    public uint Key;
    public uint Number;
    public ulong Value;
}

/// <summary>
/// The entries of the map the host attaches <c>Entries</c> to, written as they are, the value of each then doubled; and the ids of the maps of the system, with the
/// kernel's structure of the first written as C would declare it.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class MapIterators
{
    [MaxEntries(16)] internal static HashMap<uint, ulong> totals;

    [Iterator("bpf_map_elem")]
    public static int Entries(IteratorContext ctx, KPtr<Vmlinux.BpfMap> map, MapValue<uint> key, MapValue<ulong> value)
    {
        if (map.IsNull || key.IsNull || value.IsNull)
            return 0;

        EntryRecord record = default;
        record.Key = key.Value;
        record.Number = (uint)ctx.SequenceNumber;
        record.Value = value.Value;
        Bpf.SeqWrite(ctx.Seq, in record);
        value.Value = record.Value * 2;
        return 0;
    }

    [Iterator("bpf_map")]
    public static int Maps(IteratorContext ctx, KPtr<Vmlinux.BpfMap> map)
    {
        if (map.IsNull)
            return 0;

        Bpf.SeqPrintf(ctx.Seq, "map %u\n", map.Id);
        if (ctx.SequenceNumber == 0)
            Vmlinux.SeqPrintfBtf(ctx.Seq, map, 0);
        return 0;
    }
}

/// <summary>The context of <see cref="Syscalls"/>: what the host passes, and what the program writes back.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SyscallSum
{
    public ulong Left;
    public ulong Right;
    public ulong Sum;
    public uint Marked;
    public uint Cleared;
    public int MapFd;
}

/// <summary>The part of <c>union bpf_attr</c> that creates a map.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct MapCreateRequest
{
    public uint Type;
    public uint KeySize;
    public uint ValueSize;
    public uint MaxEntries;
}

/// <summary>A syscall program that adds two numbers of its context, writes constants to it, and creates an array map, whose descriptor it gives back.</summary>
[BpfObject(License = "GPL")]
public static partial class Syscalls
{
    [Syscall]
    public static int Add(ref SyscallSum context)
    {
        context.Sum = context.Left + context.Right;
        context.Marked = 1;
        context.Cleared = 0;

        // BPF_MAP_CREATE of a BPF_MAP_TYPE_ARRAY.
        MapCreateRequest request = default;
        request.Type = 2;
        request.KeySize = 4;
        request.ValueSize = 8;
        request.MaxEntries = 1;
        context.MapFd = (int)Bpf.SysBpf(0, ref request);
        return 7;
    }

    [Syscall]
    public static int Nothing() => 3;

    /// <summary>A negative errno, as a syscall program says what went wrong.</summary>
    [Syscall]
    public static int Refuses() => -2;
}

/// <summary>
/// Samples of a CPU clock that interrupted the test's thread. Slots of <c>seen</c>: 0 how many, 1 the last instruction pointer, 2 the last stack pointer,
/// 3 the last sample period, 4 the event's counter as <c>PerfProgReadValue</c> read it.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class ClockSamples
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(5)] static ArrayMap<uint, ulong> seen;

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [PerfEvent]
    public static int Sample(PerfEventContext ctx)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;

        var count = seen.Lookup(0);
        if (!count.IsNull)
            Atomic.Add(ref count.Value, 1);
        Store(1, ctx.InstructionPointer);
        Store(2, ctx.StackPointer);
        Store(3, ctx.SamplePeriod);
        BpfPerfEventValue counter = default;
        if (Bpf.PerfProgReadValue(ctx, ref counter) == 0)
            Store(4, counter.Counter);
        return 0;
    }
}

/// <summary>
/// A TCP congestion control, Reno's shape without its window growth (which writes to the socket). Slots of <c>calls</c>: how often <c>init</c> (0),
/// <c>cong_avoid</c> (1), <c>ssthresh</c> (2) and <c>undo_cwnd</c> (3) ran.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class CongestionControl
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> calls;

    private static void Count(uint slot)
    {
        var entry = calls.Lookup(slot);
        if (!entry.IsNull)
            Atomic.Add(ref entry.Value, 1);
    }

    [StructOps("tcp_congestion_ops")]
    public static class Nbpf
    {
        public const string Name = "nbpf_test";

        [StructOpsMember]
        public static void Init(KPtr<Vmlinux.Sock> sk) => Count(0);

        [StructOpsMember]
        public static void CongAvoid(KPtr<Vmlinux.Sock> sk, uint ack, uint acked) => Count(1);

        [StructOpsMember]
        public static uint Ssthresh(KPtr<Vmlinux.TcpSock> tp)
        {
            Count(2);
            var half = tp.SndCwnd >> 1;
            return half > 2 ? half : 2;
        }

        [StructOpsMember("undo_cwnd")]
        public static uint Undo(KPtr<Vmlinux.TcpSock> tp)
        {
            Count(3);
            return tp.SndCwnd;
        }
    }
}

/// <summary>The least a congestion control has, asked for as a link (<c>.struct_ops.link</c>).</summary>
[BpfObject(License = "GPL")]
public static partial class LinkedCongestionControl
{
    [StructOps("tcp_congestion_ops", Link = true)]
    public static class Linked
    {
        public const string Name = "nbpf_linked";

        [StructOpsMember]
        public static void Init(KPtr<Vmlinux.Sock> sk) { }

        [StructOpsMember]
        public static void CongAvoid(KPtr<Vmlinux.Sock> sk, uint ack, uint acked) { }

        [StructOpsMember]
        public static uint Ssthresh(KPtr<Vmlinux.Sock> sk) => 2;

        [StructOpsMember]
        public static uint UndoCwnd(KPtr<Vmlinux.Sock> sk) => 2;
    }
}

/// <summary>
/// A sched_ext scheduler that leaves scheduling to the kernel's defaults and counts when its tasks start to run: it takes only the tasks that ask for
/// <c>SCHED_EXT</c> (<c>SCX_OPS_SWITCH_PARTIAL</c>). Slots of <c>calls</c>: 0 runs of <c>init</c>, 1 of <c>running</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class PartialScheduler
{
    [MaxEntries(2)] static ArrayMap<uint, ulong> calls;

    [StructOps("sched_ext_ops")]
    public static class Scheduler
    {
        public const string Name = "nbpf_partial";
        public const ulong Flags = 1UL << 3;

        [StructOpsMember(Sleepable = true)]
        public static int Init()
        {
            var entry = calls.Lookup(0);
            if (!entry.IsNull)
                Atomic.Add(ref entry.Value, 1);
            return 0;
        }

        [StructOpsMember]
        public static void Running(KPtr<Vmlinux.TaskStruct> p)
        {
            var entry = calls.Lookup(1);
            if (!entry.IsNull)
                Atomic.Add(ref entry.Value, 1);
        }
    }
}
