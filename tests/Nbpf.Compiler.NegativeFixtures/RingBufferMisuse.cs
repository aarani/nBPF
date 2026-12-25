using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Ring buffer records that are reserved and not released, next to the correct ways to use one. A record has to be
/// submitted or discarded on every path after its null check. Markers work as in <see cref="Restrictions"/>: the
/// error is reported at the Reserve call, or at the Submit of a record not yet checked.
/// </summary>
[BpfObject]
public static partial class RingBufferMisuse
{
    [MaxEntries(1 << 16)] static RingBuffer events;

    public struct Item
    {
        public uint Value;
        public uint Flags;
    }

    private static byte First(XdpContext ctx) => ctx.Packet.TryRead(0, out byte b) ? b : (byte)0;

    [Xdp]
    public static XdpAction SubmitsOnEveryPath(XdpContext ctx)
    {
        var record = events.Reserve<Item>();
        if (record.IsNull) return XdpAction.Aborted;
        if (First(ctx) == 0)
        {
            events.Discard(record);
            return XdpAction.Pass;
        }

        ref var item = ref record.Value;
        item.Value = 1;
        item.Flags = 2;
        events.Submit(record);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction NeverReleased(XdpContext ctx)
    {
        var record = events.Reserve<Item>(); // error NBPF1002
        if (record.IsNull) return XdpAction.Aborted;
        ref var item = ref record.Value;
        item.Value = 1;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction ReleasedOnlyOnOnePath(XdpContext ctx)
    {
        var record = events.Reserve<Item>(); // error NBPF1002
        if (record.IsNull) return XdpAction.Aborted;
        if (First(ctx) == 0) return XdpAction.Pass; // leaves without releasing
        events.Submit(record);
        return XdpAction.Drop;
    }

    // The record being null is one of the two ways into the return; the other leaves it open.
    [Xdp]
    public static XdpAction ReturnsForAnotherReasonOrNull(XdpContext ctx)
    {
        var record = events.Reserve<Item>(); // error NBPF1002
        if (First(ctx) == 3 || record.IsNull) return XdpAction.Pass;
        events.Submit(record);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction NullOrAnotherReason(XdpContext ctx)
    {
        var record = events.Reserve<Item>(); // error NBPF1002
        if (record.IsNull || First(ctx) == 3) return XdpAction.Pass;
        events.Submit(record);
        return XdpAction.Drop;
    }

    // Both ways into the block are looked at: the one that is not about the record discards it.
    [Xdp]
    public static XdpAction DiscardsWhereItIsNotNull(XdpContext ctx)
    {
        var record = events.Reserve<Item>();
        if (First(ctx) == 3 || record.IsNull)
        {
            if (!record.IsNull) events.Discard(record);
            return XdpAction.Pass;
        }

        events.Submit(record);
        return XdpAction.Drop;
    }

    // One variable stands for either record, so releasing through it releases one of them.
    [Xdp]
    public static XdpAction ReleasesOneOfTwo(XdpContext ctx)
    {
        var one = events.Reserve<Item>(); // error NBPF1002
        if (one.IsNull) return XdpAction.Aborted;
        var two = events.Reserve<Item>(); // error NBPF1002
        if (two.IsNull)
        {
            events.Discard(one);
            return XdpAction.Aborted;
        }

        var either = First(ctx) == 0 ? one : two;
        events.Submit(either);
        return XdpAction.Drop;
    }

    // Every path releases, but the second test is of a record already found not to be null where the first reservation worked, and the default target (5.15)
    // forgets that: it walks the null side with the record held.
    [Xdp]
    public static XdpAction ReservesAgainWhenFull(XdpContext ctx)
    {
        var record = events.Reserve<Item>(); // error NBPF1002
        if (record.IsNull) record = events.Reserve<Item>();
        if (record.IsNull) return XdpAction.Aborted;
        ref var item = ref record.Value;
        item.Value = 1;
        item.Flags = 0;
        events.Submit(record);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction TestsTwice(XdpContext ctx)
    {
        var record = events.Reserve<Item>(); // error NBPF1002
        if (record.IsNull) return XdpAction.Aborted;
        if (record.IsNull) return XdpAction.Aborted;
        events.Submit(record);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction KeepsTheNewestRecord(XdpContext ctx)
    {
        var kept = events.Reserve<Item>();
        if (kept.IsNull) return XdpAction.Aborted;
        for (uint i = 0; i < 3; i++)
        {
            var next = events.Reserve<Item>();
            if (next.IsNull) break;
            events.Discard(kept);
            kept = next;
        }

        ref var item = ref kept.Value;
        item.Value = 1;
        item.Flags = 0;
        events.Submit(kept);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction SubmittedBeforeTheNullCheck(XdpContext ctx)
    {
        var record = events.Reserve<Item>();
        events.Submit(record); // error NBPF1001
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction SubmittedWithTheCheckOnOneArm(XdpContext ctx)
    {
        var record = events.Reserve<Item>();
        if (First(ctx) == 0)
        {
            if (record.IsNull) return XdpAction.Aborted;
        }

        events.Submit(record); // error NBPF1001
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction OneRecordPerIteration(XdpContext ctx)
    {
        for (uint i = 0; i < 4; i++)
        {
            var record = events.Reserve<Item>();
            if (record.IsNull) return XdpAction.Aborted;
            ref var item = ref record.Value;
            item.Value = i;
            item.Flags = 0;
            events.Submit(record);
        }

        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction CopiesInstead(XdpContext ctx)
    {
        Item copy;
        copy.Value = 1;
        copy.Flags = 0;
        events.Output(copy);
        return XdpAction.Drop;
    }
}
