using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Map lookups that may or may not have been checked for null. A line that ends in a
/// marker comment naming a code (error, then the NBPF number) must be reported with exactly
/// that code; every other line must be clean. The tests read this file, so the
/// expectations live next to the code.
/// </summary>
[BpfObject]
public static partial class NullChecks
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> counts;
    [MaxEntries(8)] static HashMap<uint, uint> flows;

    // ------------------------------------------------------------ accepted

    [Xdp]
    public static XdpAction EarlyReturn(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        if (n.IsNull) return XdpAction.Pass;
        Atomic.Add(ref n.Value, 1);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction GuardedBlock(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        if (!n.IsNull)
        {
            Atomic.Add(ref n.Value, 1);
            n.Value += 2;
        }

        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ShortCircuitAnd(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        if (!n.IsNull && n.Value > 3) return XdpAction.Drop;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ShortCircuitOr(XdpContext ctx)
    {
        var a = counts.Lookup(0);
        var b = flows.Lookup(1);
        if (a.IsNull || b.IsNull) return XdpAction.Pass;
        Atomic.Add(ref a.Value, 1);
        Atomic.Add(ref b.Value, 1);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction LookupInLoop(XdpContext ctx)
    {
        for (uint i = 0; i < 4; i++)
        {
            var n = counts.Lookup(i);
            if (n.IsNull) continue;
            Atomic.Add(ref n.Value, 1);
        }

        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CheckedThroughTernary(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        ulong seen = n.IsNull ? 0 : n.Value;
        return seen > 10 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CheckedBeforeLoop(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        uint i = 0;
        if (n.IsNull) return XdpAction.Pass;
        do
        {
            n.Value += 1;
            i++;
        } while (i < 4);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction CheckedByTheLoopCondition(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        uint i = 1;
        if (n.IsNull) return XdpAction.Pass;
        do
        {
            n.Value += 1;
            n = counts.Lookup(i);
            i++;
        } while (!n.IsNull && i < 4);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction LookupOrInit(XdpContext ctx)
    {
        uint key = 0;
        var n = counts.Lookup(key);
        if (n.IsNull)
        {
            counts.Update(key, 0);
            n = counts.Lookup(key);
            if (n.IsNull) return XdpAction.Pass;
        }

        n.Value++;
        return XdpAction.Drop;
    }

    // ------------------------------------------------------------ rejected

    [Xdp]
    public static XdpAction RelookupUncheckedOnOneArm(XdpContext ctx)
    {
        uint key = 0;
        var n = counts.Lookup(key);
        if (n.IsNull)
        {
            counts.Update(key, 0);
            n = counts.Lookup(key);
        }

        n.Value++; // error NBPF1001
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction UncheckedRelookupInLoop(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        uint i = 1;
        if (n.IsNull) return XdpAction.Pass;
        do
        {
            n.Value += 1; // error NBPF1001
            n = counts.Lookup(i);
            i++;
        } while (i < 4);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Unchecked(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        Atomic.Add(ref n.Value, 1); // error NBPF1001
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction CheckedTheWrongWayRound(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        if (n.IsNull)
        {
            Atomic.Add(ref n.Value, 1); // error NBPF1001
        }

        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CheckedOnOnePathOnly(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        if (ctx.Packet.TryRead(out Ethhdr eth))
        {
            if (n.IsNull) return XdpAction.Pass;
        }

        Atomic.Add(ref n.Value, 1); // error NBPF1001
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction ReadValueDirectly(XdpContext ctx)
    {
        ulong seen = counts.Lookup(0).Value; // error NBPF1001
        return seen > 10 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction WriteValueUnchecked(XdpContext ctx)
    {
        var n = flows.Lookup(1);
        n.Value = 5; // error NBPF1001
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CheckedAfterUse(XdpContext ctx)
    {
        var n = counts.Lookup(0);
        Atomic.Add(ref n.Value, 1); // error NBPF1001
        if (n.IsNull) return XdpAction.Pass;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction CheckedAnotherLookup(XdpContext ctx)
    {
        var a = counts.Lookup(0);
        var b = counts.Lookup(1);
        if (a.IsNull) return XdpAction.Pass;
        Atomic.Add(ref b.Value, 1); // error NBPF1001
        return XdpAction.Drop;
    }
}
