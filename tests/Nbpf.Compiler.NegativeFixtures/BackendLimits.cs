using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Programs the front end accepts and the backend cannot lower (NBPF4xxx). Markers work as in
/// <see cref="Restrictions"/>; the backend runs only on an object the front end accepted whole.
/// </summary>
[BpfObject]
public static partial class BackendLimits
{
    static int hits;

    [Xdp]
    public static XdpAction SignedDivision(XdpContext ctx)
    {
        hits = hits / 3; // error NBPF4001
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction UnknownHelper(XdpContext ctx)
    {
        hits = (int)Bpf.GetSmpProcessorId(); // error NBPF4002
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction UnsignedDivisionIsFine(XdpContext ctx)
    {
        hits = (int)((uint)hits / 3u);
        return XdpAction.Pass;
    }
}
