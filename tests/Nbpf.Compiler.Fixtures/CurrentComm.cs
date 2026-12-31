using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>The name of the running task as the helper writes it: the 16 bytes of <c>comm</c>, in memory order, as two 64-bit words.</summary>
public struct CommBytes
{
    public ulong Low;
    public ulong High;
}

/// <summary>
/// <c>bpf_get_current_comm</c>, a helper that fills a buffer on the stack and takes its size from the buffer's type. On every
/// <c>sys_enter_getpgid</c> the program asks for the running thread's name and counts, in the map: slot 0 the calls, slot 1 the calls where the
/// helper answered 0, slot 2 the calls where the name was the one the host set (<c>ExpectedLow</c> and <c>ExpectedHigh</c>, the 16 bytes of its own
/// thread's <c>comm</c>). Only the calls whose argument is <c>MarkerPid</c> are counted, which are the test's own: the host reads the counters one
/// at a time, so nothing else may move them. It is the argument, and not the name, that picks the calls out, because the name is what is checked.
/// It is a tracepoint, not an XDP program: XDP may not call it on 5.15.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class CurrentComm
{
    [MaxEntries(3)] static ArrayMap<uint, ulong> counts;

    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;
    static readonly int MarkerPid = 0;

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Run(Tracepoints.Syscalls.SysEnterGetpgid ctx)
    {
        if ((int)ctx.Pid != MarkerPid)
            return 0;

        var calls = counts.Lookup(0);
        var answered = counts.Lookup(1);
        var named = counts.Lookup(2);
        if (calls.IsNull || answered.IsNull || named.IsNull)
            return 0;

        CommBytes comm = default;
        long status = Bpf.GetCurrentComm(ref comm);

        calls.Value += 1;
        if (status == 0)
            answered.Value += 1;
        if (comm.Low == ExpectedLow && comm.High == ExpectedHigh)
            named.Value += 1;
        return 0;
    }
}
