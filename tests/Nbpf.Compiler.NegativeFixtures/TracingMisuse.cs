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

    // The hooks of the kernel's bool_lsm_hooks answer 0 or 1: 1 is taken (no error is marked), and an errno is not.
    [Lsm("audit_rule_known")]
    public static int KnownWithOne() => 1;

    [Lsm("inode_xattr_skipcap")]
    public static int SkipsWithOne() => 1;

    [Lsm("xfrm_state_pol_flow_match")]
    public static int MatchesWithOne() => 1;

    [Lsm("xfrm_state_pol_flow_match")]
    public static int MatchesWithAnErrno() => -13; // error NBPF2007

    // Any other hook answers 0 or a negative errno, audit_rule_match too.
    [Lsm("audit_rule_match")]
    public static int RuleRefusedWithAnErrno() => -13;

    [Lsm("audit_rule_match")]
    public static int RuleMatchedWithOne() => 1; // error NBPF2007

    [Iterator("task")]
    public static int AsksForMore(IteratorContext ctx) => 2; // error NBPF2007

    [BtfTracepoint("task_newtask")]
    public static int OneArgumentTooMany(KPtr<Vmlinux.TaskStruct> task, ulong flags, int more) => 0; // error NBPF2007

    [RawTracepoint("task_newtask")]
    public static void NoResult() { } // error NBPF2007

    [RawTracepoint("bpf_test_finish", Writable = true)]
    public static int WiderThanTheBuffer(ref long err) => 0; // error NBPF2007

    [RawTracepoint("bpf_test_finish")]
    public static int NotWritable(ref int err) => 0; // error NBPF2007

    [Freplace("verdict")]
    public static int ReplacesWithAPointer(KPtr<Vmlinux.File> file) => 0; // error NBPF2007

    [Freplace("verdict")]
    public static void ReplacesWithNoResult(XdpContext ctx) { } // error NBPF2007

    [Freplace("verdict")]
    public static int ReplacesWithSixParameters(int a, int b, int c, int d, int e, int f) => 0; // error NBPF2007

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
