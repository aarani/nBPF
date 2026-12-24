using Nbpf.Kernel;

// A mistake to look at: an object created in a program.
//
// A BPF program has no heap and no garbage collector.
// To fix it, use a struct in a local variable, or keep the data in a map.
[BpfObject(License = "GPL")]
public static class Allocation
{
    [Tracepoint("sched", "sched_process_exec")]
    public static int OnExec(TracepointContext ctx)
    {
        var unused = new object(); // error NBPF2001
        return 0;
    }
}
