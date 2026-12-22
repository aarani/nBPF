using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Keeps the last IPv4 and IPv6 header seen in maps whose values are the generated headers themselves, copied straight from the packet. The host reads them with
/// the same types, and the object's BTF describes them, unions and all, to the kernel.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class HeaderMaps
{
    [MaxEntries(1)] static ArrayMap<uint, Iphdr> ipv4;
    [MaxEntries(1)] static ArrayMap<uint, Ipv6hdr> ipv6;

    [Xdp]
    public static XdpAction Keep(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth)) return XdpAction.Pass;
        if (eth.HProto == EtherType.Ip)
        {
            var slot = ipv4.Lookup(0);
            if (!slot.IsNull) p.TryRead(14, out slot.Value);
        }
        else if (eth.HProto == EtherType.Ipv6)
        {
            var slot = ipv6.Lookup(0);
            if (!slot.IsNull) p.TryRead(14, out slot.Value);
        }

        return XdpAction.Pass;
    }
}
