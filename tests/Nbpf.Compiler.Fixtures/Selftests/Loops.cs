// Kernel selftests rewritten in C#, for the verifier shapes the compiler must produce (COMPILER.md, "What M14 settled" says which and why). Each class
// names the program of tools/testing/selftests/bpf/progs it follows, at Linux v6.12, which is GPL-2.0 as this repository is.

using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// <c>loop1.c</c> (<c>nested_loops</c>): two nested loops, the inner bounded by the outer's counter, with a branch on the counter that picks what is
/// added. The selftest runs <c>j</c> to 300; the compiler's estimate of what the verifier walks is over its million at that, so this runs to 250. The
/// selftest reads <c>PT_REGS_RC</c> of a raw tracepoint's context, which is one of its arguments; here it is the first.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SelftestLoop1
{
    [RawTracepoint("kfree_skb")]
    public static int NestedLoops(RawTracepointContext ctx)
    {
        var sum = 0;
        int m;
        for (var j = 0; j < 250; j++)
            for (var i = 0; i < j; i++)
            {
                if ((j & 1) != 0)
                    m = (int)ctx.Arg(0);
                else
                    m = j;
                sum += i * m;
            }

        return sum;
    }
}

/// <summary><c>loop4.c</c> (<c>combinations</c>): a loop with a branch on the context in its body, which the verifier has to walk both ways each time.</summary>
[BpfObject(License = "GPL")]
public static partial class SelftestLoop4
{
    [SocketFilter]
    public static uint Combinations(SkBuffContext skb)
    {
        uint ret = 0;
        for (var i = 0; i < 20; i++)
            if (skb.Len != 0)
                ret |= 1u << i;
        return ret;
    }
}
