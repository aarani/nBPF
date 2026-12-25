using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Loops the compiler accepts and ones it refuses, side by side. Markers work as in <see cref="Restrictions"/>: a
/// loop with an <c>error</c> comment is refused at that line, every other loop in the file is accepted. Some refusals
/// are loops the verifier would take, which the compiler cannot prove bounded yet; those say so.
/// </summary>
[BpfObject]
public static partial class LoopBounds
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> table;
    static ulong sink;

    private static byte First(XdpContext ctx) => ctx.Packet.TryRead(0, out byte b) ? b : (byte)0;

    [Xdp]
    public static XdpAction ByteCounter(XdpContext ctx)
    {
        ulong sum = 0;
        for (byte i = 0; i < 100; i++) sum += i;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ByteCounterThatWraps(XdpContext ctx)
    {
        ulong sum = 0;
        // 250 + 10 wraps a byte back to 4, and the loop starts over: it is not bounded.
        for (byte i = 0; i < 255; i += 10) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction SignedUp(XdpContext ctx)
    {
        ulong sum = 0;
        for (int i = 0; i < 16; i++) sum += (ulong)i;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction SignedDown(XdpContext ctx)
    {
        ulong sum = 0;
        for (int i = 15; i >= 0; i--) sum += (ulong)i;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction NotEqualToAConstant(XdpContext ctx)
    {
        ulong sum = 0;
        for (uint i = 0; i != 10; i++) sum += i;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction NotEqualToAVariable(XdpContext ctx)
    {
        uint n = First(ctx);
        ulong sum = 0;
        for (uint i = 0; i != n; i++) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction InnerBoundedByOuter(XdpContext ctx)
    {
        ulong sum = 0;
        for (uint i = 0; i < 8; i++)
            for (uint j = 0; j < i; j++)
                sum += i * j;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction DoWhile(XdpContext ctx)
    {
        ulong sum = 0;
        uint i = 0;
        do
        {
            sum += i;
            i++;
        } while (i < 10);
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction DoWhileThatWrapsFirst(XdpContext ctx)
    {
        ulong sum = 0;
        byte i = 255;
        // The first step wraps to 0, so the counter is not where the arithmetic of the bound puts it.
        do sum += i; // error NBPF6001
        while (++i < 8);
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction BelowANegativeAsUnsigned(XdpContext ctx)
    {
        ulong n = First(ctx) & 15UL;
        ulong sum = 0;
        if (n < 0xFFFF_FFF0_0000_0000UL)
            for (ulong i = 0; i < n; i++) sum += i;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction AboveAsUnsignedButMaybeNegative(XdpContext ctx)
    {
        var v = First(ctx) > 100 ? -10_000_000_000L : 5L;
        ulong sum = 0;
        if ((ulong)v > 2)
            for (long j = 10; j > v; j--) sum += (ulong)j; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction TwoCounters(XdpContext ctx)
    {
        ulong sum = 0;
        for (uint i = 0, j = 100; i < 50 && j > 0; i++, j -= 3) sum += i + j;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction BoundedByAMapValue(XdpContext ctx)
    {
        var slot = table.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        for (ulong i = 0; i < slot.Value; i++) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction SignedLimitNotCheckedAbove(XdpContext ctx)
    {
        var slot = table.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        int n = (int)slot.Value;
        ulong sum = 0;
        for (int i = 0; i < n; i++) sum += (ulong)i; // error NBPF6001
        if (n < 0) return XdpAction.Pass;
        for (int i = 0; i < n; i++) sum += (ulong)i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction SignedLimitComparedUnsigned(XdpContext ctx)
    {
        var slot = table.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        int n = (int)slot.Value;
        if (n > 64) return XdpAction.Pass;
        ulong sum = 0;
        for (uint i = 0; i < (uint)n; i++) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ByteCountingDownThatWraps(XdpContext ctx)
    {
        ulong sum = 0;
        // A byte is never below zero, so the signed comparison it is widened for is always true.
        for (byte i = 10; i >= 0; i--) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    private static ulong Total(uint n)
    {
        ulong sum = 0;
        for (uint i = 0; i < n; i++) sum += i; // error NBPF6001
        return sum;
    }

    [Xdp]
    public static XdpAction BoundedByAParameterOfACallee(XdpContext ctx)
    {
        // The callee's bound is its parameter, whatever this call passes: refused (the verifier would take it).
        sink = Total(8);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ExitTestedOnlySometimes(XdpContext ctx)
    {
        ulong sum = 0;
        // The counter steps every time round but is only compared on iterations where the packet byte is not zero:
        // with a packet of zeros the loop never ends, so `i >= 16` is not a bound.
        for (uint i = 0; ; i++)
        {
            if (ctx.Packet.TryRead(14 + (int)(i & 31), out byte b) && b != 0 && i >= 16) break; // error NBPF6001
            sum += i;
        }

        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ShiftedBoundThatWraps(XdpContext ctx)
    {
        // n is at most 0x4000000000000001, which shifted by two wraps to 4. A smaller n shifts to any multiple of four, so the loop has no bound.
        ulong n = Bpf.KtimeGetNs() & 0x7FFFFFFFFFFFFFFF;
        if (n > 0x4000000000000001) return XdpAction.Pass;
        ulong sum = 0;
        for (ulong i = 0; i < n << 2; i++) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction ShiftedBoundThatFits(XdpContext ctx)
    {
        ulong n = Bpf.KtimeGetNs() & 15;
        ulong sum = 0;
        for (ulong i = 0; i < n << 2; i++) sum += i;
        sink = sum;
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Doubling(XdpContext ctx)
    {
        ulong sum = 0;
        // Bounded by log2(1000), but the counter does not move by a constant: refused (the verifier would take it).
        for (uint i = 1; i < 1000; i *= 2) sum += i; // error NBPF6001
        sink = sum;
        return XdpAction.Pass;
    }
}
