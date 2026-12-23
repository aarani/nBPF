using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Whether an update or a delete worked, on a hash map with room for one key. <c>Insert</c> stores the packet's first byte as a key, only creating it when the second byte is 1,
/// and <c>Remove</c> deletes it; both record the answer in slot 0 of <c>seen</c>. <c>Forget</c> ignores the answers.
/// </summary>
[BpfObject]
public static partial class MapResults
{
    [MaxEntries(1)] static HashMap<uint, uint> counts;
    [MaxEntries(1)] static ArrayMap<uint, uint> seen;

    [Xdp]
    public static XdpAction Insert(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte first) || !ctx.Packet.TryRead(1, out byte which))
            return XdpAction.Pass;

        var answer = seen.Lookup(0);
        if (answer.IsNull)
            return XdpAction.Aborted;

        answer.Value = 1;
        uint key = first;
        if (!counts.Update(key, 1, which == 1 ? MapUpdateFlags.NoExist : MapUpdateFlags.Any))
            answer.Value = 0;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Remove(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte first))
            return XdpAction.Pass;

        var answer = seen.Lookup(0);
        if (answer.IsNull)
            return XdpAction.Aborted;

        uint key = first;
        bool removed = counts.Delete(key);
        answer.Value = removed ? 1u : 0u;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Forget(XdpContext ctx)
    {
        uint key = 1;
        counts.Update(key, 1);
        counts.Delete(key);
        return XdpAction.Drop;
    }
}
