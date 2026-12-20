using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>An event of the flags test: which of the packet's four selectors sent it.</summary>
public struct FlagEvent
{
    public uint Selector;
}

/// <summary>
/// The flags of the map and ring buffer methods, as the generated enums. <c>Store</c> updates the key 7 of a hash map the way the packet's first byte says
/// (0 <see cref="MapUpdateFlags.Any"/>, 1 <see cref="MapUpdateFlags.NoExist"/>, 2 <see cref="MapUpdateFlags.Exist"/>) with the packet's second byte as the value, so which
/// updates the kernel carried out shows in the map. <c>Emit</c> sends one event with the flags the first byte names (0 none, 1 <see cref="RingbufFlags.NoWakeup"/>,
/// 2 <see cref="RingbufFlags.ForceWakeup"/>, 3 a bit the kernel does not define, which makes <c>bpf_ringbuf_output</c> refuse the event).
/// </summary>
[BpfObject]
public static partial class MapFlags
{
    [MaxEntries(8)] static HashMap<uint, ulong> table;
    [MaxEntries(1 << 12)] static RingBuffer events;

    [Xdp]
    public static XdpAction Store(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte which) || !ctx.Packet.TryRead(1, out byte first))
            return XdpAction.Pass;

        ulong value = first;
        var flags = which == 1 ? MapUpdateFlags.NoExist : which == 2 ? MapUpdateFlags.Exist : MapUpdateFlags.Any;
        table.Update(7, in value, flags);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Emit(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte which))
            return XdpAction.Pass;

        FlagEvent e;
        e.Selector = which;
        var flags = which == 1 ? RingbufFlags.NoWakeup : which == 2 ? RingbufFlags.ForceWakeup : which == 3 ? (RingbufFlags)0x8000UL : 0;
        events.Output(in e, flags);
        return XdpAction.Drop;
    }
}
