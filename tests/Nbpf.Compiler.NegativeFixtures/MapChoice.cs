using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Maps that are not one known map at the call: chosen by a condition, held somewhere, or null. A call names its map's
/// static field. Markers work as in <see cref="Restrictions"/>.
/// </summary>
[BpfObject]
public static partial class MapChoice
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> first;
    [MaxEntries(1)] static ArrayMap<uint, ulong> second;
    [MaxEntries(1)] static PerCpuArrayMap<uint, ulong> perCpu;
    [MaxEntries(1)] static PerCpuArrayMap<uint, ulong> otherPerCpu;
    [MaxEntries(8)] static QueueMap<uint> queue;
    [MaxEntries(8)] static QueueMap<uint> otherQueue;
    [MaxEntries(8)] static StackMap<uint> stack;
    [MaxEntries(8)] static StackMap<uint> otherStack;
    [MaxEntries(1 << 12)] static RingBuffer events;
    [MaxEntries(1 << 12)] static RingBuffer otherEvents;
    [MaxEntries(4)] static ProgramArray next;
    [MaxEntries(4)] static ProgramArray otherNext;

    struct Holder
    {
        public ArrayMap<uint, ulong> Map;
    }

    private static bool Odd(XdpContext ctx) => ctx.Packet.TryRead(0, out byte b) && (b & 1) != 0;

    [Xdp]
    public static XdpAction ConditionalLookup(XdpContext ctx)
    {
        var value = (Odd(ctx) ? first : second).Lookup(0); // error NBPF2006
        return value.IsNull ? XdpAction.Pass : XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction AssignedOnTwoPaths(XdpContext ctx)
    {
        ArrayMap<uint, ulong> map;
        if (Odd(ctx)) map = first;
        else map = second;
        map.Update(0, 1); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CarriedByALoop(XdpContext ctx)
    {
        var map = first;
        for (var i = 0; i < 4; i++)
        {
            map.Update(0, 1); // error NBPF2006
            map = second;
        }

        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction NullMap(XdpContext ctx)
    {
        ArrayMap<uint, ulong> map = null;
        map.Update(0, 1); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction MapOrNull(XdpContext ctx)
    {
        (Odd(ctx) ? null : first).Update(0, 1); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction PerCpu(XdpContext ctx)
    {
        var value = (Odd(ctx) ? perCpu : otherPerCpu).LookupOnCpu(0, 0); // error NBPF2006
        return value.IsNull ? XdpAction.Pass : XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Queue(XdpContext ctx)
    {
        (Odd(ctx) ? queue : otherQueue).Push(1); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Stack(XdpContext ctx)
    {
        return (Odd(ctx) ? stack : otherStack).Pop(out _) ? XdpAction.Pass : XdpAction.Drop; // error NBPF2006
    }

    [Xdp]
    public static XdpAction RingBufferOutput(XdpContext ctx)
    {
        uint seen = 1;
        (Odd(ctx) ? events : otherEvents).Output(seen); // error NBPF2006
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction RingBufferReserve(XdpContext ctx)
    {
        var record = (Odd(ctx) ? events : otherEvents).Reserve<uint>(); // error NBPF2006
        if (!record.IsNull) events.Submit(record);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction TailCall(XdpContext ctx)
    {
        (Odd(ctx) ? next : otherNext).TailCall(ctx, 0); // error NBPF2006
        return XdpAction.Pass;
    }

    static ArrayMap<uint, ulong> Choose() => first; // error NBPF2006

    [Xdp]
    public static XdpAction Returned(XdpContext ctx)
    {
        Choose().Update(0, 1);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ThroughARef(XdpContext ctx)
    {
        ref var map = ref first; // error NBPF2010
        map.Update(0, 1);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction HeldInAStruct(XdpContext ctx)
    {
        Holder holder = default; // error NBPF2006
        holder.Map = first; // error NBPF2006
        holder.Map.Update(0, 1); // error NBPF2006
        return XdpAction.Pass;
    }
}
