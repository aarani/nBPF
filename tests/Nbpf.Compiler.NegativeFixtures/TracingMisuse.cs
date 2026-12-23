using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Tracing, hook and struct_ops programs whose parameters, return types or returned values the kernel's prototypes or its verifier refuse.</summary>
[BpfObject(License = "GPL")]
public static partial class TracingMisuse
{
    [Lsm("file_open")]
    public static int NotTheHooksArgument(int file) => 0; // error NBPF2007

    [Lsm("file_open")]
    public static int AllowsWithAValue(KPtr<Vmlinux.File> file) => 1; // error NBPF2007

    [LsmCgroup("socket_bind")]
    public static int RefusesWithAnErrno() => -13; // error NBPF2007

    [Iterator("task")]
    public static int AsksForMore(IteratorContext ctx) => 2; // error NBPF2007

    [BtfTracepoint("task_newtask")]
    public static int OneArgumentTooMany(KPtr<Vmlinux.TaskStruct> task, ulong flags, int more) => 0; // error NBPF2007

    [RawTracepoint("task_newtask")]
    public static void NoResult() { } // error NBPF2007

    [FmodRet("security_file_open")]
    public static int WrongReturnValue(KPtr<Vmlinux.File> file, long ret) => 0; // error NBPF2007

    [Syscall]
    public static int ContextByValue(ulong context) => 0; // error NBPF2007

    [PerfEvent]
    public static int AnotherContext(XdpContext ctx) => 0; // error NBPF2007

    [StructOps("tcp_congestion_ops")]
    public static class Members
    {
        [StructOpsMember]
        public static int CongAvoid(KPtr<Vmlinux.Sock> sk) => 0; // error NBPF2007

        [StructOpsMember]
        public static uint Ssthresh(int sk) => 2; // error NBPF2007

        [StructOpsMember]
        public static void NotAMember() { } // error NBPF2007
    }
}
