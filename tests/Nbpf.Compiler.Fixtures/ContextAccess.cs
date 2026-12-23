using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// The arrays and the socket of a traffic control program's context. <c>ControlBlock</c> reads the control block into slots 0 to 4 of <c>seen</c> and writes it
/// back in the reverse order, with a mark and a priority. <c>OfTheSocket</c> reads the socket the frame is run for, once it is known to be there: what any socket
/// has (slots 8 to 19), and then what only a whole socket has (20 and 21).
/// </summary>
[BpfObject]
public static partial class TcContext
{
    [MaxEntries(32)] static ArrayMap<uint, ulong> seen;

    private static void Set(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tc]
    public static TcAction ControlBlock(SkBuffContext ctx)
    {
        var first = ctx.Cb(0);
        var second = ctx.Cb(1);
        var third = ctx.Cb(2);
        var fourth = ctx.Cb(3);
        var fifth = ctx.Cb(4);
        Set(0, first);
        Set(1, second);
        Set(2, third);
        Set(3, fourth);
        Set(4, fifth);

        ctx.SetCb(0, fifth);
        ctx.SetCb(1, fourth);
        ctx.SetCb(2, third + 1);
        ctx.SetCb(3, second);
        ctx.SetCb(4, first);
        ctx.Mark = first;
        ctx.Priority = second;
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction OfTheSocket(SkBuffContext ctx)
    {
        var sk = ctx.Sk;
        if (sk.IsNull)
            return TcAction.Shot;

        Set(8, sk.Family);
        Set(9, sk.State);
        Set(10, sk.SrcIp4);
        Set(11, sk.DstIp4);
        Set(12, sk.SrcIp6(0));
        Set(13, sk.SrcIp6(1));
        Set(14, sk.SrcIp6(2));
        Set(15, sk.SrcIp6(3));
        Set(16, sk.DstIp6(0));
        Set(17, sk.DstIp6(1));
        Set(18, sk.DstIp6(2));
        Set(19, sk.DstIp6(3));

        var whole = Bpf.SkFullsock(sk);
        if (whole.IsNull)
            return TcAction.Shot;

        Set(20, whole.Mark + 1);
        Set(21, whole.SrcIp6(3));
        return TcAction.Ok;
    }
}

/// <summary>
/// The metadata before a packet: an XDP program makes room for eight bytes of it and writes them, and the traffic control program behind it reads them. The XDP
/// program keeps what it wrote in slots 0 and 1 of <c>seen</c>, the other what it read in 2 to 4. Only frames of the EtherType for local experiments are tagged.
/// </summary>
[BpfObject]
public static unsafe partial class XdpMetadata
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> seen;

    private static void Set(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Xdp]
    public static XdpAction Tag(XdpContext ctx)
    {
        var frame = ctx.Packet;
        if (!frame.Has<Ethhdr>(0) || frame.RefAt<Ethhdr>(0).HProto != EtherType.P802Ex1)
            return XdpAction.Pass;

        var ifindex = ctx.IngressIfindex;
        if (Bpf.XdpAdjustMeta(ctx, -8) != 0)
            return XdpAction.Pass;

        // The first word through the cursor, the second through the pointers.
        var metadata = ctx.Metadata;
        if (!metadata.Has<ulong>(0))
            return XdpAction.Pass;
        metadata.RefAt<uint>(0) = 0x6e627066;

        var meta = ctx.DataMeta;
        if (meta + 8 > ctx.Data)
            return XdpAction.Pass;
        *(uint*)(meta + 4) = ifindex;

        Set(0, *(uint*)meta);
        Set(1, *(uint*)(meta + 4));
        return XdpAction.Pass;
    }

    [Tc]
    public static TcAction ReadTag(SkBuffContext ctx)
    {
        var metadata = ctx.Metadata;
        if (!metadata.TryRead(out ulong both))
            return TcAction.Ok;

        var meta = ctx.DataMeta;
        if (meta + 4 > ctx.Data)
            return TcAction.Ok;

        Set(2, (uint)both);
        Set(3, both >> 32);
        Set(4, *(uint*)meta);
        return TcAction.Ok;
    }
}
