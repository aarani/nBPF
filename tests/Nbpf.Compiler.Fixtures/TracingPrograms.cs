using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Fentry and fexit programs whose arguments are typed from the function's prototype, on <c>tcp_v4_connect</c>: the kernel pointer <c>sk</c> is read with plain loads, the
/// integer arguments and the return value are C# integers. Only the calls of a thread the test has named are counted. Slots of <c>seen</c>: 0 entries, 1 entries
/// whose <c>addr_len</c> was 16 (an IPv4 address) by the typed parameter and by <c>ctx.Arg(2)</c>, 2 returns, 3 returns of 0 by both the typed return value and
/// <c>ctx.ReturnValue</c>, 4 the destination port as <c>sk</c> had it on return (network byte order), 5 the same port read through <c>sk-&gt;sk_socket-&gt;sk</c> in a function of its own,
/// 6 the same through a pointer that is one or the other.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class ConnectTracing
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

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

    private static void Count(uint slot)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            Atomic.Add(ref entry.Value, 1);
    }

    private static ushort Port(KPtr<Vmlinux.Sock> sk) => sk.SkCommon.SkcDport;

    [Fentry("tcp_v4_connect")]
    public static int Enter(FentryContext ctx, KPtr<Vmlinux.Sock> sk, KPtr<Vmlinux.SockaddrUnsized> uaddr, int addrLen)
    {
        if (!IsTheTest())
            return 0;

        Count(0);
        if (addrLen == 16 && (int)ctx.Arg(2) == 16 && !sk.IsNull && !uaddr.IsNull)
            Count(1);
        return 0;
    }

    [Fexit("tcp_v4_connect")]
    public static int Exit(FexitContext ctx, KPtr<Vmlinux.Sock> sk, ulong uaddr, int addrLen, int ret)
    {
        if (!IsTheTest())
            return 0;

        Count(2);
        if (ret == 0 && (int)ctx.ReturnValue == 0)
            Count(3);
        Store(4, sk.SkCommon.SkcDport);
        var socket = sk.SkSocket.Sk;
        Store(5, Port(socket));
        var either = addrLen == 16 ? socket : sk;
        Store(6, either.SkCommon.SkcDport);
        return 0;
    }
}

/// <summary>
/// Fentry and fexit programs on the functions the kernel has for testing them (<c>bpf_fentry_test1</c> and <c>bpf_fentry_test7</c>), which a test run of a tracing program calls:
/// <c>bpf_fentry_test1(1)</c> returns 2, and <c>bpf_fentry_test7</c> is given a null pointer, which a direct load reads as 0. Slots of <c>seen</c>: 0 the argument of test1,
/// 1 what it returned, 2 100 if test7's <c>arg-&gt;a</c> reads as null.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class FentryTest
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    private static void Store(uint slot, ulong value)
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        if (comm.Low != ExpectedLow || comm.High != ExpectedHigh)
            return;
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Fentry("bpf_fentry_test1")]
    public static int Argument(int a)
    {
        Store(0, (ulong)a);
        return 0;
    }

    [Fexit("bpf_fentry_test1")]
    public static int Result(int a, int ret)
    {
        Store(1, (ulong)(a * 100 + ret));
        return 0;
    }

    [Fentry("bpf_fentry_test7")]
    public static int Null(KPtr<Vmlinux.BpfFentryTestT> arg)
    {
        Store(2, arg.A.IsNull ? 100UL : 1);
        return 0;
    }
}

/// <summary>
/// Kprobe and kretprobe programs with typed parameters, on <c>tcp_v4_connect</c>: the arguments are read from the registers of the architecture and narrowed to their C# types.
/// Slots of <c>seen</c> (the test's thread only): 0 entries whose <c>addr_len</c> was 16 and whose <c>sk</c> was not null, 1 returns of 0, 2 the address family read through <c>sk</c>
/// (2 is <c>AF_INET</c>).
/// </summary>
[BpfObject(License = "GPL")]
public static partial class ConnectProbe
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    private static bool IsTheTest()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    private static void Count(uint slot)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            Atomic.Add(ref entry.Value, 1);
    }

    [Kprobe("tcp_v4_connect")]
    public static int Enter(KPtr<Vmlinux.Sock> sk, ulong uaddr, int addrLen)
    {
        if (!IsTheTest() || addrLen != 16 || sk.IsNull || uaddr == 0)
            return 0;

        Count(0);
        var family = seen.Lookup(2);
        if (!family.IsNull)
            family.Value = sk.SkCommon.SkcFamily;
        return 0;
    }

    [Kretprobe("tcp_v4_connect")]
    public static int Return(int ret)
    {
        if (IsTheTest() && ret == 0)
            Count(1);
        return 0;
    }
}

/// <summary>
/// The pointers an fentry program may and may not read with a plain load, on <c>wake_up_new_task</c>: one that a loop moves up the parents of the new task, a function
/// called with such pointers only (<c>Pid</c>), and one called with the task the verifier knows and with <c>Vmlinux.CurrentTask()</c>, which it does not (<c>Tgid</c>),
/// so it probe reads. Slots of <c>seen</c>: 0 how many parents there are up to process 1, 1 the new task's thread group, 2 the current task's, 3 the new task's id.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class NewTask
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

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

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Pid(KPtr<Vmlinux.TaskStruct> task) => task.Pid;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Tgid(KPtr<Vmlinux.TaskStruct> task) => task.Tgid;

    [Fentry("wake_up_new_task")]
    public static int Woken(KPtr<Vmlinux.TaskStruct> p)
    {
        if (!IsTheTest())
            return 0;

        var task = p;
        uint parents = 0;
        while (parents < 16 && Pid(task) > 1)
        {
            task = task.RealParent;
            parents++;
        }

        Store(0, parents);
        Store(1, (ulong)Tgid(p));
        Store(2, (ulong)Tgid(Vmlinux.CurrentTask()));
        Store(3, (ulong)Pid(p));
        return 0;
    }
}
