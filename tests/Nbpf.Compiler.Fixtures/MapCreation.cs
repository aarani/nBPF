using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Maps created with flags: <c>[MapFlags]</c> is the kernel's <c>map_flags</c>. <c>sparse</c> is a hash map that does not preallocate its entries, and <c>locked</c> one the program
/// may only read. <c>plain</c> has none. The program counts a packet in each.
/// </summary>
[BpfObject]
public static partial class MapCreation
{
    [MaxEntries(8), MapFlags(MapCreateFlags.NoPrealloc)] static HashMap<uint, ulong> sparse;
    [MaxEntries(8), MapFlags(MapCreateFlags.NoPrealloc | MapCreateFlags.RdonlyProg)] static HashMap<uint, ulong> locked;
    [MaxEntries(8)] static HashMap<uint, ulong> plain;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        ulong one = 1;
        sparse.Update(1, in one);
        plain.Update(1, in one);
        var seen = locked.Lookup(1);
        return seen.IsNull ? XdpAction.Drop : XdpAction.Pass;
    }
}
