using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// <see cref="Events"/> again, with a ring buffer that carries <see cref="PacketEvent"/> and nothing else (<c>RingBuffer&lt;PacketEvent&gt;</c>): the same programs must compile to the same instructions.
/// Events through a ring buffer, and configuration the host sets before load. <c>MinFirst</c> and <c>Tag</c> are
/// read-only globals (<c>.rodata</c>): their values here are only defaults, and a host that sets them before the
/// object loads gets a program the verifier has seen with those values. <c>Copies</c> sends a copy of a local
/// (<c>bpf_ringbuf_output</c>); <c>Reserves</c> fills a record in the buffer itself and either sends or gives it
/// back, so it has to be released on every path.
/// </summary>
[BpfObject]
public static partial class TypedEvents
{
    static readonly byte MinFirst = 0;
    static readonly ushort Tag = 7;

    static ulong seen; // .bss: how many frames were looked at

    [MaxEntries(1 << 16)] static RingBuffer<PacketEvent> events;

    [Xdp]
    public static XdpAction Copies(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte first) || !ctx.Packet.TryRead(1, out byte second)) return XdpAction.Pass;
        seen += 1;
        if (first < MinFirst) return XdpAction.Pass;

        PacketEvent e;
        e.Sequence = (uint)seen;
        e.Tag = Tag;
        e.First = first;
        e.Second = second;
        events.Output(e);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Reserves(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte first) || !ctx.Packet.TryRead(1, out byte second)) return XdpAction.Pass;
        seen += 1;

        var record = events.Reserve();
        if (record.IsNull) return XdpAction.Aborted; // the buffer is full

        if (first < MinFirst)
        {
            events.Discard(record);
            return XdpAction.Pass;
        }

        ref var e = ref record.Value;
        e.Sequence = (uint)seen;
        e.Tag = Tag;
        e.First = first;
        e.Second = second;
        events.Submit(record);
        return XdpAction.Drop;
    }
}
