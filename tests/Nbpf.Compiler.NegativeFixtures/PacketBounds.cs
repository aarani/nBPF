using System.Runtime.CompilerServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Packet accesses the compiler proves inside the packet, and ones it cannot. A line that ends in a marker comment naming a code (error, then the NBPF
/// number) must be reported with exactly that code; every other line must be clean. The kernel tests load the accepted programs.
/// </summary>
[BpfObject]
public static partial class PacketBounds
{
    [MaxEntries(16)] static HashMap<uint, ulong> seen;

    // ------------------------------------------------------------ accepted

    [Xdp]
    public static XdpAction HasThenRefAt(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Iphdr>(14)) return XdpAction.Pass;
        ref var ip = ref p.RefAt<Iphdr>(14);
        return ip.Ttl == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>One check of the longer range covers reads inside it, in any order and at other offsets.</summary>
    [Xdp]
    public static XdpAction OneCheckForSeveral(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ipv6hdr>(14)) return XdpAction.Pass;
        ref var eth = ref p.RefAt<Ethhdr>(0);
        ref var ip6 = ref p.RefAt<Ipv6hdr>(14);
        return eth.HProto == EtherType.Ipv6 && ip6.HopLimit == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction BothChecksInABool(XdpContext ctx)
    {
        var p = ctx.Packet;
        var there = p.Has<Ethhdr>(0) && p.Has<Iphdr>(14);
        if (!there) return XdpAction.Pass;
        return p.RefAt<Iphdr>(14).Ttl == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>A successful <c>TryRead</c> checked the bytes as <c>Has</c> does.</summary>
    [Xdp]
    public static XdpAction TryReadCovers(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth)) return XdpAction.Pass;
        return p.RefAt<Ethhdr>(0).HProto == eth.HProto ? XdpAction.Pass : XdpAction.Drop;
    }

    /// <summary>A variable offset in one local, checked and used.</summary>
    [Xdp]
    public static XdpAction VariableOffset(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        var l4 = 14 + ip.Ihl * 4;
        if (!p.Has<Tcphdr>(l4)) return XdpAction.Pass;
        ref var tcp = ref p.RefAt<Tcphdr>(l4);
        ref var port = ref p.RefAt<ushort>(l4 + 2);
        return tcp.Syn == 1 && port == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static unsafe XdpAction RawPointers(XdpContext ctx)
    {
        var data = ctx.Data;
        var end = ctx.DataEnd;
        if (data + sizeof(Ethhdr) + sizeof(Iphdr) > end) return XdpAction.Pass;
        var eth = (Ethhdr*)data;
        var ip = (Iphdr*)(data + Unsafe.SizeOf<Ethhdr>());
        ushort word = ((ushort*)data)[6];
        return eth->HProto == NetworkOrder.ToHost(word) && ip->Ttl == data[22] ? XdpAction.Pass : XdpAction.Drop;
    }

    /// <summary>A variable offset the verifier can bound, and a check of the very pointer that is read.</summary>
    [Xdp]
    public static unsafe XdpAction RawVariable(XdpContext ctx)
    {
        var data = ctx.Data;
        var end = ctx.DataEnd;
        if (data + 15 > end) return XdpAction.Pass;
        var p = data + 14 + (data[14] & 0x0F) * 4;
        if (p + 4 > end) return XdpAction.Pass;
        return *(ushort*)(p + 2) == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>A loop that walks a pointer and checks it each time.</summary>
    [Xdp]
    public static unsafe XdpAction WalkingPointer(XdpContext ctx)
    {
        var p = ctx.Data;
        var end = ctx.DataEnd;
        uint sum = 0;
        for (var i = 0; i < 8; i++)
        {
            if (p + 1 > end) break;
            sum += *p;
            p++;
        }

        return sum == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>The cursor and the pointer are the same packet: a check of one covers constant offsets of the other.</summary>
    [Xdp]
    public static unsafe XdpAction EitherWayOfChecking(XdpContext ctx)
    {
        var data = ctx.Data;
        if (!ctx.Packet.Has<Iphdr>(14)) return XdpAction.Pass;
        return data[14 + 8] == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    private static unsafe int Ttl(Iphdr* ip) => ip->Ttl;

    private static int Protocol(Packet p) => p.RefAt<Iphdr>(14).Protocol;

    /// <summary>What a caller has checked, a callee may use.</summary>
    [Xdp]
    public static unsafe XdpAction ThroughACall(XdpContext ctx)
    {
        var data = ctx.Data;
        var p = ctx.Packet;
        if (!p.Has<Iphdr>(14)) return XdpAction.Pass;
        return Ttl((Iphdr*)(data + 14)) == 0 && Protocol(p) == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>Taken again after a helper that moves the packet.</summary>
    [Xdp]
    public static XdpAction TakenAgain(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ethhdr>(0)) return XdpAction.Pass;
        Bpf.XdpAdjustHead(ctx, 4);
        var again = ctx.Packet;
        if (!again.Has<Ethhdr>(0)) return XdpAction.Pass;
        return again.RefAt<Ethhdr>(0).HProto == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>An offset from a long chain of values that each use the last one twice: its range is found once, not once for each way down the chain.</summary>
    [Xdp]
    public static unsafe XdpAction OffsetFromALongHash(XdpContext ctx)
    {
        var data = ctx.Data;
        var end = ctx.DataEnd;
        if (data + 15 > end) return XdpAction.Pass;
        uint h = data[14];
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        h ^= h >> 7;
        h ^= h << 3;
        var p = data + (h & 31);
        if (p + 1 > end) return XdpAction.Pass;
        return *p == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>A helper, and a map's key, may be given checked packet memory.</summary>
    [Xdp]
    public static unsafe XdpAction HelperGivenCheckedMemory(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 34 > ctx.DataEnd) return XdpAction.Pass;
        var n = seen.Lookup(in *(uint*)(data + 26));
        if (!n.IsNull) Atomic.Add(ref n.Value, 1);
        return Bpf.CsumDiff(in *(Iphdr*)(data + 14), 0) == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>The metadata before the packet is bytes of its own, which a cursor checks as it does the packet's.</summary>
    [Xdp]
    public static XdpAction MetadataHasThenRefAt(XdpContext ctx)
    {
        var meta = ctx.Metadata;
        if (!meta.Has<ulong>(0)) return XdpAction.Pass;
        return meta.RefAt<uint>(4) == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>A raw pointer into the metadata is compared with <c>Data</c>, where the metadata ends.</summary>
    [Xdp]
    public static unsafe XdpAction MetadataRaw(XdpContext ctx)
    {
        var meta = ctx.DataMeta;
        if (meta + 4 > ctx.Data) return XdpAction.Pass;
        return *(uint*)meta == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe uint Tag(Packet meta, byte* at) => meta.RefAt<uint>(0) + *(uint*)at;

    /// <summary>What a caller has checked of the metadata, a callee may use.</summary>
    [Xdp]
    public static unsafe XdpAction MetadataThroughACall(XdpContext ctx)
    {
        var at = ctx.DataMeta;
        var meta = ctx.Metadata;
        if (!meta.Has<uint>(0)) return XdpAction.Pass;
        return Tag(meta, at) == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    // ------------------------------------------------------------ loaded again after the check

    [Xdp]
    public static unsafe XdpAction RawReload(XdpContext ctx)
    {
        if (ctx.Data + 14 > ctx.DataEnd) return XdpAction.Pass;
        var data = ctx.Data;
        return data[13] == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CursorReload(XdpContext ctx)
    {
        if (!ctx.Packet.Has<Iphdr>(14)) return XdpAction.Pass;
        return ctx.Packet.RefAt<Iphdr>(14).Ttl == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>The pointer a cursor checked is the one <c>ctx.Data</c> gives, and the other way round.</summary>
    [Xdp]
    public static unsafe XdpAction CursorThenPointerThenCursor(XdpContext ctx)
    {
        if (!ctx.Packet.Has<Ethhdr>(0)) return XdpAction.Pass;
        var first = ctx.Data[13];
        if (ctx.Data + 15 > ctx.DataEnd) return XdpAction.Pass;
        return ctx.Packet.RefAt<byte>(14) == first ? XdpAction.Drop : XdpAction.Pass;
    }

    /// <summary>The checked register has to live through a helper call and a loop to be there for the loads after them.</summary>
    [Xdp]
    public static unsafe XdpAction ReloadAfterAHelperAndInALoop(XdpContext ctx)
    {
        if (ctx.Data + 18 > ctx.DataEnd) return XdpAction.Pass;
        ulong sum = Bpf.KtimeGetNs() & 1;
        for (var i = 0; i < 4; i++)
            sum += (ulong)(ctx.Data[14] + ctx.Data[17]);
        return sum + ctx.Data[13] == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CursorAssignedAgain(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ethhdr>(0)) return XdpAction.Pass;
        if (ctx.IngressIfindex == 0) p = ctx.Packet;
        return p.RefAt<Ethhdr>(0).HProto == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static unsafe XdpAction MetadataReload(XdpContext ctx)
    {
        if (ctx.DataMeta + 4 > ctx.Data) return XdpAction.Pass;
        return *(uint*)ctx.DataMeta == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    // ------------------------------------------------------------ refused

    /// <summary>Each branch loaded and checked its own pointer, and there is no one register the load after them could use.</summary>
    [Xdp]
    public static unsafe XdpAction EachBranchChecksItsOwn(XdpContext ctx)
    {
        if (ctx.IngressIfindex == 0)
        {
            if (ctx.Data + 14 > ctx.DataEnd) return XdpAction.Pass;
        }
        else
        {
            if (ctx.Data + 14 > ctx.DataEnd) return XdpAction.Tx;
        }

        return ctx.Data[13] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    private static unsafe byte Thirteenth(XdpContext ctx) => ctx.Data[13]; // error NBPF1004

    /// <summary>A called function reads the context for itself, so what its caller checked is not of the pointer it gets.</summary>
    [Xdp]
    public static unsafe XdpAction LoadedByTheCallee(XdpContext ctx)
    {
        if (ctx.Data + 14 > ctx.DataEnd) return XdpAction.Pass;
        return Thirteenth(ctx) == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static unsafe XdpAction MetadataUnchecked(XdpContext ctx) => *(uint*)ctx.DataMeta == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004

    [Xdp]
    public static unsafe XdpAction MetadataCheckedAgainstDataEnd(XdpContext ctx)
    {
        var meta = ctx.DataMeta;
        if (meta + 4 > ctx.DataEnd) return XdpAction.Pass;
        return *(uint*)meta == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    [Xdp]
    public static XdpAction PacketCheckIsNotOfTheMetadata(XdpContext ctx)
    {
        if (!ctx.Packet.Has<ulong>(0)) return XdpAction.Pass;
        return ctx.Metadata.RefAt<uint>(0) == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    [Xdp]
    public static XdpAction MetadataCheckIsNotOfThePacket(XdpContext ctx)
    {
        if (!ctx.Metadata.Has<ulong>(0)) return XdpAction.Pass;
        return ctx.Packet.RefAt<uint>(0) == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    [Xdp]
    public static unsafe XdpAction HelperGivenUncheckedMemory(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 14 > ctx.DataEnd) return XdpAction.Pass;
        return Bpf.CsumDiff(in *(Iphdr*)(data + 14), 0) == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    [Xdp]
    public static unsafe XdpAction MapKeyFromUncheckedMemory(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 14 > ctx.DataEnd) return XdpAction.Pass;
        var n = seen.Lookup(in *(uint*)(data + 26)); // error NBPF1004
        return n.IsNull ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction NoHas(XdpContext ctx)
    {
        return ctx.Packet.RefAt<Iphdr>(14).Ttl == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    [Xdp]
    public static XdpAction HasTooShort(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ethhdr>(0)) return XdpAction.Pass;
        return p.RefAt<Iphdr>(14).Ttl == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    [Xdp]
    public static XdpAction HasOnOnePathOnly(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (ctx.Packet.Has<byte>(0))
            _ = p.Has<Iphdr>(14);
        return p.RefAt<Iphdr>(14).Ttl == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    [Xdp]
    public static XdpAction CheckedBranchNotTaken(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (p.Has<Iphdr>(14)) return XdpAction.Pass;
        return p.RefAt<Iphdr>(14).Ttl == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    /// <summary>The same number computed twice is not the same pointer.</summary>
    [Xdp]
    public static XdpAction OffsetComputedAgain(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        if (!p.Has<Udphdr>(14 + ip.Ihl * 4)) return XdpAction.Pass;
        return p.RefAt<Udphdr>(14 + ip.Ihl * 4).Dest == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1003
    }

    [Xdp]
    public static unsafe XdpAction RawNoCheck(XdpContext ctx)
    {
        return ctx.Data[0] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    [Xdp]
    public static unsafe XdpAction RawCheckTooShort(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 14 > ctx.DataEnd) return XdpAction.Pass;
        return data[14] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    [Xdp]
    public static unsafe XdpAction RawWrite(XdpContext ctx)
    {
        var eth = (Ethhdr*)ctx.Data;
        eth->HProto = EtherType.Ip; // error NBPF1004
        return XdpAction.Tx;
    }

    [Xdp]
    public static unsafe XdpAction RawBeforeThePacket(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 14 > ctx.DataEnd) return XdpAction.Pass;
        return data[-1] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    [Xdp]
    public static unsafe XdpAction RawCheckOfAnotherPointer(XdpContext ctx)
    {
        var data = ctx.Data;
        var end = ctx.DataEnd;
        if (data + 15 > end) return XdpAction.Pass;
        int n = data[14];
        if (data + n + 1 > end) return XdpAction.Pass;
        return data[n] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    /// <summary>The pointer of the last round is not the one this round checks, though one instruction made both.</summary>
    [Xdp]
    public static unsafe XdpAction PointerOfTheLastRound(XdpContext ctx)
    {
        var data = ctx.Data;
        var end = ctx.DataEnd;
        if (data + 15 > end) return XdpAction.Pass;
        var previous = data;
        uint sum = 0;
        for (var i = 0; i < 4; i++)
        {
            var p = data + ((data[14] + i) & 63);
            if (p + 1 <= end) sum += *previous; // error NBPF1004
            previous = p;
        }

        return sum == 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static unsafe XdpAction ReadsDataEnd(XdpContext ctx)
    {
        return *ctx.DataEnd == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1005
    }

    [Xdp]
    public static unsafe XdpAction MovesDataEnd(XdpContext ctx)
    {
        var last = ctx.DataEnd - 4; // error NBPF1005
        if (ctx.Data > last) return XdpAction.Pass;
        return XdpAction.Drop;
    }

    static ulong far;

    [Xdp]
    public static unsafe XdpAction UnboundedOffset(XdpContext ctx)
    {
        var data = ctx.Data;
        var p = data + (long)far; // error NBPF1005
        if (p + 1 > ctx.DataEnd) return XdpAction.Pass;
        return *p == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1004
    }

    [Xdp]
    public static XdpAction StaleCursor(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ethhdr>(0)) return XdpAction.Pass;
        Bpf.XdpAdjustHead(ctx, 4);
        return p.Has<Ethhdr>(0) ? XdpAction.Drop : XdpAction.Pass; // error NBPF1006
    }

    [Xdp]
    public static unsafe XdpAction StalePointer(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 14 > ctx.DataEnd) return XdpAction.Pass;
        Bpf.XdpAdjustHead(ctx, 4);
        return data[0] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1006
    }

    [Xdp]
    public static unsafe XdpAction StaleAfterAPull(XdpContext ctx)
    {
        var data = ctx.Data;
        if (data + 14 > ctx.DataEnd) return XdpAction.Pass;
        Kfuncs.BpfXdpPullData(ctx, 64);
        return data[0] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1006
    }

    private static void Grow(XdpContext ctx) => Bpf.XdpAdjustHead(ctx, -4);

    [Xdp]
    public static XdpAction StaleAfterACall(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ethhdr>(0)) return XdpAction.Pass;
        ref var eth = ref p.RefAt<Ethhdr>(0);
        Grow(ctx);
        return eth.HProto == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF1006
    }

    [Xdp]
    public static XdpAction IndexedByAVariable(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth)) return XdpAction.Pass;
        var i = (int)(Bpf.KtimeGetNs() & 3);
        return eth.HDest[i] == 0 ? XdpAction.Drop : XdpAction.Pass; // error NBPF2006
    }

    // The helpers that move the packet though their descriptions in the header do not say so.

    [SkMsg]
    public static SkAction StaleAfterAMessagePush(SkMsgContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<uint>(0)) return SkAction.Pass;
        Bpf.MsgPushData(ctx, 0, 2, 0);
        return p.Has<uint>(0) ? SkAction.Drop : SkAction.Pass; // error NBPF1006
    }

    [SkMsg]
    public static SkAction StaleAfterAMessagePop(SkMsgContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<uint>(0)) return SkAction.Pass;
        Bpf.MsgPopData(ctx, 0, 2, 0);
        return p.Has<uint>(0) ? SkAction.Drop : SkAction.Pass; // error NBPF1006
    }

    [SockOps]
    public static int StaleAfterAHeaderOption(SockOpsContext ctx)
    {
        var p = ctx.Headers;
        if (!p.Has<uint>(0)) return 1;
        uint option = 0;
        Bpf.StoreHdrOpt(ctx, in option, 0);
        return p.Has<uint>(0) ? 1 : 0; // error NBPF1006
    }

    [MaxEntries(1)] static ProgramArray next;

    [Xdp]
    public static XdpAction StaleAfterATailCallThatFailed(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.Has<Ethhdr>(0)) return XdpAction.Pass;
        next.TailCall(ctx, 0);
        return p.Has<Ethhdr>(0) ? XdpAction.Drop : XdpAction.Pass; // error NBPF1006
    }
}
