using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A size given to a helper that is more than the structure holds. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class HelperSizes
{
    static long sink;

    [Tc]
    public static TcAction BeyondTheKey(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        sink = Bpf.SkbSetTunnelKey(skb, in key, 45, default); // error NBPF2006
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction ANegativeSize(SkBuffContext skb)
    {
        BpfRedirNeigh hop = default;
        sink = Bpf.RedirectNeigh(1, in hop, -1, default); // error NBPF2006
        return TcAction.Ok;
    }
}
