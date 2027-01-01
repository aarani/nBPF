using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What a program of <see cref="RepeatedReads"/> worked out, written to slot 0 of <c>seen</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ReadsSeen
{
    public uint A;
    public uint B;
    public uint C;
    public uint D;
}

/// <summary>
/// A field read twice is loaded once, a field read back after it was stored is the value that was stored, and a value computed twice is computed once:
/// where nothing in between can have changed what would be read. Each program is one case, or one thing in between that keeps the second read. The tests
/// say which reads are left in each, and that every program answers as its plain translation does, in a kernel and in the tests' interpreter.
/// </summary>
[BpfObject]
public static partial class RepeatedReads
{
    [MaxEntries(1)] static ArrayMap<uint, ReadsSeen> seen;

    /// <summary>One field of the header read three times, with stores to the map value in between, which cannot be into the packet: one load.</summary>
    [Xdp]
    public static XdpAction FieldReadAgain(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = ip.Ttl;
        r.B = ip.Ttl + 1u;
        r.C = ip.Ttl * 2u;
        r.D = ip.Protocol;
        return XdpAction.Drop;
    }

    /// <summary>The packet is written between two reads of the same byte, through another pointer into it: the second read is a load, and finds the new byte.</summary>
    [Xdp]
    public static XdpAction PacketWrittenBetween(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out Iphdr _)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = p.RefAt<Iphdr>(14).Ttl;
        p.RefAt<byte>(22) = 7; // the TTL, by its offset in the frame
        r.B = p.RefAt<Iphdr>(14).Ttl;
        r.C = p.RefAt<Iphdr>(14).Ttl + 1u;
        r.D = p.RefAt<Iphdr>(14).Protocol;
        return XdpAction.Drop;
    }

    /// <summary>A call between two reads of the same field: the value is not kept across it, and the field is loaded again.</summary>
    [Xdp]
    public static XdpAction CallBetween(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var ttl = ip.Ttl;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = ttl;
        r.B = ip.Ttl;
        r.C = 0;
        r.D = ip.Protocol;
        return XdpAction.Drop;
    }

    /// <summary>Fields of the map value read back after they were stored: the values that were stored, and no load.</summary>
    [Xdp]
    public static XdpAction StoredThenRead(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = ip.Ttl;
        r.B = r.A + 1;
        r.C = r.A + r.B;
        r.D = r.C ^ r.A;
        return XdpAction.Drop;
    }

    /// <summary>A field stored on each of two ways and read after they meet: whichever was stored, and no load.</summary>
    [Xdp]
    public static XdpAction StoredOnTwoWays(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        if (ip.Protocol == 6)
            r.A = ip.Ttl;
        else
            r.A = ip.Tos;
        r.B = r.A + 1;
        r.C = r.A == 64 ? 1u : 2u;
        r.D = ip.Protocol;
        return XdpAction.Drop;
    }

    /// <summary>A field added to in every round of a loop: what the round before stored, and no load.</summary>
    [Xdp]
    public static XdpAction StoredInALoop(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.A = ip.Ttl;
        for (var i = 0u; i < 4; i++)
            r.A += i + 1;
        r.B = r.A;
        r.C = 0;
        r.D = 0;
        return XdpAction.Drop;
    }

    /// <summary>The same product asked for twice: one multiplication.</summary>
    [Xdp]
    public static XdpAction ComputedTwice(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        uint n = ip.Ttl;
        r.A = n * 3 + 1;
        r.B = n * 3 + 2;
        r.C = (n * 3) ^ n;
        r.D = 0;
        return XdpAction.Drop;
    }

    /// <summary>
    /// The same product before and after a comparison of what it is made from. The verifier narrows the compared register at the branch, so the product made
    /// after it has a bound the earlier one has not: it is made again.
    /// </summary>
    [Xdp]
    public static XdpAction ComputedAfterAComparison(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        uint n = ip.Ttl;
        r.A = n * 3;
        r.B = 0;
        r.C = 0;
        r.D = 0;
        if (n > 100) return XdpAction.Drop;
        r.B = n * 3;
        return XdpAction.Drop;
    }
}
