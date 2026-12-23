using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A lookup result assigned again from a literal key inside a block: it builds only because the maps take the key <c>scoped</c>.</summary>
[BpfObject]
public static partial class ScopedKeys
{
    [MaxEntries(4)] static HashMap<uint, ulong> counts;
    [MaxEntries(4)] static LruHashMap<uint, ulong> recent;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        var count = counts.Lookup(1);
        if (count.IsNull)
        {
            count = counts.Lookup(2);
        }
        if (!count.IsNull)
            count.Value++;

        var last = recent.Lookup(1);
        if (last.IsNull)
        {
            last = recent.Lookup(2);
        }
        if (!last.IsNull)
            last.Value++;
        return XdpAction.Pass;
    }
}
