using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class Packets
{
    // IP protocol number (1 is ICMP, 6 is TCP, 17 is UDP) -> packets seen.
    [MaxEntries(256)] static ArrayMap<uint, ulong> byProtocol;

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        var packet = ctx.Packet;

        // A packet starts with an Ethernet header. Is it all there, and does it carry IPv4?
        if (!packet.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip)
            return XdpAction.Pass;

        // The IPv4 header follows the 14 bytes of the Ethernet header.
        if (!packet.TryRead(14, out Iphdr ip))
            return XdpAction.Pass;

        var count = byProtocol.Lookup((uint)ip.Protocol);
        if (!count.IsNull)
            Atomic.Add(ref count.Value, 1);

        return XdpAction.Pass;
    }
}
