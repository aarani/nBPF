using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Programs that hand over to one another through a program array: Entry jumps to slot 1, which holds Second,
/// which jumps to slot 2, which holds Third. Each counts itself in <c>ran</c> before jumping, and what is after a
/// tail call is the fallback that runs only when it fails (slot empty, out of range or the chain too long). The
/// host fills the slots after load.
/// </summary>
[BpfObject]
public static partial class TailCalls
{
    [MaxEntries(4)] static ProgramArray next;
    [MaxEntries(4)] static ArrayMap<uint, ulong> ran;

    private static void Count(uint slot)
    {
        var cell = ran.Lookup(slot);
        if (!cell.IsNull)
            Atomic.Add(ref cell.Value, 1);
    }

    [Xdp]
    public static XdpAction Entry(XdpContext ctx)
    {
        Count(0);
        next.TailCall(ctx, 1);
        Count(3); // reached only when the tail call failed
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Second(XdpContext ctx)
    {
        Count(1);
        next.TailCall(ctx, 2);
        Count(3);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Third(XdpContext ctx)
    {
        Count(2);
        return XdpAction.Drop;
    }
}
