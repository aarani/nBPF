using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What a program of <see cref="HeaderReads"/> saw, written to slot 0 of <c>seen</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct HeaderSeen
{
    /// <summary>A field of the header, read right after the <c>TryRead</c>.</summary>
    public uint Before;

    /// <summary>The same field of the same local, read again after what the program did in between.</summary>
    public uint After;

    /// <summary>What the packet holds there at the end, read from the packet anew.</summary>
    public uint Now;

    /// <summary>1 when the program ran to its end.</summary>
    public uint Done;
}

/// <summary>
/// What <c>TryRead</c> promises whatever the compiler makes of it: the local holds the header as it was when it was read. Each program reads the IPv4 header
/// behind an Ethernet header, notes its source address, does something, and notes the source address of the same local again: the two must be equal, even
/// when the packet no longer has those bytes there. Where nothing can have changed the packet, the compiler reads the fields from the packet and the local
/// takes no stack; where something may have, it keeps the copy. <c>HeaderReadTests</c> says which is which, and the kernel tests that both give the copy's
/// answers.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class HeaderReads
{
    private const uint Written = 0x01020304;

    [MaxEntries(1)] static ArrayMap<uint, HeaderSeen> seen;
    [MaxEntries(1)] static ArrayMap<uint, Iphdr> headers;

    /// <summary>Fields read, with a map lookup and stores to a map value in between: nothing that touches the packet, so no copy.</summary>
    [Xdp]
    public static XdpAction OnlyFields(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        r.After = ip.Saddr;
        r.Now = ip.Daddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>
    /// Two fields read after the packet was written, whether the header was there or not: where it was, they are what it held when it was read, and where
    /// it was not, zero. The program goes on either way, so both come to the same reads.
    /// </summary>
    [Xdp]
    public static XdpAction SavedOrZero(XdpContext ctx)
    {
        var p = ctx.Packet;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        if (!p.TryRead(14, out Iphdr ip))
            r.Done = 2;
        else
            r.Done = 1;
        // The first byte of the frame, which is there whenever anything is: written, so that the packet is no longer what was read.
        if (p.Has<byte>(0))
            p.RefAt<byte>(0) = 0x5a;
        r.After = ip.Saddr;
        r.Now = ip.Daddr;
        return XdpAction.Drop;
    }

    /// <summary>The program writes the field in the packet, through <c>RefAt</c>, between the two reads of the local.</summary>
    [Xdp]
    public static XdpAction AfterAWrite(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        p.RefAt<Iphdr>(14).Saddr = Written;
        r.After = ip.Saddr;
        r.Now = p.RefAt<Iphdr>(14).Saddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>The same write through a raw pointer, which may be into the packet anywhere.</summary>
    [Xdp]
    public static unsafe XdpAction AfterARawWrite(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        var data = ctx.Data;
        if (data + 34 > ctx.DataEnd) return XdpAction.Pass;
        *(uint*)(data + 26) = NetworkOrder.ToNetwork(Written);
        r.After = ip.Saddr;
        r.Now = NetworkOrder.ToHost(*(uint*)(data + 26));
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>A helper moves the start of the packet four bytes on: the header the local holds is no longer at offset 14.</summary>
    [Xdp]
    public static XdpAction AfterTheHeadMoved(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        if (Bpf.XdpAdjustHead(ctx, 4) != 0) return XdpAction.Aborted;
        r.After = ip.Saddr;
        if (!ctx.Packet.TryRead(14, out Iphdr moved)) return XdpAction.Pass;
        r.Now = moved.Saddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>The traffic control helper that stores bytes, which the kernel says changes packet data.</summary>
    [Tc]
    public static TcAction AfterTcBytesWereStored(SkBuffContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return TcAction.Ok;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return TcAction.Unspec;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        var bytes = NetworkOrder.ToNetwork(Written);
        if (Bpf.SkbStoreBytes(ctx, 26, in bytes, 0) != 0) return TcAction.Unspec;
        r.After = ip.Saddr;
        if (!ctx.Packet.TryRead(14, out Iphdr stored)) return TcAction.Ok;
        r.Now = stored.Saddr;
        r.Done = 1;
        return TcAction.Shot;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Scribble(Packet p)
    {
        if (p.Has<Iphdr>(14))
            p.RefAt<Iphdr>(14).Saddr = Written;
    }

    /// <summary>A function the program calls writes the field in the packet.</summary>
    [Xdp]
    public static XdpAction AfterACallThatWrites(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        Scribble(p);
        r.After = ip.Saddr;
        r.Now = p.RefAt<Iphdr>(14).Saddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static long Shift(XdpContext ctx) => Bpf.XdpAdjustHead(ctx, 4);

    /// <summary>A function the program calls moves the packet.</summary>
    [Xdp]
    public static XdpAction AfterACallThatMoves(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        if (Shift(ctx) != 0) return XdpAction.Aborted;
        r.After = ip.Saddr;
        if (!ctx.Packet.TryRead(14, out Iphdr moved)) return XdpAction.Pass;
        r.Now = moved.Saddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Note(ref HeaderSeen r, uint value) => r.Before = value;

    /// <summary>A function the program calls writes only to the map value it is handed: the packet is as it was, so no copy.</summary>
    [Xdp]
    public static XdpAction AcrossACallThatLeavesThePacketAlone(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        Note(ref r, ip.Saddr);
        r.After = ip.Saddr;
        r.Now = ip.Daddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>A read that fails leaves the local zeroed, and the program reads it all the same: the fields are 0, with no copy to read them from.</summary>
    [Xdp]
    public static XdpAction WhenTheReadFails(XdpContext ctx)
    {
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        if (!ctx.Packet.TryRead(14, out Iphdr ip))
        {
            r.Before = ip.Saddr + 7;
            r.After = (uint)ip.Ttl + 9;
            r.Done = 2;
            return XdpAction.Pass;
        }

        r.Before = ip.Saddr;
        r.After = ip.Saddr;
        r.Now = ip.Daddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>The whole header is handed on, to a map: its address is needed, so the copy is.</summary>
    [Xdp]
    public static XdpAction WhenTheHeaderIsHandedOn(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        headers.Update(0, in ip);
        r.After = ip.Saddr;
        r.Now = ip.Daddr;
        r.Done = 1;
        return XdpAction.Drop;
    }

    /// <summary>The two results are combined before anything branches on them, so a read of either local is not known to follow a read that succeeded.</summary>
    [Xdp]
    public static XdpAction WhenTheResultsAreCombined(XdpContext ctx)
    {
        var p = ctx.Packet;
        var ethernet = p.TryRead(out Ethhdr eth);
        var internet = p.TryRead(14, out Iphdr ip);
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        r.After = ip.Saddr;
        r.Now = eth.HProto;
        r.Done = ethernet & internet ? 1u : 2u;
        return XdpAction.Drop;
    }
}

/// <summary>
/// The case of <see cref="HeaderReads"/> for a helper that writes into the packet where it is: the verifier keeps the pointers into the packet, and the bytes
/// are others. An object of its own, because the helper is of Linux 5.18, which a program for packets in several pieces (<c>xdp.frags</c>) is of too.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class XdpFragsHeaderRead
{
    private const uint Written = 0x01020304;

    [MaxEntries(1)] static ArrayMap<uint, HeaderSeen> seen;

    [Xdp(Frags = true)]
    public static XdpAction AfterBytesWereStored(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var slot = seen.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ref var r = ref slot.Value;
        r.Before = ip.Saddr;
        var bytes = NetworkOrder.ToNetwork(Written);
        if (Bpf.XdpStoreBytes(ctx, 26, in bytes) != 0) return XdpAction.Aborted;
        r.After = ip.Saddr;
        r.Now = p.RefAt<Iphdr>(14).Saddr;
        r.Done = 1;
        return XdpAction.Drop;
    }
}
