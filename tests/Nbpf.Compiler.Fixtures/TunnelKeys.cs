using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>Where <see cref="TunnelKeys"/> sends a frame: the key the program gives it, and the flags it gives it with.</summary>
public struct TunnelRoute
{
    /// <summary><see cref="SkbSetTunnelKeyFlags"/>.</summary>
    public ulong Flags;

    public uint TunnelId;

    /// <summary>The remote address, as <c>bpf_tunnel_key</c> holds it: IPv4 in host order in the first word, IPv6 as it is on the wire.</summary>
    public uint Remote0, Remote1, Remote2, Remote3;

    /// <summary>The source address, held as the remote one is; all zero to let the kernel's route choose.</summary>
    public uint Local0, Local1, Local2, Local3;

    public uint TunnelLabel;
    public byte Tos;
    public byte Ttl;
}

/// <summary>The key <see cref="TunnelKeys"/> read from a frame it received, with addresses held as <see cref="TunnelRoute"/> holds them.</summary>
public struct TunnelReceived
{
    /// <summary>What the read answered for an IPv4 tunnel, before the program asked for an IPv6 one.</summary>
    public long AsIpv4;

    public long Status;
    public uint TunnelId;
    public uint Remote0, Remote1, Remote2, Remote3;
    public uint Local0, Local1, Local2, Local3;
    public byte Tos;
    public byte Ttl;
    public ushort TunnelFlags;
}

