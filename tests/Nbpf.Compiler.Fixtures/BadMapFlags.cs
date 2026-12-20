using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>An array map created with a flag that does not exist for arrays: <c>BPF_F_NO_PREALLOC</c> is for hash-like maps. The kernel refuses the map when the object is loaded.</summary>
[BpfObject]
public static partial class BadMapFlags
{
    [MaxEntries(4), MapFlags(MapCreateFlags.NoPrealloc)] static ArrayMap<uint, ulong> array;

    [Xdp]
    public static XdpAction Pass(XdpContext ctx)
    {
        var slot = array.Lookup(0);
        return slot.IsNull ? XdpAction.Aborted : XdpAction.Pass;
    }
}
