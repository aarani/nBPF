using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// A longest-prefix-match trie of IPv4 routes. <c>Route</c> looks the destination address of a frame up (the four bytes at offset 30, an Ethernet header and an IPv4 header's
/// first sixteen bytes in) and stores the value of the longest prefix that holds it in slot 0 of <c>routed</c>, or 0xFFFF when no prefix does. <c>Add</c> and <c>Remove</c> do what the
/// frame says to the trie: the prefix length is the byte at offset 0, the address the four bytes at offset 30, and the value the byte at offset 1.
/// </summary>
[BpfObject]
public static partial class LpmRoutes
{
    [MaxEntries(16)] static LpmTrieMap<Ipv4LpmKey, uint> routes;
    [MaxEntries(1)] static ArrayMap<uint, uint> routed;

    private static bool KeyOf(XdpContext ctx, uint prefixLength, ref Ipv4LpmKey key)
    {
        key.PrefixLength = prefixLength;
        if (!ctx.Packet.TryRead(30, out uint address))
            return false;
        key.Address = address;
        return true;
    }

    [Xdp]
    public static XdpAction Route(XdpContext ctx)
    {
        var slot = routed.Lookup(0);
        if (slot.IsNull)
            return XdpAction.Aborted;

        Ipv4LpmKey key = default;
        if (!KeyOf(ctx, 32, ref key))
            return XdpAction.Pass;

        var route = routes.Lookup(in key);
        slot.Value = route.IsNull ? 0xFFFF : route.Value;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Add(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte length) || !ctx.Packet.TryRead(1, out byte id))
            return XdpAction.Pass;

        Ipv4LpmKey key = default;
        if (!KeyOf(ctx, length, ref key))
            return XdpAction.Pass;

        uint value = id;
        routes.Update(in key, in value);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Remove(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte length))
            return XdpAction.Pass;

        Ipv4LpmKey key = default;
        if (!KeyOf(ctx, length, ref key))
            return XdpAction.Pass;

        routes.Delete(in key);
        return XdpAction.Drop;
    }
}
