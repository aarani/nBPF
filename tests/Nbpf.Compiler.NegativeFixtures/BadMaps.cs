using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Map declarations the kernel would refuse. They have no statement to point at, so the test checks each map's message.</summary>
[BpfObject]
public static partial class BadMapDeclarations
{
    static DevMap<uint> unsized;                                    // no [MaxEntries]
    [MaxEntries(4)] static DevMap<ushort> narrowDevices;            // a value is 4 or 8 bytes
    [MaxEntries(4)] static SkStorage<ulong> sizedStorage;           // storage has no size
    [MaxEntries(4)] [StackDepth(0)] static StackTraceMap noFrames;
    [MaxEntries(4)] [BloomHashes(20)] static BloomFilter<uint> manyHashes;
    [MaxEntries(4)] static ArrayOfMaps<ProgramArray> ofPrograms;
    [MaxEntries(4)] static ArrayOfMaps<ArrayMap<uint, ulong>> unsizedInner;
    [MaxEntries(4)] [ArenaAddress(100)] static Arena unaligned;
    [ArenaGlobal] static ulong homeless;                            // no arena

    [Xdp]
    public static XdpAction Fine(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>A map in a map of maps is used only after the null check, as a value is. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class MapOfMapsMisuse
{
    [MaxEntries(4)] [InnerMaxEntries(2)] static ArrayOfMaps<ArrayMap<uint, ulong>> arrays;

    [Xdp]
    public static XdpAction Unchecked(XdpContext ctx)
    {
        var count = arrays.Lookup(0).Map.Lookup(1); // error NBPF1001
        return count.IsNull ? XdpAction.Pass : XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Checked(XdpContext ctx)
    {
        var array = arrays.Lookup(0);
        if (array.IsNull)
            return XdpAction.Aborted;
        var count = array.Map.Lookup(1);
        return count.IsNull ? XdpAction.Pass : XdpAction.Drop;
    }
}
