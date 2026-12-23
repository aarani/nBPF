using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>What the compiler refuses of uprobes, USDT probes and multi probes. Each marked line must be reported; no other line may be.</summary>
[BpfObject]
public static class ProbeMisuse
{
    static long Sink;

    [Uprobe]
    public static int PointerOfAUserProcess(KPtr<Vmlinux.TaskStruct> task)
    {
        return task.IsNull ? 1 : 0; // error NBPF2007
    }

    [Uprobe]
    public static int SevenArguments(int a, int b, int c, int d, int e, int f, int g)
    {
        return a + g; // error NBPF2007
    }

    [UretprobeMulti]
    public static int TwoReturnValues(int result, int other)
    {
        return result + other; // error NBPF2007
    }

    [Usdt]
    public static int ThirteenArguments(int a, int b, int c, int d, int e, int f, int g, int h, int i, int j, int k, int l, int m)
    {
        return a + m; // error NBPF2007
    }

    [Usdt]
    public static int PointerArgument(KPtr<Vmlinux.TaskStruct> task)
    {
        return task.IsNull ? 1 : 0; // error NBPF2007
    }

    [Usdt]
    public static int TheWrongContext(KprobeContext ctx)
    {
        return 0; // error NBPF2007
    }

    [Usdt]
    public static int IndexThatIsNotConstant(UsdtContext ctx)
    {
        Sink = ctx.Arg(ctx.ArgCount - 1); // error NBPF2005
        return 0;
    }

    [Usdt]
    public static int IndexPastTheLast(UsdtContext ctx)
    {
        Sink = ctx.Arg(12); // error NBPF2005
        return 0;
    }

    [KprobeMulti("do_sys_openat2")]
    public static int NotThePrototype(long dfd)
    {
        return (int)dfd; // error NBPF2007
    }
}
