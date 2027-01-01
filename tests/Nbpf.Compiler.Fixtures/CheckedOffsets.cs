using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// A byte of the packet read at an offset the packet itself names: four bytes behind the Ethernet header, little-endian, so nothing is known of them but
/// what the program checks. The verifier refuses an offset it has no bound for, so the compiler compares one with the largest packet offset first, unless
/// the program's own comparison already told the verifier (and the compiler) as much. Each program is one case of that; <c>OptimizerTests</c> says which
/// keep the compiler's comparison, and the kernel tests that every one loads and answers as its plain translation does. The answer is the parity of what was
/// read: <see cref="XdpAction.Drop"/> for odd, <see cref="XdpAction.Tx"/> for even, <see cref="XdpAction.Pass"/> when the program gave up.
/// <para>Most of the programs copy what they read to a local of their own (<c>var n = read</c>) before they compare it, which makes it one value whatever the
/// compiler does with the reads. <see cref="FieldCompared"/> does not: what <c>TryRead</c> filled is read from the packet wherever it is used, and it is the
/// compiler's making one load of the two reads that lets the comparison of the first speak for the second.</para>
/// </summary>
[BpfObject]
public static partial class CheckedOffsets
{
    [MaxEntries(1)] static ArrayMap<uint, uint> calls;

    /// <summary>The offset is made after the program compared what it is made from with a constant: the verifier has the bound, so nothing is compared again.</summary>
    [Xdp]
    public static XdpAction AfterAComparison(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint read)) return XdpAction.Pass;
        var n = read;
        if (n > 64) return XdpAction.Pass;
        if (!p.TryRead(18 + (int)n, out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>The same with no local in between: the value compared and the value added to are two reads of the packet, which are one load.</summary>
    [Xdp]
    public static XdpAction FieldCompared(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint n)) return XdpAction.Pass;
        if (n > 64) return XdpAction.Pass;
        if (!p.TryRead(18 + (int)n, out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>The offset is made before the comparison, in a register of its own that the verifier learns nothing about: the compiler's comparison stays.</summary>
    [Xdp]
    public static XdpAction SumMadeFirst(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint read)) return XdpAction.Pass;
        var n = read;
        var offset = 18 + (int)n;
        if (n > 64) return XdpAction.Pass;
        if (!p.TryRead(offset, out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>A mask after a comparison that left it nothing to clear: the mask goes, and so does the compiler's comparison.</summary>
    [Xdp]
    public static XdpAction MaskedAfterAComparison(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint read)) return XdpAction.Pass;
        var n = read;
        if (n > 63) return XdpAction.Pass;
        if (!p.TryRead(18 + (int)(n & 63), out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>A signed comparison of a value that cannot be negative (two bytes of the packet): the verifier carries the bound over.</summary>
    [Xdp]
    public static XdpAction SignedComparison(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out ushort raw)) return XdpAction.Pass;
        int n = raw;
        if (n >= 100) return XdpAction.Pass;
        if (!p.TryRead(18 + n, out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>Compared with another value, not with a constant: verifiers before 6.8 learn nothing from that, so the compiler's comparison stays.</summary>
    [Xdp]
    public static XdpAction AgainstAValue(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint read) || !p.TryRead(18, out byte most)) return XdpAction.Pass;
        var (n, limit) = (read, most);
        if (n > limit) return XdpAction.Pass;
        if (!p.TryRead(18 + (int)n, out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>Never compared: the compiler's comparison is all that bounds the offset.</summary>
    [Xdp]
    public static XdpAction Unbounded(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint read)) return XdpAction.Pass;
        var n = read;
        if (!p.TryRead(18 + (int)n, out byte b)) return XdpAction.Pass;
        return (b & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }

    /// <summary>
    /// Five compared values kept across a call, with the cursor: more than the four registers a call keeps, so some of them wait on the stack. The verifier
    /// narrowed the register each was compared in, not its slot, so for those the compiler's comparison stays; for the ones that kept a register it goes.
    /// </summary>
    [Xdp]
    public static XdpAction KeptAcrossACall(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out uint first) || !p.TryRead(18, out uint second) || !p.TryRead(22, out uint third) || !p.TryRead(26, out uint fourth)
            || !p.TryRead(30, out uint fifth))
            return XdpAction.Pass;
        var (a, b, c, d, e) = (first, second, third, fourth, fifth);
        if (a > 8 || b > 8 || c > 8 || d > 8 || e > 8) return XdpAction.Pass;

        var slot = calls.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        slot.Value++;

        if (!p.TryRead(34 + (int)a, out byte v) || !p.TryRead(34 + (int)b, out byte w) || !p.TryRead(34 + (int)c, out byte x)
            || !p.TryRead(34 + (int)d, out byte y) || !p.TryRead(34 + (int)e, out byte z))
            return XdpAction.Pass;
        return ((v + w + x + y + z) & 1) != 0 ? XdpAction.Drop : XdpAction.Tx;
    }
}

/// <summary>
/// A counted loop that calls a kernel function. Round an iterator's <c>next</c> a verifier forgets what it knew of the values that changed, and nothing in BTF
/// says which kernel function is one, so the compiler takes no bound from the count of such a loop: the shift keeps the mask C# gives it.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class KfuncCountedLoop
{
    [MaxEntries(1)] static ArrayMap<uint, uint> seen;

    [Fentry("bpf_fentry_test1")]
    public static int OnTest(FentryContext ctx)
    {
        var bits = 0u;
        for (var i = 0; i < 20; i++)
        {
            Kfuncs.BpfRcuReadLock();
            bits |= 1u << i;
            Kfuncs.BpfRcuReadUnlock();
        }

        var entry = seen.Lookup(0);
        if (!entry.IsNull)
            entry.Value = bits;
        return 0;
    }
}
