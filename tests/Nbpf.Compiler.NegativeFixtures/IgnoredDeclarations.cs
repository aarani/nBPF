using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A key and a value the runtime may lay out in another order than the program does. They have no statement to point at, so the test checks each message.</summary>
[BpfObject]
public static partial class AutoLayoutMaps
{
    [StructLayout(LayoutKind.Auto)]
    public struct Shuffled
    {
        public byte Tag;
        public ulong Value;
    }

    public struct Holds
    {
        public Shuffled Inner; // one level down is no better
    }

    [MaxEntries(4)] static HashMap<Shuffled, ulong> byKey;
    [MaxEntries(4)] static ArrayMap<uint, Holds> byValue;

    [Xdp]
    public static XdpAction Fine(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>The same struct in a program's own memory. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class AutoLayoutUse
{
    [Xdp]
    public static XdpAction Local(XdpContext ctx)
    {
        AutoLayoutMaps.Shuffled key = default; key.Value = ctx.IngressIfindex; return key.Value == 0 ? XdpAction.Pass : XdpAction.Drop; // error NBPF2006
    }

    [Syscall]
    public static int FromTheHost(ref AutoLayoutMaps.Shuffled context) => 0; // error NBPF2006
}

/// <summary>[ThreadStatic] would give each thread a value of its own; BPF has no such thing.</summary>
[BpfObject]
public static partial class ThreadStaticFields
{
    [System.ThreadStatic] static ulong counter;
    [System.ThreadStatic, MaxEntries(1)] static ArrayMap<uint, ulong> map;

    [Xdp]
    public static XdpAction Fine(XdpContext ctx)
    {
        counter++;
        return XdpAction.Pass;
    }
}

/// <summary>A map's attributes where there is no map to have them, or a map of a kind that has no use for them.</summary>
[BpfObject]
public static partial class MisplacedMapAttributes
{
    [MaxEntries(16), MapFlags(MapCreateFlags.NoPrealloc)] static long flagged;
    [StackDepth(4), BloomHashes(2), InnerMaxEntries(4), InnerMapFlags(MapCreateFlags.NoPrealloc), ArenaAddress(0x10000)] static uint sized;
    [MaxEntries(4)] const int Limit = 4;
    [MaxEntries(1), ArenaGlobal] [Ksym] static PercpuPtr<ulong> counter;

    [MaxEntries(4), StackDepth(4)] static HashMap<uint, ulong> deep;
    [MaxEntries(4), BloomHashes(2)] static ArrayMap<uint, ulong> bloomed;
    [MaxEntries(4), InnerMaxEntries(2)] static HashMap<uint, uint> outer;
    [MaxEntries(4), InnerMapFlags(MapCreateFlags.NoPrealloc)] static ArrayMap<uint, uint> inner;
    [MaxEntries(4), ArenaAddress(0x10000)] static ArrayMap<uint, uint> placed;
    [MaxEntries(4), ArenaGlobal] static ArrayMap<uint, uint> arenaMap;
    [MaxEntries(4), InnerMaxEntries(2), BloomHashes(2)] static ArrayOfMaps<ArrayMap<uint, ulong>> arrays;

    [Xdp]
    public static XdpAction Fine(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>The attributes each kind of map does have are taken, the inner maps' on a map of maps among them.</summary>
[BpfObject]
public static partial class UsedMapAttributes
{
    [MaxEntries(4), StackDepth(4)] static StackTraceMap stacks;
    [MaxEntries(4), BloomHashes(2)] static BloomFilter<uint> seen;
    [MaxEntries(4), InnerMaxEntries(2), StackDepth(4)] static ArrayOfMaps<StackTraceMap> stacksByTenant;
    [MaxEntries(4), InnerMaxEntries(8), BloomHashes(2), InnerMapFlags(MapCreateFlags.ZeroSeed)] static ArrayOfMaps<BloomFilter<uint>> filters;
    [MaxEntries(1), ArenaAddress(0x10000000)] static Arena arena;

    [Xdp]
    public static XdpAction Fine(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>What a local function captures is a struct C# declares LayoutKind.Auto. Only this program sees it, so it is accepted.</summary>
[BpfObject]
public static partial class CapturedLocals
{
    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        uint seen = 0;
        See();
        See();
        return seen == 2 ? XdpAction.Pass : XdpAction.Drop;

        void See() => seen++;
    }
}
