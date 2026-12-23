using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A 16-byte key, the last three of them padding, which the kernel hashes with the rest.</summary>
public struct TupleKey
{
    public uint Source;
    public uint Destination;
    public ushort SourcePort;
    public ushort DestinationPort;
    public byte Protocol;
}

/// <summary>
/// Map keys too wide for a register: a hash map keyed by <see cref="TupleKey"/> (read from the first 13 bytes of the frame) and a trie of IPv6 routes keyed by
/// <see cref="Ipv6LpmKey"/>. <c>Route</c> looks up the destination address at offset 38; <c>Add</c> and <c>Remove</c> take the prefix length from the byte at
/// offset 0, the value from the byte at offset 1 and the address from the same place.
/// </summary>
[BpfObject]
public static partial class WideKeys
{
    [MaxEntries(64)] static HashMap<TupleKey, ulong> flows;
    [MaxEntries(16)] static LpmTrieMap<Ipv6LpmKey, uint> routes;
    [MaxEntries(1)] static ArrayMap<uint, uint> routed;

    private static bool TupleOf(XdpContext ctx, ref TupleKey key)
    {
        if (!ctx.Packet.TryRead(0, out uint source) || !ctx.Packet.TryRead(4, out uint destination) || !ctx.Packet.TryRead(8, out ushort sourcePort) ||
            !ctx.Packet.TryRead(10, out ushort destinationPort) || !ctx.Packet.TryRead(12, out byte protocol))
            return false;
        key.Source = source;
        key.Destination = destination;
        key.SourcePort = sourcePort;
        key.DestinationPort = destinationPort;
        key.Protocol = protocol;
        return true;
    }

    private static bool PrefixOf(XdpContext ctx, uint prefixLength, ref Ipv6LpmKey key)
    {
        if (!ctx.Packet.TryRead(38, out ulong high) || !ctx.Packet.TryRead(46, out ulong low))
            return false;
        key.PrefixLength = prefixLength;
        key.AddressHigh = high;
        key.AddressLow = low;
        return true;
    }

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        TupleKey key = default;
        if (!TupleOf(ctx, ref key))
            return XdpAction.Pass;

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
        TupleKey key = default;
        if (!TupleOf(ctx, ref key))
            return XdpAction.Pass;

        flows.Delete(key);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Route(XdpContext ctx)
    {
        var slot = routed.Lookup(0);
        if (slot.IsNull)
            return XdpAction.Aborted;

        Ipv6LpmKey key = default;
        if (!PrefixOf(ctx, 128, ref key))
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

        Ipv6LpmKey key = default;
        if (!PrefixOf(ctx, length, ref key))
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

        Ipv6LpmKey key = default;
        if (!PrefixOf(ctx, length, ref key))
            return XdpAction.Pass;

        routes.Delete(in key);
        return XdpAction.Drop;
    }
}
