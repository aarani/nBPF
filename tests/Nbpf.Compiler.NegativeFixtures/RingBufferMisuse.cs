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
