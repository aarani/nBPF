using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Helpers that take the program's context: <c>bpf_skb_load_bytes</c> (a buffer on the stack, sized by its type) and <c>bpf_skb_pull_data</c>. A pull can
/// move the packet, so the program takes <c>ctx.Packet</c> again after it, as the verifier requires. Slots of <c>seen</c>: 0 the EtherType read by the helper,
/// 1 what the pull answered, 2 the first byte of the packet, read through the cursor taken after the pull.
/// </summary>
[BpfObject]
public static partial class TcHelpers
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Reads(SkBuffContext ctx)
    {
        var etherType = seen.Lookup(0);
        var pull = seen.Lookup(1);
        var first = seen.Lookup(2);
        if (etherType.IsNull || pull.IsNull || first.IsNull)
            return TcAction.Ok;

        ushort type = 0;
        long loaded = Bpf.SkbLoadBytes(ctx, 12, ref type);
        long pulled = Bpf.SkbPullData(ctx, 20);

        if (!ctx.Packet.TryRead(0, out byte byteZero))
            return TcAction.Shot;

        etherType.Value = loaded == 0 ? type : 0xFFFF_FFFF;
        pull.Value = (ulong)pulled;
        first.Value = byteZero;
        return TcAction.Ok;
    }
}
