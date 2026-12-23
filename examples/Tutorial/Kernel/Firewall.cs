using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

[BpfObject(License = "GPL")]
public static partial class Firewall
{
    // A setting. The application may change it before the program is loaded, and never after.
    static readonly ushort BlockedPort = 9999;

    static ulong dropped;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var packet = ctx.Packet;
        if (!packet.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip)
            return XdpAction.Pass;
        if (!packet.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp)
            return XdpAction.Pass;

        // The IPv4 header says how long it is, in 32-bit words.
        if (!packet.TryRead(14 + ip.Ihl * 4, out Udphdr udp))
            return XdpAction.Pass;

        if (udp.Dest != BlockedPort)
            return XdpAction.Pass;

        Atomic.Add(ref dropped, 1);
        return XdpAction.Drop;
    }
}
