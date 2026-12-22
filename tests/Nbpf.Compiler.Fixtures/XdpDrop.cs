using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The M0/M6 fixture: drops IPv4 UDP datagrams to one port and counts them in a
/// one-slot array map. Its clang-built twin is Oracles/XdpDrop.bpf.c, and the two must
/// stay equivalent line for line. Names match on purpose: map <c>drops</c>, .rodata
/// variable <c>BlockedPort</c>, program <c>Filter</c> in section <c>xdp</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class XdpDrop
{
    static readonly ushort BlockedPort = 13132;        // .rodata
    [MaxEntries(1)] static ArrayMap<uint, ulong> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp) return XdpAction.Pass;
        if (!p.TryRead(14 + ip.Ihl * 4, out Udphdr udp)) return XdpAction.Pass;
        if (udp.Dest != BlockedPort) return XdpAction.Pass;

        var n = drops.Lookup(0);
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }
}
