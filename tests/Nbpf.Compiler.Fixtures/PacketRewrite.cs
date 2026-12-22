using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What the packet holds after <see cref="PacketRewrite"/> wrote into it, read back from the packet itself.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Rewritten
{
    public uint Source;
    public ushort TotalLength;
    public ushort DestPort;
    public byte FirstDestByte;
    public byte FirstSourceByte;
    public byte Ttl;
    public byte VersionIhl;
    public byte Flags;
    public byte Done;
    public ushort Pad;
}

/// <summary>
/// Writes into the packet through the generated headers, in place: array elements, big-endian fields (stored in wire order), bit-fields (leaving the bits
/// around them), through <c>RefAt</c> and through a raw pointer. Then reads what is in the packet now into <c>after</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class PacketRewrite
{
    [MaxEntries(1)] static ArrayMap<uint, Rewritten> after;

    [Xdp]
    public static unsafe XdpAction Rewrite(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Iphdr>(14) || !p.Has<Tcphdr>(34)) return XdpAction.Pass;

        ref var eth = ref p.RefAt<Ethhdr>(0);
        var first = eth.HDest[0];
        eth.HDest[0] = eth.HSource[0];
        eth.HSource[0] = first;

        ref var ip = ref p.RefAt<Iphdr>(14);
        ip.Ttl = (byte)(ip.Ttl - 1);
        ip.TotLen = 0x1234;
        ip.Saddr = 0xC0A80001;
        ip.Ihl = 6;

        var data = ctx.Data;
        if (data + 54 > ctx.DataEnd) return XdpAction.Pass;
        var tcp = (Tcphdr*)(data + 34);
        tcp->Dest = 8080;
        tcp->Fin = 1;
        tcp->Ack = 0;

        var slot = after.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.FirstDestByte = eth.HDest[0];
        r.FirstSourceByte = eth.HSource[0];
        r.Ttl = ip.Ttl;
        r.TotalLength = ip.TotLen;
        r.Source = ip.Saddr;
        r.VersionIhl = data[14];
        r.DestPort = NetworkOrder.ToHost(*(ushort*)(data + 36));
        r.Flags = data[47];
        r.Done = 1;
        return XdpAction.Pass;
    }
}
