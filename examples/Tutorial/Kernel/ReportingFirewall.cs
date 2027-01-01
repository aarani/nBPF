using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

/// <summary>What the program sends for every datagram it drops. The application reads this very type.</summary>
public struct DroppedDatagram
{
    /// <summary>The sender's IPv4 address and port, in the host's byte order.</summary>
    public uint Source;
    public ushort SourcePort;

    /// <summary>The port it was sent to.</summary>
    public ushort Port;
}

// The firewall of chapter 6, which also says what it drops: for an application that wants to log it.
[BpfObject(License = "GPL")]
public static partial class ReportingFirewall
{
    static readonly ushort BlockedPort = 9999;

    static ulong dropped;

    // The datagrams whose event found no room in the ring buffer. Only the program knows of them.
    static ulong unreported;

    [MaxEntries(1 << 16)] static RingBuffer<DroppedDatagram> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var packet = ctx.Packet;
        if (!packet.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip)
            return XdpAction.Pass;
        if (!packet.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp)
            return XdpAction.Pass;

        if (!packet.TryRead(14 + ip.Ihl * 4, out Udphdr udp))
            return XdpAction.Pass;

        if (udp.Dest != BlockedPort)
            return XdpAction.Pass;

        Atomic.Add(ref dropped, 1);

        DroppedDatagram datagram = default;
        datagram.Source = ip.Saddr;
        datagram.SourcePort = udp.Source;
        datagram.Port = udp.Dest;
        if (!drops.Output(datagram))
            Atomic.Add(ref unreported, 1);

        return XdpAction.Drop;
    }
}
