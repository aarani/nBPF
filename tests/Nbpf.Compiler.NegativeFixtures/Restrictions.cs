using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

public struct FlagBits
{
    public byte Flag;
}

/// <summary>A struct of the program's own, read from the packet and used through its public fields.</summary>
public struct FlowKey
{
    public uint Source;
    public ushort Port;
    public FlagBits Bits;
}

/// <summary>The context of one tracepoint, as Nbpf.Kernel.Types.Tracepoints declares each.</summary>
[TracepointEvent("sched", "sched_process_exit")]
public readonly ref struct ExitEvent;

/// <summary>Static state that does not belong to any BPF object.</summary>
public static class Elsewhere
{
    public static int Counter;
}

/// <summary>
/// One program per restriction rule (docs/compiler/restriction-checker.md). A line that ends in a marker
/// comment naming an NBPF code must be reported with exactly that code; every other line must
/// be clean. For a problem with a signature or a local, the reported line is the first
/// statement of the method. Programs without markers are the controls: they must compile.
/// </summary>
[BpfObject]
public static unsafe partial class Restrictions
{
    static int hits;                  // a global: allowed
    static readonly int limit = 5;    // a readonly global: allowed
    [MaxEntries(4)] static ArrayMap<uint, ulong> counts;

    // ------------------------------------------------------------ NBPF2001 allocation

    [Xdp]
    public static XdpAction Allocation(XdpContext ctx)
    {
        _ = new object(); // error NBPF2001
        _ = new int[4]; // error NBPF2001
        Sink(hits); // error NBPF2001
        return XdpAction.Pass;
    }

    static void Sink(object value)
    {
        hits++; // error NBPF2006
    }

    // ------------------------------------------------------------ NBPF2002 floating point

