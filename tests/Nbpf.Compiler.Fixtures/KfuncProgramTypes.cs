using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A kprobe session, counting the calls of the thread the host names: slots 0 and 1 the entries and returns, 2 the cookies its return runs found, added up.</summary>
[BpfObject(License = "GPL")]
public static partial class KprobeSessions
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(3)] static ArrayMap<uint, ulong> counts;

    private static void Add(uint slot, ulong value)
    {
        var found = counts.Lookup(slot);
        if (!found.IsNull)
            Atomic.Add(ref found.Value, value);
    }

    [KprobeSession]
    public static int Kernel(KprobeContext ctx)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;
        var cookie = Kfuncs.BpfSessionCookie(ctx);
        if (cookie.IsNull)
            return 0;
        if (Kfuncs.BpfSessionIsReturn(ctx))
        {
            Add(1, 1);
            Add(2, cookie.Value);
        }
        else
        {
            Add(0, 1);
            cookie.Value = 5;
        }

        return 0;
    }
}

/// <summary>A uprobe session, counting the calls of the thread the host names: slots 0 and 1 the entries and returns, 2 the cookies its return runs found, added up.</summary>
[BpfObject(License = "GPL")]
public static partial class UprobeSessions
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(3)] static ArrayMap<uint, ulong> counts;

    private static void Add(uint slot, ulong value)
    {
        var found = counts.Lookup(slot);
        if (!found.IsNull)
            Atomic.Add(ref found.Value, value);
    }

    [UprobeSession]
    public static int User(KprobeContext ctx)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return 0;
        var cookie = Kfuncs.BpfSessionCookie(ctx);
        if (cookie.IsNull)
            return 0;
        if (Kfuncs.BpfSessionIsReturn(ctx))
        {
            Add(1, 1);
            Add(2, cookie.Value);
        }
        else
        {
            Add(0, 1);
            cookie.Value = 7;
        }

        return 0;
    }
}

/// <summary>A congestion control made of the kernel's own Reno, through its kfuncs.</summary>
[BpfObject(License = "GPL")]
public static partial class CongestionKfuncs
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> calls;

    [StructOps("tcp_congestion_ops")]
    public static class Reno
    {
        public const string Name = "nbpf_reno";

        [StructOpsMember]
        public static void Init(KPtr<Vmlinux.Sock> sk)
        {
            var count = calls.Lookup(0);
            if (!count.IsNull)
                Atomic.Add(ref count.Value, 1);
        }

        [StructOpsMember]
        public static void CongAvoid(KPtr<Vmlinux.Sock> sk, uint ack, uint acked) => Kfuncs.TcpRenoCongAvoid(sk, ack, acked);

        [StructOpsMember]
        public static uint Ssthresh(KPtr<Vmlinux.Sock> sk) => Kfuncs.TcpRenoSsthresh(sk);

        [StructOpsMember]
        public static uint UndoCwnd(KPtr<Vmlinux.Sock> sk) => Kfuncs.TcpRenoUndoCwnd(sk);
    }
}

/// <summary>
/// A sched_ext scheduler with a queue of its own, for the tasks that ask for <c>SCHED_EXT</c> (<c>SCX_OPS_SWITCH_PARTIAL</c>). Slot 0 of <c>calls</c> counts
/// the tasks it queued.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SchedulerKfuncs
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> calls;

    [StructOps("sched_ext_ops")]
    public static class Queueing
    {
        public const string Name = "nbpf_queueing";
        public const ulong Flags = 1UL << 3;

        [StructOpsMember]
        public static int SelectCpu(KPtr<Vmlinux.TaskStruct> p, int prevCpu, ulong wakeFlags)
        {
            var idle = false;
            return Kfuncs.ScxBpfSelectCpuDfl(p, prevCpu, wakeFlags, ref idle);
        }

        [StructOpsMember]
        public static void Enqueue(KPtr<Vmlinux.TaskStruct> p, ulong enqFlags)
        {
            var count = calls.Lookup(0);
            if (!count.IsNull)
                Atomic.Add(ref count.Value, 1);
            Kfuncs.ScxBpfDsqInsert(p, 42, 20_000_000, enqFlags); // the queue, and the default slice
        }

        [StructOpsMember]
        public static void Dispatch(int cpu, KPtr<Vmlinux.TaskStruct> prev) => Kfuncs.ScxBpfDsqMoveToLocal(42);

        [StructOpsMember(Sleepable = true)]
        public static int Init()
        {
            var result = Kfuncs.ScxBpfCreateDsq(42, -1);
            if (result != 0)
            {
                Kfuncs.ScxBpfError("nbpf: no queue, %d", result);
                // Without arguments too: nothing runs these, and the verifier checks each.
                Kfuncs.ScxBpfError("nbpf: no queue");
                Kfuncs.ScxBpfDump("nbpf: no queue");
                Kfuncs.ScxBpfExit(1, "nbpf: no queue");
            }

            return result;
        }
    }
}