/// <summary>
/// A tunnel whose endpoints the program chooses (a device in external, "collect metadata", mode): on its egress a frame gets the route its destination
/// MAC address ends in (<c>bpf_skb_set_tunnel_key</c>), and on its ingress the key it arrived with is recorded under its tunnel id
/// (<c>bpf_skb_get_tunnel_key</c>). The <c>…Whole</c> programs give the helpers the whole of <c>struct bpf_tunnel_key</c>, which a kernel takes from 5.19
/// on; the others give what it had before. <c>SetSizes</c> and <c>GetSizes</c> record what the helpers answer to sizes, flags and members they may refuse.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TunnelKeys
{
    [MaxEntries(256)] static HashMap<uint, TunnelRoute> routes;
    [MaxEntries(16)] static HashMap<uint, TunnelReceived> received;
    [MaxEntries(1)] static ArrayMap<uint, ulong> readFlags;
    [MaxEntries(32)] static ArrayMap<uint, long> results;

    [Tc]
    public static TcAction Encapsulate(SkBuffContext skb)
    {
        if (!skb.Packet.TryRead(5, out byte destination))
            return TcAction.Shot;
        var found = routes.Lookup((uint)destination);
        if (found.IsNull)
            return TcAction.Shot;

        ref var route = ref found.Value;
        BpfTunnelKey key = default;
        key.TunnelId = route.TunnelId;
        key.RemoteIpv6[0] = route.Remote0;
        key.RemoteIpv6[1] = route.Remote1;
        key.RemoteIpv6[2] = route.Remote2;
        key.RemoteIpv6[3] = route.Remote3;
        key.TunnelTos = route.Tos;
        key.TunnelTtl = route.Ttl;
        key.TunnelLabel = route.TunnelLabel;
        long status = Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, (SkbSetTunnelKeyFlags)route.Flags);
        Store(0, status);
        return status == 0 ? TcAction.Ok : TcAction.Shot;
    }

    [Tc]
    public static TcAction EncapsulateWhole(SkBuffContext skb)
    {
        if (!skb.Packet.TryRead(5, out byte destination))
            return TcAction.Shot;
        var found = routes.Lookup((uint)destination);
        if (found.IsNull)
            return TcAction.Shot;

        ref var route = ref found.Value;
        BpfTunnelKey key = default;
        key.TunnelId = route.TunnelId;
        key.RemoteIpv6[0] = route.Remote0;
        key.RemoteIpv6[1] = route.Remote1;
        key.RemoteIpv6[2] = route.Remote2;
        key.RemoteIpv6[3] = route.Remote3;
        key.LocalIpv6[0] = route.Local0;
        key.LocalIpv6[1] = route.Local1;
        key.LocalIpv6[2] = route.Local2;
        key.LocalIpv6[3] = route.Local3;
        key.TunnelTos = route.Tos;
        key.TunnelTtl = route.Ttl;
        key.TunnelLabel = route.TunnelLabel;
        long status = Bpf.SkbSetTunnelKey(skb, in key, (SkbSetTunnelKeyFlags)route.Flags);
        Store(0, status);
        return status == 0 ? TcAction.Ok : TcAction.Shot;
    }

    [Tc]
    public static TcAction Decapsulate(SkBuffContext skb)
    {
        var extra = readFlags.Lookup(0);
        if (extra.IsNull)
            return TcAction.Ok;

        var flags = (SkbGetTunnelKeyFlags)extra.Value;
        BpfTunnelKey key = default;
        TunnelReceived seen = default;
        seen.AsIpv4 = Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, flags);
        seen.Status = seen.AsIpv4;
        if (seen.Status != 0)
            seen.Status = Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, flags | SkbGetTunnelKeyFlags.Ipv6);

        seen.TunnelId = key.TunnelId;
        seen.Remote0 = key.RemoteIpv6[0];
        seen.Remote1 = key.RemoteIpv6[1];
        seen.Remote2 = key.RemoteIpv6[2];
        seen.Remote3 = key.RemoteIpv6[3];
        seen.Tos = key.TunnelTos;
        seen.Ttl = key.TunnelTtl;
        seen.TunnelFlags = key.TunnelFlags;
        received.Update(key.TunnelId, in seen);
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction DecapsulateWhole(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        TunnelReceived seen = default;
        seen.AsIpv4 = Bpf.SkbGetTunnelKey(skb, ref key, default);
        seen.Status = seen.AsIpv4;
        if (seen.Status != 0)
            seen.Status = Bpf.SkbGetTunnelKey(skb, ref key, SkbGetTunnelKeyFlags.Ipv6);

        seen.TunnelId = key.TunnelId;
        seen.Remote0 = key.RemoteIpv6[0];
        seen.Remote1 = key.RemoteIpv6[1];
        seen.Remote2 = key.RemoteIpv6[2];
        seen.Remote3 = key.RemoteIpv6[3];
        seen.Local0 = key.LocalIpv6[0];
        seen.Local1 = key.LocalIpv6[1];
        seen.Local2 = key.LocalIpv6[2];
        seen.Local3 = key.LocalIpv6[3];
        seen.Tos = key.TunnelTos;
        seen.Ttl = key.TunnelTtl;
        received.Update(key.TunnelId, in seen);
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction SetSizes(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        key.TunnelId = 1;
        key.RemoteIpv4 = 0x0A000002;
        Store(1, Bpf.SkbSetTunnelKey(skb, in key, default));
        Store(2, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, default));
        Store(3, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_5, default));
        Store(4, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_3, default));
        Store(5, Bpf.SkbSetTunnelKey(skb, in key, 12, default));
        Store(6, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, (SkbSetTunnelKeyFlags)0x8000));
        Store(7, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, SkbSetTunnelKeyFlags.NoTunnelKey));
        key.TunnelExt = 1;
        Store(8, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, default));
        key.TunnelExt = 0;
        key.TunnelLabel = 1; // a flow label, which only IPv6 has
        Store(9, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, default));
        Store(10, Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, SkbSetTunnelKeyFlags.TuninfoIpv6));
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction GetSizes(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        key.TunnelId = 0xFFFF;
        Store(16, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, default));
        Store(17, key.TunnelId);

        key.TunnelId = 0xFFFF;
        Store(18, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, SkbGetTunnelKeyFlags.Ipv6));
        Store(19, key.TunnelId); // a read that fails clears what it was given

        Store(20, Bpf.SkbGetTunnelKey(skb, ref key, default));
        Store(21, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_5, default));
        key = default;
        Store(22, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_3, default));
        Store(23, key.TunnelId);
        Store(24, key.RemoteIpv4);
        Store(25, Bpf.SkbGetTunnelKey(skb, ref key, 12, default));
        Store(26, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, (SkbGetTunnelKeyFlags)0x8000));
        Store(27, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6, SkbGetTunnelKeyFlags.Flags));
        Store(28, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_3, SkbGetTunnelKeyFlags.Ipv6));
        Store(29, Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_5, SkbGetTunnelKeyFlags.Ipv6));
        Store(30, Bpf.SkbGetTunnelKey(skb, ref key, SkbGetTunnelKeyFlags.Ipv6));
        Store(31, 1); // it ran to the end
        return TcAction.Ok;
    }

    private static void Store(uint slot, long value)
    {
        var entry = results.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }
}