    [Xdp]
    public static XdpAction FloatingPoint(XdpContext ctx)
    {
        hits = (int)(hits * 1.5); // error NBPF2002
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2003 exceptions

    [Xdp]
    public static XdpAction Throws(XdpContext ctx)
    {
        if (hits < 0) throw null!; // error NBPF2003
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction TryFinally(XdpContext ctx)
    {
        try { hits++; } finally { hits--; } // error NBPF2003
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CheckedArithmetic(XdpContext ctx)
    {
        _ = checked(hits + 1); // error NBPF2003
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2004 indirect calls

    static int One() => 1;

    [Xdp]
    public static XdpAction FunctionPointer(XdpContext ctx)
    {
        _ = ((delegate*<int>)&One)(); // error NBPF2004
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2005 disallowed calls

    static int Identity<T>(T value) => hits;

    [Xdp]
    public static XdpAction FrameworkCall(XdpContext ctx)
    {
        _ = Environment.TickCount; // error NBPF2005
        _ = Identity(hits); // error NBPF2005
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2006 unsupported types

    static void TakesString(string text)
    {
        hits++; // error NBPF2006
    }

    [Xdp]
    public static XdpAction Strings(XdpContext ctx)
    {
        TakesString("x"); // error NBPF2006
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2007 signatures

    static int Six(int a, int b, int c, int d, int e, int f)
    {
        return a + f; // error NBPF2007
    }

    static int PacketAndFour(Packet p, int a, int b, int c, int d)
    {
        return a + d; // error NBPF2007
    }

    static int FourAndPacket(Packet p, int a, int b, int c)
    {
        return a + c; // five registers: allowed
    }

    [Xdp]
    public static XdpAction CallsTheCallees(XdpContext ctx)
    {
        var p = ctx.Packet;
        hits += Six(1, 2, 3, 4, 5, 6);
        hits += PacketAndFour(p, 1, 2, 3, 4);
        hits += FourAndPacket(p, 1, 2, 3);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction TwoParameters(XdpContext ctx, int extra)
    {
        return XdpAction.Pass; // error NBPF2007
    }

    [Xdp]
    public static bool WrongReturn(XdpContext ctx)
    {
        return true; // error NBPF2007
    }

    // ------------------------------------------------------------ NBPF2008 recursion

    static int Factorial(int n)
    {
        return n <= 1 ? 1 : n * Factorial(n - 1); // error NBPF2008
    }

    static int Ping(int n) => n == 0 ? 0 : Pong(n - 1);

    static int Pong(int n) => n == 0 ? 0 : Ping(n - 1); // error NBPF2008

    [Xdp]
    public static XdpAction Recursive(XdpContext ctx)
    {
        hits += Factorial(5) + Ping(3);
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2005 calls to a program

    // The programs called are declared later: unrefused, they would be compiled as callees and lose their sections.
    static XdpAction AsksAProgram(XdpContext ctx) => CleanProgram(ctx); // error NBPF2005

    [Xdp]
    public static XdpAction CallsThroughAHelper(XdpContext ctx) => AsksAProgram(ctx);

    [Xdp]
    public static XdpAction CallsAProgram(XdpContext ctx)
    {
        return CleanProgram(ctx); // error NBPF2005
    }

    [Xdp]
    public static XdpAction LoopsOverAProgram(XdpContext ctx)
    {
        int state = 0;
        Bpf.Loop(4, LoopBody, ref state); // error NBPF2005
        return XdpAction.Pass;
    }

    // Only a method with the wrong signature for a program can be a callback at all, so it has its own error too.
    [Xdp]
    public static long LoopBody(uint index, ref int state)
    {
        return 0; // error NBPF2007
    }

    // ------------------------------------------------------------ NBPF2010 static state

    [Xdp]
    public static XdpAction ForeignStatic(XdpContext ctx)
    {
        hits += Elsewhere.Counter; // error NBPF2010
        counts = null!; // error NBPF2010
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2011 struct copies

    static int ByValue(Ethhdr header)
    {
        return (int)header.HProto; // error NBPF2011
    }

    [Xdp]
    public static XdpAction StructCopies(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(out Ethhdr eth)) return XdpAction.Pass;
        var copy = eth; // error NBPF2011
        hits += ByValue(eth); // error NBPF2011
        return copy.HProto == EtherType.Ip ? XdpAction.Drop : XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2012 other instructions

    [Xdp]
    public static XdpAction StackAllocation(XdpContext ctx)
    {
        byte* scratch = stackalloc byte[16]; // error NBPF2012
        scratch[0] = 1;
        return XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2007 a program's signature

    [Kprobe("do_sys_open")]
    public static int OnOpenWithTheWrongContext(XdpContext ctx)
    {
        return 0; // error NBPF2007
    }

    [Fentry("vfs_read")]
    public static int OnReadWithTheWrongParameter(int file)
    {
        return 0; // error NBPF2007
    }

    [Kprobe("do_exit")]
    public static int OnExitWithAnArgumentItDoesNotHave(long code, long more)
    {
        return 0; // error NBPF2007
    }

    [Fentry("tcp_v4_connect")]
    public static int ConnectCannotBeRefused(FentryContext ctx)
    {
        return (int)ctx.Arg(2); // error NBPF2007
    }

    [Tracepoint("sched", "sched_process_exec")]
    public static int OnAnotherEventsContext(ExitEvent ctx)
    {
        return 0; // error NBPF2007
    }

    [CgroupSkb(CgroupSkbHook.Ingress)]
    public static int AnIngressProgramCannotReportCongestion(SkBuffContext ctx)
    {
        return 2; // error NBPF2007
    }

    [CgroupSockAddr(CgroupSockAddrHook.RecvMsg4)]
    public static int AReceiveCannotBeRefused(SockAddrContext ctx)
    {
        return 0; // error NBPF2007
    }

    [CgroupDevice]
    public static int AValueTheCompilerCannotSee(CgroupDevContext ctx)
    {
        return (int)ctx.Major; // error NBPF2007
    }

    [SockOps]
    public static int TheWrongContextForSockOps(SkBuffContext ctx)
    {
        return 1; // error NBPF2007
    }

    [SkLookup]
    public static XdpAction TheWrongVerdict(SkLookupContext ctx)
    {
        return XdpAction.Pass; // error NBPF2007
    }

    [CgroupSkb((CgroupSkbHook)5)]
    public static int AHookItsEnumDoesNotHave(SkBuffContext ctx)
    {
        return 1; // error NBPF2007
    }

    [Lwt((LwtHook)9)]
    public static BpfRetCode ATunnelHookItsEnumDoesNotHave(SkBuffContext ctx)
    {
        return BpfRetCode.Ok; // error NBPF2007
    }
    // ------------------------------------------------------------ controls: all of these compile

    static int Add(int a, int b) => a + b;

    static int Checksum(ref Ethhdr header, int seed)
    {
        return seed + (int)header.HProto;
    }

    [Xdp]
    public static XdpAction CleanProgram(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(out Ethhdr eth)) return XdpAction.Pass;
        hits = Add(hits, Checksum(ref eth, limit));
        var n = counts.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return hits > 100 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ReadsFields(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out FlowKey key)) return XdpAction.Pass;
        hits += (int)key.Source + key.Port + key.Bits.Flag;
        return XdpAction.Pass;
    }

    [Xdp]
    public static int ReturnsAnInt(XdpContext ctx)
    {
        return (int)XdpAction.Pass;
    }

    // ------------------------------------------------------------ NBPF2007 a netkit program's verdict is netkit's, not tc's

    [Netkit]
    public static TcAction NetkitWithATcVerdict(SkBuffContext ctx)
    {
        return TcAction.Ok; // error NBPF2007
    }

    [Netkit(Peer = true)]
    public static NetkitAction NetkitThatIsRight(SkBuffContext ctx)
    {
        return NetkitAction.Next;
    }
}
