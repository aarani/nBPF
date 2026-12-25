using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

[InlineArray(16)]
public struct SelftestComm
{
    private byte _first;
}

/// <summary>The selftest's <c>struct sample</c>.</summary>
public struct SelftestSample
{
    public int Pid;
    public int Sequence;
    public long Value;
    public SelftestComm Comm;
}

/// <summary>
/// <c>test_ringbuf.c</c> (<c>test_ringbuf</c>), at Linux v6.12: a record reserved in a ring buffer, filled through its pointer (a helper writes the name of the
/// command into it), and then either copied out again and discarded or submitted, with the buffer's positions queried after. The selftest attaches it by fentry
/// to <c>sys_getpgid</c>, whose name differs by architecture; here it is the system call's tracepoint. It keeps to the selftest's thread by its
/// <c>comm</c> rather than by its pid, which differs inside a PID namespace.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SelftestRingbuf
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(65536)] static RingBuffer ringbuf;

    // inputs
    static readonly long value = 0;

    // outputs
    static ulong total;
    static ulong discarded;
    static ulong dropped;
    static ulong availData;
    static ulong ringSize;
    static ulong consPos;
    static ulong prodPos;

    // inner state
    static ulong seq;

    private static bool IsTheThread()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int TestRingbuf(TracepointContext ctx)
    {
        if (!IsTheThread())
            return 0;

        var sample = ringbuf.Reserve<SelftestSample>();
        if (sample.IsNull)
        {
            Atomic.Add(ref dropped, 1);
            return 0;
        }

        sample.Value.Pid = (int)(Bpf.GetCurrentPidTgid() >> 32);
        Bpf.GetCurrentComm(ref sample.Value.Comm);
        sample.Value.Value = value;

        var sequence = (int)seq;
        seq++;
        sample.Value.Sequence = sequence;
        Atomic.Add(ref total, 1);

        if ((sequence & 1) != 0)
        {
            // copy from the reserved record to a new one, and discard the reserved one
            ringbuf.Output(in sample.Value);
            ringbuf.Discard(sample);
            Atomic.Add(ref discarded, 1);
        }
        else
        {
            ringbuf.Submit(sample);
        }

        availData = ringbuf.Query(RingbufQueryFlags.AvailData);
        ringSize = ringbuf.Query(RingbufQueryFlags.RingSize);
        consPos = ringbuf.Query(RingbufQueryFlags.ConsPos);
        prodPos = ringbuf.Query(RingbufQueryFlags.ProdPos);
        return 0;
    }
}
