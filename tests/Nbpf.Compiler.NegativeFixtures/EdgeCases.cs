using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>The edge cases of the restrictions: the other ways in which each rule is broken. Read like <see cref="Restrictions"/>.</summary>
[BpfObject]
public static unsafe partial class EdgeRestrictions
{
    static int hits;
    [MaxEntries(1)] static ArrayMap<uint, ulong> counts;

    [DllImport("libc")]
    private static extern int getpid();

    [Xdp]
    public static XdpAction Extern(XdpContext ctx)
    {
        hits = getpid(); // error NBPF2005
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ parameters and return types of a function

    static int Sum(FlowKey key)
    {
        return (int)key.Source; // error NBPF2011
    }

    static int Halve(double x)
    {
        hits++; // error NBPF2002
        return 0;
    }

    static void Store(ArrayMap<uint, ulong> map)
    {
        hits++; // error NBPF2006
    }

    static double Ratio()
    {
        return 1.5; // error NBPF2002
    }

    [Xdp]
    public static XdpAction BadCallees(XdpContext ctx)
    {
        FlowKey key = default;
        hits += Sum(key); // error NBPF2011
        hits += Halve(1.0); // error NBPF2002
        Store(counts);
        _ = Ratio();
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ what a program returns

    [Tracepoint("sched", "sched_process_exit")]
    public static long TracepointReturnsALong(TracepointContext ctx)
    {
        return 0; // error NBPF2007
    }

    [Tc]
    public static uint ClassifierReturnsAUint(SkBuffContext skb)
    {
        return 0; // error NBPF2007
    }

    // ------------------------------------------------------------ objects, and functions given to helpers

    private sealed class Counter
    {
        public int Next() => hits;
    }

    [Xdp]
    public static XdpAction InstanceMethodOfAClass(XdpContext ctx)
    {
        hits = ((Counter)null!).Next(); // error NBPF2005
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction LambdaAsACallback(XdpContext ctx)
    {
        Total total = default;
        counts.ForEach((ref uint k, ref ulong v, ref Total t) => 0, ref total); // error NBPF2004
        return XdpAction.Pass;
    }

    static long CallsItself(ref uint key, ref ulong value, ref Total total)
    {
        counts.ForEach(CallsItself, ref total); // error NBPF2008
        return 0;
    }

    [Xdp]
    public static XdpAction RecursiveCallback(XdpContext ctx)
    {
        Total total = default;
        counts.ForEach(CallsItself, ref total);
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ typed references

    [Xdp]
    public static XdpAction TypedReference(XdpContext ctx)
    {
        var x = 1;
        _ = __makeref(x); // error NBPF2012
        return XdpAction.Pass;
    }
}

public struct Total
{
    public ulong Sum;
}

/// <summary>The indexes and values of contexts that have to be known when the program is compiled.</summary>
[BpfObject]
public static partial class EdgeContexts
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> counts;

    static ulong Returned(FexitContext ctx) => ctx.ReturnValue; // error NBPF2005

    [Fexit("tcp_v4_connect")]
    public static int ReturnValueInACallee(FexitContext ctx)
    {
        var x = Returned(ctx); // error NBPF2005
        return 0;
    }

    [Fentry("tcp_v4_connect")]
    public static int ArgumentIndexThatIsNotAConstant(FentryContext ctx)
    {
        var i = (int)Bpf.KtimeGetNs();
        var a = ctx.Arg(i); // error NBPF2005
        return 0;
    }

    [PerfEvent]
    public static int RegisterIndexThatIsNotAConstant(PerfEventContext ctx)
    {
        var i = (int)Bpf.KtimeGetNs();
        var a = ctx.Arg(i); // error NBPF2005
        return 0;
    }

    [Fexit("an_unknown_function_of_a_module")]
    public static int ReturnValueOfAnUnknownFunction(FexitContext ctx)
    {
        var x = ctx.ReturnValue; // error NBPF2005
        return 0;
    }
}

/// <summary>Types with no layout where the compiler needs their size, and text that has to be a literal.</summary>
[BpfObject]
public static unsafe partial class EdgeTypes
{
    public struct WithADate
    {
        public int Stamp;
        public DateTime When;
    }

    [MaxEntries(4096)] static RingBuffer<WithADate> typed;
    [MaxEntries(4096)] static RingBuffer untyped;

    [Xdp]
    public static XdpAction EventWithNoLayout(XdpContext ctx)
    {
        var record = typed.Reserve(); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction RecordOfATypeWithNoLayout(XdpContext ctx)
    {
        var record = untyped.Reserve<WithADate>(); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction PacketCheckOfATypeWithNoLayout(XdpContext ctx)
    {
        if (ctx.Packet.Has<WithADate>(0)) // error NBPF2006
            return XdpAction.Drop;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction SizeOfAStructWithNoLayout(XdpContext ctx)
    {
        return (XdpAction)sizeof(WithADate); // error NBPF2006
    }

    [Xdp]
    public static XdpAction TextThatIsNotALiteral(XdpContext ctx)
    {
        Bpf.TracePrintk(ctx.IngressIfindex > 1 ? "one" : "two"); // error NBPF2005
        return XdpAction.Pass;
    }
}
/// <summary>Declarations of a <c>[BpfObject]</c> with no line to mark: the test reads each one's message.</summary>
[BpfObject(License = "GPL")]
public static partial class EdgeDeclarations
{
    [Ksym] static int notAPerCpuPointer;                                // NBPF3003
    [MaxEntries(4)] static LpmTrieMap<decimal, ulong> noLayoutKey;      // NBPF2006
}

/// <summary>A struct_ops class that nothing compiles: it is not nested in a [BpfObject] class.</summary>
[StructOps("tcp_congestion_ops")]
public static class StrayStructOps;

[BpfObject(License = "GPL")]
public static partial class EdgeStructOps
{
    [StructOpsMember]
    public static void OutsideAStructOpsClass() { } // error NBPF2007

    [StructOps("no_such_structure")]
    public static class Unknown; // NBPF2006, about the class

    [StructOps("tcp_congestion_ops")]
    public static class Members
    {
        public const string Name = "nbpf_edges";
        public static int Field; // NBPF2010, about the field

        [StructOpsMember("release")]
        public static void Generic<T>(KPtr<Vmlinux.Sock> sk) where T : unmanaged { } // error NBPF2007

        [StructOpsMember("flags")]
        public static void NotAFunction() { } // error NBPF2007
    }
}

/// <summary>A jump into the middle of a loop: a loop with two ways in, which has no counter to bound.</summary>
[BpfObject]
public static partial class EdgeLoops
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> counts;

    [Xdp]
    public static XdpAction TwoWaysIn(XdpContext ctx)
    {
        var i = 0;
        ulong sum = 0;
        if (ctx.IngressIfindex > 1)
            goto middle;
    top:
        sum += 1; // error NBPF6001
    middle:
        sum += (ulong)i;
        if (++i < 10)
            goto top;
        return sum > 5 ? XdpAction.Drop : XdpAction.Pass;
    }
}

/// <summary>A program that fits in its stack until the registers run out: every value is still needed after the next call, so most are spilled.</summary>
[BpfObject]
public static partial class EdgeSpills
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction TooManyLiveValues(XdpContext ctx)
    {
        var v0 = Bpf.KtimeGetNs(); // error NBPF2009
        var v1 = Bpf.KtimeGetNs();
        var v2 = Bpf.KtimeGetNs();
        var v3 = Bpf.KtimeGetNs();
        var v4 = Bpf.KtimeGetNs();
        var v5 = Bpf.KtimeGetNs();
        var v6 = Bpf.KtimeGetNs();
        var v7 = Bpf.KtimeGetNs();
        var v8 = Bpf.KtimeGetNs();
        var v9 = Bpf.KtimeGetNs();
        var v10 = Bpf.KtimeGetNs();
        var v11 = Bpf.KtimeGetNs();
        var v12 = Bpf.KtimeGetNs();
        var v13 = Bpf.KtimeGetNs();
        var v14 = Bpf.KtimeGetNs();
        var v15 = Bpf.KtimeGetNs();
        var v16 = Bpf.KtimeGetNs();
        var v17 = Bpf.KtimeGetNs();
        var v18 = Bpf.KtimeGetNs();
        var v19 = Bpf.KtimeGetNs();
        var v20 = Bpf.KtimeGetNs();
        var v21 = Bpf.KtimeGetNs();
        var v22 = Bpf.KtimeGetNs();
        var v23 = Bpf.KtimeGetNs();
        var v24 = Bpf.KtimeGetNs();
        var v25 = Bpf.KtimeGetNs();
        var v26 = Bpf.KtimeGetNs();
        var v27 = Bpf.KtimeGetNs();
        var v28 = Bpf.KtimeGetNs();
        var v29 = Bpf.KtimeGetNs();
        var v30 = Bpf.KtimeGetNs();
        var v31 = Bpf.KtimeGetNs();
        var v32 = Bpf.KtimeGetNs();
        var v33 = Bpf.KtimeGetNs();
        var v34 = Bpf.KtimeGetNs();
        var v35 = Bpf.KtimeGetNs();
        var v36 = Bpf.KtimeGetNs();
        var v37 = Bpf.KtimeGetNs();
        var v38 = Bpf.KtimeGetNs();
        var v39 = Bpf.KtimeGetNs();
        var v40 = Bpf.KtimeGetNs();
        var v41 = Bpf.KtimeGetNs();
        var v42 = Bpf.KtimeGetNs();
        var v43 = Bpf.KtimeGetNs();
        var v44 = Bpf.KtimeGetNs();
        var v45 = Bpf.KtimeGetNs();
        var v46 = Bpf.KtimeGetNs();
        var v47 = Bpf.KtimeGetNs();
        var v48 = Bpf.KtimeGetNs();
        var v49 = Bpf.KtimeGetNs();
        var v50 = Bpf.KtimeGetNs();
        var v51 = Bpf.KtimeGetNs();
        var v52 = Bpf.KtimeGetNs();
        var v53 = Bpf.KtimeGetNs();
        var v54 = Bpf.KtimeGetNs();
        var v55 = Bpf.KtimeGetNs();
        var v56 = Bpf.KtimeGetNs();
        var v57 = Bpf.KtimeGetNs();
        var v58 = Bpf.KtimeGetNs();
        var v59 = Bpf.KtimeGetNs();
        var v60 = Bpf.KtimeGetNs();
        var v61 = Bpf.KtimeGetNs();
        var v62 = Bpf.KtimeGetNs();
        var v63 = Bpf.KtimeGetNs();
        var v64 = Bpf.KtimeGetNs();
        var v65 = Bpf.KtimeGetNs();
        var v66 = Bpf.KtimeGetNs();
        var v67 = Bpf.KtimeGetNs();
        var v68 = Bpf.KtimeGetNs();
        var v69 = Bpf.KtimeGetNs();
        var slot = total.Lookup(0);
        if (!slot.IsNull)
            slot.Value = v0 + v1 + v2 + v3 + v4 + v5 + v6 + v7 + v8 + v9
                + v10 + v11 + v12 + v13 + v14 + v15 + v16 + v17 + v18 + v19
                + v20 + v21 + v22 + v23 + v24 + v25 + v26 + v27 + v28 + v29
                + v30 + v31 + v32 + v33 + v34 + v35 + v36 + v37 + v38 + v39
                + v40 + v41 + v42 + v43 + v44 + v45 + v46 + v47 + v48 + v49
                + v50 + v51 + v52 + v53 + v54 + v55 + v56 + v57 + v58 + v59
                + v60 + v61 + v62 + v63 + v64 + v65 + v66 + v67 + v68 + v69
               ;
        return XdpAction.Drop;
    }
}

/// <summary>An object linked twice, which a list cannot tell apart.</summary>
public struct TwoLinks
{
    public BpfListNode First;
    public BpfListNode Second;
}

public struct ListHolder
{
    public BpfSpinLock Lock;
    public BpfListHead<TwoLinks> Items;
}

/// <summary>A struct whose methods call each other deeper than the compiler inlines.</summary>
public struct Chain
{
    public int F0() => F1();
    public int F1() => F2();
    public int F2() => F3();
    public int F3() => F4();
    public int F4() => F5();
    public int F5() => F6();
    public int F6() => F7();
    public int F7() => F8();
    public int F8() => F9();
    public int F9() => F10();
    public int F10() => F11();
    public int F11() => F12();
    public int F12() => F13();
    public int F13() => F14();
    public int F14() => F15();
    public int F15() => F16();
    public int F16() => 1;
}

public struct Pair
{
    public uint A;
    public uint B;
}

public struct Outer
{
    public uint Tag;
    public Pair Inner;
}

[BpfObject(License = "GPL")]
public static partial class EdgeValues
{
    [Ksym] static PercpuPtr<Vmlinux.Rq> runqueues;
    [MaxEntries(1)] static ArrayMap<uint, ulong> counts;
    [MaxEntries(1)] static ArrayMap<uint, ListHolder> lists;

    static Pair Make(ref Pair source)
    {
        return source; // error NBPF2011
    }

    [Xdp]
    public static XdpAction AStructReturned(XdpContext ctx)
    {
        Pair p = default;
        _ = Make(ref p);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction AStructFieldCopied(XdpContext ctx)
    {
        Outer o = default;
        var inner = o.Inner; // error NBPF2011
        o.Inner.A = 2; // the copy is of what was there before
        return (XdpAction)inner.A;
    }

    [Tracepoint("sched", "sched_process_exit")]
    public static int AKernelVariableAssigned(TracepointContext ctx)
    {
        runqueues = default; // error NBPF2010
        return 0;
    }

    [Xdp]
    public static XdpAction StructMethodsNestedTooDeep(XdpContext ctx)
    {
        Chain chain = default;
        return chain.F0() > 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF2005
    }

    [Tc]
    public static TcAction AListOfAnObjectWithTwoLinks(SkBuffContext skb)
    {
        var state = lists.Lookup(0);
        if (state.IsNull)
            return TcAction.Ok;
        var item = Kfuncs.BpfObjNew<TwoLinks>();
        if (item.IsNull)
            return TcAction.Ok;
        Bpf.SpinLock(ref state.Value.Lock);
        Kfuncs.BpfListPushFront(ref state.Value.Items, item); // error NBPF2006
        Bpf.SpinUnlock(ref state.Value.Lock);
        return TcAction.Ok;
    }

    [Tracepoint("sched", "sched_process_exit")]
    public static int AStructureThatIsNotTheKernels(TracepointContext ctx)
    {
        var p = Kfuncs.BpfRdonlyCast<Pair>(0); // error NBPF2006
        return 0;
    }
}

/// <summary>A program that has no body to compile: an error with no line, found by the method's name.</summary>
[BpfObject]
public static class EdgeExternProgram
{
    [System.Runtime.InteropServices.DllImport("libc")]
    [Xdp]
    public static extern XdpAction NoBody(XdpContext ctx);
}
