using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// A traffic control classifier, the second program type: it counts the packets it is shown (slot 0 of <c>seen</c>) and drops the ones whose first byte is
/// 0xFF (a broadcast frame has 0xFF there), so that a test sees both the action the program returns and the packet it read through
/// <c>SkBuffContext.Packet</c>, which is the context's data and data_end at their <c>__sk_buff</c> offsets.
/// </summary>
[BpfObject]
public static partial class TcClassifier
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Classify(SkBuffContext ctx)
    {
        var count = seen.Lookup(0);
        if (count.IsNull)
            return TcAction.Ok;

        if (!ctx.Packet.TryRead(0, out byte first))
            return TcAction.Ok;

        count.Value += 1;
        return first == 0xFF ? TcAction.Shot : TcAction.Ok;
    }
}
