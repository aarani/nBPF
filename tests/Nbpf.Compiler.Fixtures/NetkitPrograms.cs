using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Programs for both ends of a netkit pair: each counts in its slot of <c>seen</c> (0 the primary's, 1 the peer's) the frames of the EtherType kept
/// for local experiments, 0x88B5, and drops those whose first payload byte is 0xDD. Other frames are none of theirs.
/// </summary>
[BpfObject]
public static partial class NetkitPrograms
{
    [MaxEntries(2)] static ArrayMap<uint, ulong> seen;

    [Netkit]
    public static NetkitAction FromPrimary(SkBuffContext ctx)
    {
        if (!ctx.Packet.TryRead(12, out byte first) || first != 0x88 || !ctx.Packet.TryRead(14, out byte mark))
            return NetkitAction.Next;

        var count = seen.Lookup(0);
        if (!count.IsNull)
            count.Value += 1;
        return mark == 0xDD ? NetkitAction.Drop : NetkitAction.Pass;
    }

    [Netkit(Peer = true)]
    public static NetkitAction FromPeer(SkBuffContext ctx)
    {
        if (!ctx.Packet.TryRead(12, out byte first) || first != 0x88 || !ctx.Packet.TryRead(14, out byte mark))
            return NetkitAction.Next;

        var count = seen.Lookup(1);
        if (!count.IsNull)
            count.Value += 1;
        return mark == 0xDD ? NetkitAction.Drop : NetkitAction.Pass;
    }
}
