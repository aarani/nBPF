using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Pops and peeks that fail: each program drops when the out value is <c>default</c>, as C# has it for a <c>false</c>, and passes when it is what was there
/// before. <c>AcrossAPop</c> checks a lookup made before a pop, after it, and <c>Drain</c> pops in a loop.
/// </summary>
[BpfObject]
public static partial class FailedTakes
{
    [MaxEntries(4)] static QueueMap<uint> queue;
    [MaxEntries(4)] static StackMap<OddFields> stack;
    [MaxEntries(1)] static ArrayMap<uint, uint> kept;

    [Xdp]
    public static XdpAction OverAnAssignedLocal(XdpContext ctx)
    {
        uint a = 7;
        queue.Pop(out a);
        return a == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction IntoAStruct(XdpContext ctx)
    {
        OddFields o = default;
        o.A = 1;
        o.B = 2;
        o.C = 3;
        o.D = 4;
        if (!stack.Peek(out o))
            return o.A == 0 && o.B == 0 && o.C == 0 && o.D == 0 ? XdpAction.Drop : XdpAction.Pass;
        return o.A == 1 && o.D == 4 ? XdpAction.Pass : XdpAction.Aborted;
    }

    [Xdp]
    public static XdpAction IntoAField(XdpContext ctx)
    {
        Surrounded s;
        s.Before = 1;
        s.Value = 7;
        s.After = 3;
        queue.Peek(out s.Value);
        return s.Before == 1 && s.Value == 0 && s.After == 3 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction IntoAMapValue(XdpContext ctx)
    {
        var slot = kept.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        slot.Value = 7;
        queue.Pop(out slot.Value);
        return slot.Value == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction AcrossAPop(XdpContext ctx)
    {
        var slot = kept.Lookup(0);
        queue.Pop(out uint value);
        if (slot.IsNull) return XdpAction.Aborted;
        slot.Value = value;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Drain(XdpContext ctx)
    {
        uint taken = 0;
        for (var i = 0; i < 16; i++)
        {
            if (!queue.Pop(out uint value))
                break;
            taken += value;
        }

        return taken == 0 ? XdpAction.Drop : XdpAction.Pass;
    }
}
