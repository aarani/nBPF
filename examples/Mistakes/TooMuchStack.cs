using System.Runtime.CompilerServices;
using Nbpf.Kernel;

// A mistake to look at: more local variables than a program has room for.
//
// A BPF program's stack is 512 bytes, for the whole chain of calls.
// To fix it, make the buffer smaller, or keep it in an ArrayMap with one entry.
[BpfObject(License = "GPL")]
public static class TooMuchStack
{
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        Buffer text = default; // error NBPF2009
        Bpf.GetCurrentComm(ref text);
        return text[0];
    }

    [InlineArray(1024)]
    public struct Buffer
    {
        private byte first;
    }
}
