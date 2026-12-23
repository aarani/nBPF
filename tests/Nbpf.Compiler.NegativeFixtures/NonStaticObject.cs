using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// A <c>[BpfObject]</c> class that is not static (NBPF3008). The rule has no statement to point at, so the test reads this object alone.
/// </summary>
[BpfObject]
public partial class NonStaticObject
{
    [MaxEntries(1)] ArrayMap<uint, ulong> counts;
    uint seen;

    [Xdp]
    public XdpAction ReadsContext(XdpContext ctx) => ctx.Packet.Length > 64 ? XdpAction.Drop : XdpAction.Pass;

    [Xdp]
    public XdpAction UsesFields(XdpContext ctx)
    {
        var value = counts.Lookup(0);
        if (!value.IsNull)
            Atomic.Add(ref value.Value, 1);
        seen++;
        return XdpAction.Pass;
    }
}
