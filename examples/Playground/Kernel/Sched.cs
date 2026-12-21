using Nbpf.Kernel;

namespace Playground.Kernel;

/// <summary>A process that has just exec'ed, as the host reads it from the ring buffer: 32 bytes. The host uses this very type.</summary>
public struct ExecEvent
{
    public uint Pid;
    public uint Parent;
    /// <summary>The first 8 bytes of <c>task_struct.comm</c> (the command name), little endian.</summary>
    public ulong Comm;
    /// <summary><c>mm_struct.map_count</c>: how many memory mappings the new image has. Read through two kernel structures.</summary>
    public ulong Mappings;
    /// <summary>Nanoseconds since boot.</summary>
    public ulong Time;
}

/// <summary>A new process or thread (a successful <c>kernel_clone</c>), as the host reads it from the ring buffer: 24 bytes. The host uses this very type.</summary>
public struct CloneEvent
{
    /// <summary>The cloning process, as the kernel's root pid namespace numbers it.</summary>
    public uint Parent;
    /// <summary>The new process or thread, as the cloning process numbers it. This differs from the root's numbering only inside a pid namespace, which is what a container is.</summary>
    public uint Child;
    /// <summary>The first 8 bytes of the cloning thread's command name, little endian.</summary>
    public ulong Comm;
    /// <summary>How long <c>kernel_clone</c> took, from the kprobe to the kretprobe: nanoseconds.</summary>
    public ulong Nanos;
}

/// <summary>The name of the running thread as <c>bpf_get_current_comm</c> writes it: the 16 bytes of <c>comm</c>, in memory order, as two 64-bit words.</summary>
struct CommBytes
{
    public ulong Low;
    public ulong High;
}

/// <summary>
/// Reads the scheduler's view of the world: every exec, from a tracepoint (with fields pulled out of <c>task_struct</c> and
/// <c>mm_struct</c>, which come from two different packages), and every new process and thread, from a kprobe and a kretprobe on <c>kernel_clone</c>, which <c>fork</c>, <c>vfork</c> and <c>clone</c> (a thread) all end in.
///
/// A tracepoint is a stable name the kernel promises to keep, with its arguments laid out for you. A kprobe goes anywhere: <c>kernel_clone</c>
/// has no tracepoint that spans a whole clone, so the pair times it, the kprobe on the way in and the kretprobe, which sees the
/// return value, on the way out.
///
/// The kernel field reads are CO-RE: the offsets the compiler wrote into the object are fixed up by the loader against the running
/// kernel's own BTF, so one object works across kernel versions.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class Sched
{
    [MaxEntries(1 << 16)] static RingBuffer<ExecEvent> execs;

    [MaxEntries(1 << 16)] static RingBuffer<CloneEvent> clones;

    /// <summary>Thread id to the <c>ktime</c> its <c>kernel_clone</c> began, until the kretprobe takes it out.</summary>
    [MaxEntries(8192)] static HashMap<uint, ulong> cloneStarted;

    /// <summary>How many clones failed (<c>kernel_clone</c> returned a negative errno) since the program was loaded, a global in <c>.bss</c>: the host reads it as a property.</summary>
    static ulong cloneFailures;

    [Tracepoint("sched", "sched_process_exec")]
    public static int Exec(TracepointContext ctx)
    {
        var task = Vmlinux.CurrentTask();

        // The command name is an array of bytes in the task; pack the first eight into a number. A bounded loop over an array
        // read element by element.
        ulong comm = 0;
        for (int i = 0; i < 8; i++)
            comm |= (ulong)task.Comm(i) << (i * 8);

        ExecEvent e;
        e.Pid = (uint)task.Tgid;
        e.Parent = (uint)task.RealParent.Tgid;
        e.Comm = comm;
        var mm = task.Mm;
        e.Mappings = mm.IsNull ? 0UL : (ulong)mm.MapCount;
        e.Time = Bpf.KtimeGetNs();
        execs.Output(e);
        return 0;
    }

    [Kprobe("kernel_clone")]
    public static int CloneEnter(KprobeContext ctx)
    {
        var tid = (uint)Bpf.GetCurrentPidTgid();
        var now = Bpf.KtimeGetNs();
        cloneStarted.Update(tid, now);
        return 0;
    }

    [Kretprobe("kernel_clone")]
    public static int CloneReturn(KprobeContext ctx)
    {
        var id = Bpf.GetCurrentPidTgid();
        var tid = (uint)id;
        var now = Bpf.KtimeGetNs();

        var since = cloneStarted.Lookup(tid);
        if (since.IsNull) return 0; // a clone that began before this program was attached
        var took = now - since.Value;
        cloneStarted.Delete(tid);

        // kernel_clone returns the new process's id, or a negative errno.
        var child = (long)ctx.ReturnValue;
        if (child <= 0)
        {
            Atomic.Add(ref cloneFailures, 1);
            return 0;
        }

        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);

        CloneEvent e;
        e.Parent = (uint)(id >> 32);
        e.Child = (uint)child;
        e.Comm = comm.Low;
        e.Nanos = took;
        clones.Output(e);
        return 0;
    }
}
