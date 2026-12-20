using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A key made of two fields, as a flow table has (the host builds the same struct to look an entry up).</summary>
public struct FlowKey
{
    public uint Source;
    public uint Destination;
}

/// <summary>
/// A hash map whose key is a struct: packets are counted per (source, destination), the two words at the start of the frame. The key is passed to the map
/// by reference (<c>in</c>), as the longest-prefix trie's has always been, so a struct needs no copy and a scalar key goes the same way.
/// </summary>
[BpfObject]
public static partial class FlowCounts
{
    [MaxEntries(64)] static HashMap<FlowKey, ulong> flows;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out uint source) || !ctx.Packet.TryRead(4, out uint destination))
            return XdpAction.Pass;

        FlowKey key;
        key.Source = source;
        key.Destination = destination;

        var count = flows.Lookup(key);
        if (count.IsNull)
        {
            ulong one = 1;
            flows.Update(key, one, MapUpdateFlags.NoExist);
        }
        else
            Atomic.Add(ref count.Value, 1);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Forget(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out uint source) || !ctx.Packet.TryRead(4, out uint destination))
            return XdpAction.Pass;

        FlowKey key;
        key.Source = source;
        key.Destination = destination;
        flows.Delete(key);
        return XdpAction.Pass;
    }
}