/// <summary>
/// The two sched_ext kfuncs whose own names have a "___v2" suffix (Linux 6.19), which the object declares with one more for libbpf to drop. A
/// scheduler like <see cref="SchedulerKfuncs"/>; slot 0 of <c>calls</c> counts the tasks it queued.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SchedulerSuffixedKfuncs
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> calls;

    [StructOps("sched_ext_ops")]
    public static class Suffixed
    {
        public const string Name = "nbpf_suffixed";
        public const ulong Flags = 1UL << 3;

        // Without it the kernel puts a woken task on an idle CPU itself, and Enqueue is not asked.
        [StructOpsMember]
        public static int SelectCpu(KPtr<Vmlinux.TaskStruct> p, int prevCpu, ulong wakeFlags)
        {
            var idle = false;
            return Kfuncs.ScxBpfSelectCpuDfl(p, prevCpu, wakeFlags, ref idle);
        }

        [StructOpsMember]
        public static void Enqueue(KPtr<Vmlinux.TaskStruct> p, ulong enqFlags)
        {
            if (Kfuncs.ScxBpfDsqInsertV2(p, 42, 20_000_000, enqFlags))
            {
                var count = calls.Lookup(0);
                if (!count.IsNull)
                    Atomic.Add(ref count.Value, 1);
            }
        }

        [StructOpsMember]
        public static void Dispatch(int cpu, KPtr<Vmlinux.TaskStruct> prev)
        {
            Kfuncs.ScxBpfDsqMoveToLocal(42);
            // Never at run time: the verifier, which cannot tell, checks the call.
            if (cpu < 0)
                Kfuncs.ScxBpfReenqueueLocalV2();
        }

        [StructOpsMember(Sleepable = true)]
        public static int Init() => Kfuncs.ScxBpfCreateDsq(42, -1);
    }
}

/// <summary>A line without arguments in the program's standard output (<c>bpf_stream_vprintk</c>, Linux 6.17); passes the packet when it was written.</summary>
[BpfObject(License = "GPL")]
public static partial class StreamWithoutArguments
{
    [Xdp]
    public static XdpAction Line(XdpContext ctx) => Kfuncs.BpfStreamVprintk(1, "nbpf: a line\n") == 0 ? XdpAction.Pass : XdpAction.Drop;
}

/// <summary>The first bytes of a HID report.</summary>
public struct HidReport
{
    public uint First;
    public uint Second;
}

/// <summary>A HID-BPF filter that reads and changes the report of an event.</summary>
[BpfObject(License = "GPL")]
public static partial class HidKfuncs
{
    [StructOps("hid_bpf_ops")]
    public static class Events
    {
        [StructOpsMember]
        public static int HidDeviceEvent(KPtr<Vmlinux.HidBpfCtx> hctx)
        {
            var report = Kfuncs.HidBpfGetData<HidReport>(hctx, 0);
            if (!report.IsNull && report.Value.First == 1)
                report.Value.Second = 0;
            return 0;
        }
    }
}

/// <summary>A queueing discipline that drops everything it is given, which is the least one can do with a packet (<c>bpf_qdisc_skb_drop</c>).</summary>
[BpfObject(License = "GPL")]
public static partial class DroppingQueue
{
    [StructOps("Qdisc_ops")]
    public static class Dropping
    {
        public const string Id = "nbpf_drop";

        [StructOpsMember]
        // The kernel declares the third as struct sk_buff **, and takes it as struct bpf_sk_buff_ptr *, as its kfunc does.
        public static int Enqueue(KPtr<Vmlinux.SkBuff> skb, KPtr<Vmlinux.Qdisc> sch, KPtr<Vmlinux.BpfSkBuffPtr> toFree)
        {
            Kfuncs.BpfQdiscSkbDrop(skb, toFree);
            return 1; // NET_XMIT_DROP
        }

        [StructOpsMember]
        public static KPtr<Vmlinux.SkBuff> Dequeue(KPtr<Vmlinux.Qdisc> sch) => default;

        [StructOpsMember]
        public static int Init(KPtr<Vmlinux.Qdisc> sch) => 0;

        [StructOpsMember]
        public static void Reset(KPtr<Vmlinux.Qdisc> sch) { }

        [StructOpsMember]
        public static void Destroy(KPtr<Vmlinux.Qdisc> sch) { }
    }
}
