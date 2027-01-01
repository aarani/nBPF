using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// <c>tailcall3.c</c>, at Linux v6.12: many tail call sites for the same three slots, which the kernel has to patch one and all. The selftest's programs are tc
/// classifiers; here they are XDP programs, the type <c>TailCall</c> takes.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SelftestTailCall3
{
    [MaxEntries(3)] static ProgramArray jmpTable;

    [Xdp]
    public static int Classifier0(XdpContext ctx) => 0;

    [Xdp]
    public static int Classifier1(XdpContext ctx) => 1;

    [Xdp]
    public static int Classifier2(XdpContext ctx) => 2;

    [Xdp]
    public static int Entry(XdpContext ctx)
    {
        // Multiple locations to make sure all of them are patched.
        jmpTable.TailCall(ctx, 0);
        jmpTable.TailCall(ctx, 0);
        jmpTable.TailCall(ctx, 0);
        jmpTable.TailCall(ctx, 0);

        jmpTable.TailCall(ctx, 1);
        jmpTable.TailCall(ctx, 1);
        jmpTable.TailCall(ctx, 1);
        jmpTable.TailCall(ctx, 1);

        jmpTable.TailCall(ctx, 2);
        jmpTable.TailCall(ctx, 2);
        jmpTable.TailCall(ctx, 2);
        jmpTable.TailCall(ctx, 2);

        return 3;
    }
}

/// <summary>
/// <c>tailcall_bpf2bpf2.c</c>, at Linux v6.12: a tail call made in a subprogram, which the verifier has to follow across the call. XDP programs here, the type
/// <c>TailCall</c> takes; the selftest's <c>load_byte</c> is a read of the packet.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SelftestTailCallInSubprogram
{
    [MaxEntries(2)] static ProgramArray jmpTable;

    static ulong count;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int SubprogTail(XdpContext ctx)
    {
        if (ctx.Packet.TryRead(0, out byte first) && first != 0)
            jmpTable.TailCall(ctx, 1);
        else
            jmpTable.TailCall(ctx, 0);
        return 1;
    }

    [Xdp]
    public static int Classifier0(XdpContext ctx)
    {
        count++;
        return SubprogTail(ctx);
    }

    [Xdp]
    public static int Entry(XdpContext ctx)
    {
        jmpTable.TailCall(ctx, 0);
        return 0;
    }
}
