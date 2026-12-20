using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// A queue and a stack of four values each. <c>Push</c> adds the packet's second byte to both (with the flags the first byte selects: 0 the default, which refuses a value when the
/// map is full, 1 <see cref="MapUpdateFlags.Exist"/>, which drops the oldest to make room), and records in slot 0 of <c>seen</c> whether the queue took it and in slot 1 whether the stack did.
/// <c>Take</c> pops one value from each and records them in slots 2 (queue) and 3 (stack), with 0xFFFF when it was empty. <c>Look</c> peeks at both without taking: slots 4 and 5.
/// </summary>
[BpfObject]
public static partial class Sequences
{
    [MaxEntries(4)] static QueueMap<uint> queue;
    [MaxEntries(4)] static StackMap<uint> stack;
    [MaxEntries(8)] static ArrayMap<uint, uint> seen;

    [Xdp]
    public static XdpAction Push(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out byte which) || !ctx.Packet.TryRead(1, out byte first))
            return XdpAction.Pass;

        var queued = seen.Lookup(0);
        var stacked = seen.Lookup(1);
        if (queued.IsNull || stacked.IsNull)
            return XdpAction.Aborted;

        uint value = first;
        var flags = which == 1 ? MapUpdateFlags.Exist : MapUpdateFlags.Any;
        queued.Value = queue.Push(in value, flags) ? 1u : 0u;
        stacked.Value = stack.Push(in value, flags) ? 1u : 0u;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Take(XdpContext ctx)
    {
        var fromQueue = seen.Lookup(2);
        var fromStack = seen.Lookup(3);
        if (fromQueue.IsNull || fromStack.IsNull)
            return XdpAction.Aborted;

        fromQueue.Value = queue.Pop(out uint oldest) ? oldest : 0xFFFF;
        fromStack.Value = stack.Pop(out uint newest) ? newest : 0xFFFF;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Look(XdpContext ctx)
    {
        var atQueue = seen.Lookup(4);
        var atStack = seen.Lookup(5);
        if (atQueue.IsNull || atStack.IsNull)
            return XdpAction.Aborted;

        atQueue.Value = queue.Peek(out uint oldest) ? oldest : 0xFFFF;
        atStack.Value = stack.Peek(out uint newest) ? newest : 0xFFFF;
        return XdpAction.Drop;
    }
}
