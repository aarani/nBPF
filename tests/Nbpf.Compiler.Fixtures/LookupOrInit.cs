using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>Look an entry up, make it where it is missing, and use it: both ways to the use have checked for null.</summary>
[BpfObject]
public static partial class LookupOrInit
{
    public struct Tally
    {
        public ulong Packets;
        public ulong Twice;
    }

    [MaxEntries(4)] static HashMap<uint, ulong> counts;
    [MaxEntries(4)] static HashMap<uint, Tally> tallies;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        uint key = 0;
        var count = counts.Lookup(key);
        if (count.IsNull)
        {
            counts.Update(key, 0);
            count = counts.Lookup(key);
            if (count.IsNull) return XdpAction.Aborted;
        }

        count.Value++;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction CountBoth(XdpContext ctx)
    {
        uint key = 0;
        var found = tallies.Lookup(key);
        if (found.IsNull)
        {
            Tally empty = default;
            tallies.Update(key, empty);
            found = tallies.Lookup(key);
            if (found.IsNull) return XdpAction.Aborted;
        }

        ref var tally = ref found.Value;
        tally.Packets++;
        tally.Twice += 2;
        return XdpAction.Drop;
    }
}
