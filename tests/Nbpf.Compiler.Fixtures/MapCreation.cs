using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Maps created with flags: <c>[MapFlags]</c> is the kernel's <c>map_flags</c>. <c>sparse</c> is a hash map that does not preallocate its entries, and <c>locked</c> one the program
/// may only read. <c>plain</c> has none, and <c>queue</c> and <c>stack</c> are sequence maps with flags of their own. The program counts a packet in each hash map and pushes to the other two.
/// </summary>
[BpfObject]
public static partial class MapCreation
{
    [MaxEntries(8), MapFlags(MapCreateFlags.NoPrealloc)] static HashMap<uint, ulong> sparse;
    [MaxEntries(8), MapFlags(MapCreateFlags.NoPrealloc | MapCreateFlags.RdonlyProg)] static HashMap<uint, ulong> locked;
    [MaxEntries(8)] static HashMap<uint, ulong> plain;
    [MaxEntries(8), MapFlags(MapCreateFlags.WronlyProg)] static QueueMap<ulong> queue;
    [MaxEntries(8), MapFlags(MapCreateFlags.Rdonly)] static StackMap<ulong> stack;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        ulong one = 1;
        sparse.Update(1, in one);
        plain.Update(1, in one);
        queue.Push(in one);
        stack.Push(in one);
        var seen = locked.Lookup(1);
        return seen.IsNull ? XdpAction.Drop : XdpAction.Pass;
    }
}
