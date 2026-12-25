using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A map is always there, and is not a value: asking for it in any of the ways C# has is refused. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class MapNullChecks
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> counts;
    [MaxEntries(4)] static ArrayMap<uint, ulong> others;
    [MaxEntries(4096)] static RingBuffer events;

    [Xdp]
    public static XdpAction Equal(XdpContext ctx) => counts == null ? XdpAction.Drop : XdpAction.Pass; // error NBPF2006

    [Xdp]
    public static XdpAction NotEqual(XdpContext ctx)
    {
        if (counts != null) // error NBPF2006
            return XdpAction.Drop;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction IsNull(XdpContext ctx) => counts is null ? XdpAction.Drop : XdpAction.Pass; // error NBPF2006

    [Xdp]
    public static XdpAction IsNotNull(XdpContext ctx)
    {
        if (counts is not null) // error NBPF2006
            return XdpAction.Drop;
        return XdpAction.Pass;
    }

    [Xdp]
    public static int Kept(XdpContext ctx)
    {
        bool present = counts != null; // error NBPF2006
        return present ? 1 : 2;
    }

    [Xdp]
    public static XdpAction Conditional(XdpContext ctx)
    {
        events?.Output(1u); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Local(XdpContext ctx)
    {
        var map = counts;
        if (map == null) // error NBPF2006
            return XdpAction.Drop;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Between(XdpContext ctx) => counts == others ? XdpAction.Drop : XdpAction.Pass; // error NBPF2006
}
