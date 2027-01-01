using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

// Loops the compiler proves bounded and a kernel accepts (docs/compiler/loop-bounds.md), one object each. The shapes the
// verifier refuses are in the negative fixtures, where each is an error at its loop. Every program stores its result in the map,
// so none of the work is dead.

/// <summary>Constant bound.</summary>
[BpfObject]
public static partial class LoopCounted
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        for (uint i = 0; i < 16; i++) sum += i * 3;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Bound clamped by a mask.</summary>
[BpfObject]
public static partial class LoopClamped
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < (n & 31u); i++) sum += i * 3 + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Bound checked before the loop.</summary>
[BpfObject]
public static partial class LoopChecked
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        if (n > 32) return XdpAction.Pass;
        for (uint i = 0; i < n; i++) sum += i * 3 + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Counts down from a clamped value.</summary>
[BpfObject]
public static partial class LoopDownCount
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (var i = n & 15u; i > 0; i--) sum += i * 5;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Steps by seven to a constant.</summary>
[BpfObject]
public static partial class LoopStrided
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < 100; i += 7) sum += i + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>A 64-bit counter to a constant.</summary>
[BpfObject]
public static partial class LoopWide
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (ulong i = 0; i < 40; i++) sum += i * 3 + n;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Two nested constant loops.</summary>
[BpfObject]
public static partial class LoopNested
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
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
}

/// <summary>A constant loop whose body calls a subprogram.</summary>
[BpfObject]
public static partial class LoopWithCall
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static uint Mix(uint a, uint b) => (a * 31) ^ (b + 7);

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < 8; i++) sum += Mix(i, n);
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>A data-dependent loop with a step cap. The body is branchless on purpose: a body that
/// branches on the data (the usual `x odd ? 3x+1 : x/2`) makes every iteration double the paths the
/// verifier has to walk, and whether it prunes them depends on the kernel. 6.8 and 6.18 accept it in
/// a few thousand instructions, while the ubuntu-latest runner's kernel gives up after a million.</summary>
[BpfObject]
public static partial class LoopWhileCapped
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        var x = n + 3; var steps = 0;
        while (x != 1 && steps < 100)
        {
            var odd = x & 1;
            x = odd * (3 * x + 1) + (1 - odd) * (x / 2);
            steps++;
        }
        sum = (ulong)steps;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Reads a byte of the packet per iteration.</summary>
[BpfObject]
public static partial class LoopOverPacket
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        for (uint i = 0; i < 20; i++)
        {
            if (!ctx.Packet.TryRead(14 + (int)i, out byte b)) break;
            sum += b;
        }
        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>More values live across the loop than there are registers, so some are spilled.</summary>
[BpfObject]
public static partial class LoopPressure
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        ulong a = first, b = first + 1UL, c = first + 2UL, d = first + 3UL, e = first + 4UL, f = first + 5UL, g = first + 6UL, h = first + 7UL;
        for (uint i = 0; i < 16; i++)
        {
            a += b; b += c; c += d; d += e; e += f; f += g; g += h; h += a ^ i;
        }

        slot.Value = a ^ b ^ c ^ d ^ e ^ f ^ g ^ h;
        return XdpAction.Drop;
    }
}

/// <summary>Each iteration writes the entry the one before it looked up, so the pointer checked before the loop changes in it.</summary>
[BpfObject]
public static partial class LoopRelookup
{
    [MaxEntries(8)] static ArrayMap<uint, ulong> slots;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = slots.Lookup(0);
        uint i = 1;
        if (slot.IsNull) return XdpAction.Aborted;
        do
        {
            slot.Value += 1;
            slot = slots.Lookup(i);
            if (slot.IsNull) return XdpAction.Drop;
            i++;
        } while (i <= 4);
        return XdpAction.Pass;
    }
}

/// <summary>Inner loops bounded by the counter of a do/while, which holds its start value the first time round.</summary>
[BpfObject]
public static partial class LoopDoWhile
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        uint up = 0;
        do
        {
            for (uint j = 0; j < 16 - up; j++) sum += j;
            up++;
        } while (up < 8);

        uint down = 10;
        do
        {
            for (uint j = 0; j < down; j++) sum += j;
            down--;
        } while (down > 1);

        int i = 0;
        do
        {
            for (int j = 8; j > i; j--) sum += (ulong)j;
            i++;
        } while (i < 4);

        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>Bounds checked by a signed comparison against a value that may be negative.</summary>
[BpfObject]
public static partial class LoopSignedLower
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        int n = first & 7;
        int m = (sbyte)first;
        ulong sum = 0;
        if (n > m)
            for (int j = 10; j > n; j--) sum += (ulong)j;
        if (m < n)
            for (int j = 10; j > n; j--) sum += (ulong)j;
        if (n >= m)
            for (int j = 10; j >= n; j--) sum += (ulong)j;

        slot.Value = sum;
        return XdpAction.Drop;
    }
}

/// <summary>A signed limit from a map, only checked from above: a negative one means no iterations.</summary>
[BpfObject]
public static partial class LoopSignedLimit
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;
    [MaxEntries(1)] static ArrayMap<uint, int> limit;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        var bound = limit.Lookup(0);
        if (bound.IsNull) return XdpAction.Aborted;
        int n = bound.Value;
        if (n > 64) return XdpAction.Pass;
        ulong sum = 0;
        for (int i = 0; i < n; i++) sum += (ulong)i;
        for (int i = n; i > 0; i--) sum += (ulong)i * 10_000;
        for (long i = 0; i < n; i++) sum += 100_000_000;
        slot.Value = sum;
        return XdpAction.Drop;
    }
}
