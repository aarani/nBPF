using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A struct with a field to read into, between two that must be left alone.</summary>
public struct Surrounded
{
    public uint Before;
    public uint Value;
    public uint After;
}

/// <summary>Reads past the end of a short packet: each program drops when the out value is <c>default</c>, as C# has it.</summary>
[BpfObject]
public static partial class FailedReads
{
    [MaxEntries(1)] static ArrayMap<uint, OddFields> kept;

    [Xdp]
    public static XdpAction OverAnAssignedLocal(XdpContext ctx)
    {
        uint a = 7;
        ctx.Packet.TryRead(1000, out a);
        return a == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction IntoANewLocal(XdpContext ctx)
    {
        bool ok = ctx.Packet.TryRead(1000, out uint a);
        return a == 0 && !ok ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction IntoAStruct(XdpContext ctx)
    {
        OddFields o = default;
        o.A = 1;
        o.B = 2;
        o.C = 3;
        o.D = 4;
        if (!ctx.Packet.TryRead(1000, out o))
            return o.A == 0 && o.B == 0 && o.C == 0 && o.D == 0 ? XdpAction.Drop : XdpAction.Pass;
        return XdpAction.Aborted;
    }

    [Xdp]
    public static XdpAction IntoAField(XdpContext ctx)
    {
        Surrounded s;
        s.Before = 1;
        s.Value = 2;
        s.After = 3;
        if (!ctx.Packet.TryRead(1000, out s.Value))
            return s.Before == 1 && s.Value == 0 && s.After == 3 ? XdpAction.Drop : XdpAction.Pass;
        return XdpAction.Aborted;
    }

    [Xdp]
    public static XdpAction IntoAMapValue(XdpContext ctx)
    {
        var slot = kept.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        slot.Value.A = 1;
        slot.Value.D = 4;
        return ctx.Packet.TryRead(1000, out slot.Value) ? XdpAction.Aborted : XdpAction.Drop;
    }
}
