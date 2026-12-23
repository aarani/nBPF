using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Maps pinned by name: <c>[PinByName]</c> is libbpf's <c>__uint(pinning, LIBBPF_PIN_BY_NAME)</c>, so the loader pins each under
/// <c>/sys/fs/bpf</c> (or <c>BpfLoadOptions.PinRootPath</c>) and the next load takes it, with what it holds. <c>sparse</c> has creation flags
/// as well, and <c>recent</c> is a queue, which has no keys. The program counts a packet in the pinned and unpinned maps.
/// </summary>
[BpfObject]
public static partial class PinnedMaps
{
    [MaxEntries(4), PinByName] static HashMap<uint, ulong> shared_counts;
    [MaxEntries(4), PinByName, MapFlags(MapCreateFlags.NoPrealloc)] static HashMap<uint, ulong> sparse;
    [MaxEntries(4), PinByName] static QueueMap<ulong> recent;
    [MaxEntries(1)] static ArrayMap<uint, ulong> own_count;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        var key = 0u;
        ulong first = 1;
        sparse.Update(key, in first);
        recent.Push(in first);
        var shared = shared_counts.Lookup(key);
        if (shared.IsNull)
        {
            ulong one = 1;
            shared_counts.Update(key, in one);
        }
        else
        {
            Atomic.Add(ref shared.Value, 1UL);
        }

        var mine = own_count.Lookup(key);
        if (!mine.IsNull)
            Atomic.Add(ref mine.Value, 1UL);
        return XdpAction.Pass;
    }
}
