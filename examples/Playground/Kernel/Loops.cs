using Nbpf.Kernel;

namespace Playground.Kernel;

/// <summary>
/// Every shape of loop the compiler can prove bounded, one XDP program each. The verifier refuses a loop it cannot prove
/// terminates, so each of these has a bound it can see: a constant, a mask, a check before the loop, a count down from a clamped
/// value, a stride, nested constants, a step cap, or a read per iteration that stops at the end of the packet.
///
/// The host runs them with BPF_PROG_TEST_RUN, which needs no network and no tracing, and compares every result with the same
/// computation in C# (Host/LoopsCheck.cs). The input is a packet whose first byte is <c>n</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class Loops
{
    // One slot per program, in the order they are declared below.
    [MaxEntries(8)] static ArrayMap<uint, ulong> results;

    /// <summary>A constant bound.</summary>
    [Xdp]
    public static XdpAction Counted(XdpContext ctx)
    {
        var slot = results.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        for (uint i = 0; i < 16; i++) sum += i * 3;
        slot.Value = sum;
        return XdpAction.Drop;
    }

    /// <summary>A bound the packet chooses, clamped by a mask to at most 31.</summary>
    [Xdp]
    public static XdpAction Masked(XdpContext ctx)
    {
        var slot = results.Lookup(1);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < (n & 31u); i++) sum += i * 3 + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }

    /// <summary>A bound the packet chooses, checked before the loop: above 32 the program gives up with Pass.</summary>
    [Xdp]
    public static XdpAction Checked(XdpContext ctx)
    {
        var slot = results.Lookup(2);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        if (n > 32) return XdpAction.Pass;
        for (uint i = 0; i < n; i++) sum += i * 3 + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }

    /// <summary>Counts down from a value clamped to 15.</summary>
    [Xdp]
    public static XdpAction DownCount(XdpContext ctx)
    {
        var slot = results.Lookup(3);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (var i = n & 15u; i > 0; i--) sum += i * 5;
        slot.Value = sum;
        return XdpAction.Drop;
    }

    /// <summary>Steps by seven up to a constant.</summary>
    [Xdp]
    public static XdpAction Strided(XdpContext ctx)
    {
        var slot = results.Lookup(4);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < 100; i += 7) sum += i + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }

    /// <summary>Two nested constant loops: 64 iterations of the body.</summary>
    [Xdp]
    public static XdpAction Nested(XdpContext ctx)
    {
        var slot = results.Lookup(5);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < 8; i++)
            for (uint j = 0; j < 8; j++)
                sum += i * j + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }

    /// <summary>
    /// A loop whose length depends on the data, kept in check by a step cap: the Collatz walk from <c>n + 3</c>, at most 100 steps.
    /// The body is branchless on purpose. A body that branches on the data doubles the paths the verifier has to walk on every
    /// iteration, and whether a kernel manages to prune them depends on its version.
    /// </summary>
    [Xdp]
    public static XdpAction Collatz(XdpContext ctx)
    {
        var slot = results.Lookup(6);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        var x = n + 3;
        var steps = 0;
        while (x != 1 && steps < 100)
        {
            var odd = x & 1;
            x = odd * (3 * x + 1) + (1 - odd) * (x / 2);
            steps++;
        }

        slot.Value = (ulong)steps;
        return XdpAction.Drop;
    }

    /// <summary>
    /// A hash (FNV-1a, 64 bit) of up to 20 bytes of the packet, one read per iteration. The read is bounds checked, and the loop stops
    /// early on a short packet.
    /// </summary>
    [Xdp]
    public static XdpAction Fnv(XdpContext ctx)
    {
        var slot = results.Lookup(7);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong hash = 14695981039346656037UL;
        for (uint i = 0; i < 20; i++)
        {
            if (!ctx.Packet.TryRead(14 + (int)i, out byte b)) break;
            hash = (hash ^ b) * 1099511628211UL;
        }

        slot.Value = hash;
        return XdpAction.Drop;
    }
}
