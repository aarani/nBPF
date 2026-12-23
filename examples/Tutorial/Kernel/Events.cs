using System.Runtime.CompilerServices;
using Nbpf.Kernel;

/// <summary>Sixteen bytes, the size of a command name in the kernel.</summary>
[InlineArray(16)]
public struct Name16
{
    private byte first;
}

/// <summary>What the program sends for every exec. The application reads this very type.</summary>
public struct ExecEvent
{
    public uint Pid;
    public uint Uid;
    public Name16 Command;
}

[BpfObject(License = "GPL")]
public static partial class Events
{
    // 64 KiB of ring buffer. The size is in bytes and must be a power of two.
    [MaxEntries(1 << 16)] static RingBuffer<ExecEvent> execs;

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        ExecEvent e = default;
        e.Pid = (uint)(Bpf.GetCurrentPidTgid() >> 32);
        e.Uid = (uint)Bpf.GetCurrentUidGid();
        Bpf.GetCurrentComm(ref e.Command);

        execs.Output(e);
        return 0;
    }
}
