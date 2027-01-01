using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A local of 160 bytes, to give a function a frame worth counting.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct InlinedWide
{
    public ulong A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T;
}

/// <summary>
/// Functions a program calls, and whether the compiler puts their bodies where they are called: it does for one that no program calls from two places and
/// for one as short as the call, and it does not where the program would be larger or its stack deeper for it, nor for one marked
/// <c>[MethodImpl(MethodImplOptions.NoInlining)]</c>. Each program writes four numbers to slot 0 of <c>seen</c>; the tests say which calls are left in each
/// listing, and that every program answers as its plain translation does, in a kernel and in the tests' interpreter.
/// </summary>
[BpfObject]
public static partial class InlinedCalls
{
    [MaxEntries(1)] static ArrayMap<uint, ReadsSeen> seen;

    /// <summary>Called once by each of two programs: each is loaded with its own copy either way, so it goes into both.</summary>
    private static bool Header(Packet p, ref ReadsSeen r)
    {
        if (!p.TryRead(14, out Iphdr ip)) return false;
        r.A = ip.Ttl;
        r.B = ip.Protocol;
        r.C = ip.Saddr;
        return true;
    }

    /// <summary>As short as the call that it would be.</summary>
    private static uint Twice(uint value) => value * 2;

    /// <summary>Longer than a call, and called twice by one program: one copy and two calls are fewer instructions than two copies.</summary>
    private static uint Fold(uint a, uint b)
    {
        var h = a * 31 + b;
        h ^= h >> 7;
        h *= 0x9E3779B1;
        h ^= h >> 11;
        h += a ^ b;
        h ^= h << 3;
        h *= 17;
        h ^= h >> 5;
        return h;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static uint Ends(ref InlinedWide wide) => (uint)(wide.A + wide.T);

    /// <summary>A frame of 160 bytes, for as long as it runs.</summary>
    private static uint First(uint seed)
    {
        InlinedWide wide = default;
        wide.A = seed;
        wide.T = 3;
        return Ends(ref wide);
    }

    /// <summary>Another, which is on the stack after the first has left it.</summary>
    private static uint Second(uint seed)
    {
        InlinedWide wide = default;
        wide.A = seed * 5;
        wide.T = 7;
        return Ends(ref wide);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static uint Kept(uint value) => value + 1;

    [Xdp]
    public static XdpAction CalledOnce(XdpContext ctx)
    {
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!Header(ctx.Packet, ref slot.Value)) return XdpAction.Pass;
        slot.Value.D = 1;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction CalledOnceHereToo(XdpContext ctx)
    {
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!Header(ctx.Packet, ref slot.Value)) return XdpAction.Pass;
        slot.Value.D = slot.Value.A + slot.Value.B;
        return XdpAction.Tx;
    }

    [Xdp]
    public static XdpAction ShortEverywhere(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = Twice(ip.Ttl);
        r.B = Twice(ip.Protocol);
        r.C = Twice(r.A);
        r.D = Twice(Twice(ip.Tos));
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction LongTwice(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = Fold(ip.Ttl, ip.Protocol);
        r.B = Fold(ip.Protocol, ip.Ttl);
        r.C = 0;
        r.D = 0;
        return XdpAction.Drop;
    }

    /// <summary>
    /// Two functions with large frames, one after the other: they take turns on the stack. Inlined, the two frames would be the program's, side by side, and
    /// the program's stack twice as deep: they stay calls.
    /// </summary>
    [Xdp]
    public static XdpAction LargeFramesInTurn(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = First(ip.Ttl);
        r.B = Second(ip.Protocol);
        r.C = 0;
        r.D = 0;
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction MarkedNotToBe(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = Kept(ip.Ttl);
        r.B = 0;
        r.C = 0;
        r.D = 0;
        return XdpAction.Drop;
    }
}
