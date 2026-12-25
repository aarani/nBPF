using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Not part of any object. Its field has the name of a global of the object below.</summary>
public static class OtherState
{
    public static ulong counter;
}

/// <summary>A static constructor gives its own globals their first values, and a field of another class is not one of them. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class ForeignInitializer
{
    static ulong counter;

    static ForeignInitializer()
    {
        OtherState.counter = 7; // error NBPF3002
    }

    [Xdp]
    public static XdpAction Count(XdpContext ctx)
    {
        counter++;
        return XdpAction.Pass;
    }
}

/// <summary>A global with the name of the map Nbpf.Kernel adds to an object with USDT programs.</summary>
[BpfObject]
public static partial class UsdtMapNameClash
{
    static ulong __bpf_usdt_specs;

    [Usdt]
    public static int Probe(UsdtContext ctx)
    {
        __bpf_usdt_specs++;
        return 0;
    }
}
