using Nbpf.Kernel;

// A mistake to look at: a byte of a packet read without asking whether the packet is that long.
//
// A program sees a packet as memory between Data and DataEnd, and must prove a read is inside it.
// To fix it, ask first: if (!packet.Has(23, 1)) return XdpAction.Pass;
[BpfObject(License = "GPL")]
public static class UncheckedPacket
{
    static ulong udp;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var packet = ctx.Packet;
        if (packet.RefAt<byte>(23) == IpProto.Udp) // error NBPF1003
            Atomic.Add(ref udp, 1);
        return XdpAction.Pass;
    }
}
