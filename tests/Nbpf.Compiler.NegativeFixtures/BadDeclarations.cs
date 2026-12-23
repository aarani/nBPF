using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Declaration problems (NBPF3xxx). These have no statement to point at, so the test checks
/// the set of codes rather than lines: 3001, 3002, 3003 and 3010 once each.
/// </summary>
[BpfObject]
public static partial class BadDeclarations
{
    static ArrayMap<uint, ulong> noSize;                // NBPF3001: no [MaxEntries]
    static double ratio;                                // NBPF3003: not a type global data can hold
    static readonly int stamp = Environment.TickCount;  // NBPF3002: not a constant
    static int Count { get; set; }                      // NBPF3010: a property, not a field

    [Xdp]
    public static XdpAction Fine(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>[PinByName] on a global that is not a map, which would pin nothing.</summary>
[BpfObject]
public static partial class BadPin
{
    [PinByName] static ulong counter;

    [Xdp]
    public static XdpAction Fine(XdpContext ctx)
    {
        counter++;
        return XdpAction.Pass;
    }
}
