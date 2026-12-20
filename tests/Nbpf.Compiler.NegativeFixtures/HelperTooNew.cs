using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A helper newer than the compiler's default target, Linux 5.15. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class HelperTooNew
{
    static ulong sink;

    [Xdp]
    public static XdpAction Fine(XdpContext ctx)
    {
        sink = Bpf.KtimeGetCoarseNs(); // 5.11
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction NeedsSixOne(XdpContext ctx)
    {
        sink = Bpf.KtimeGetTaiNs(); // error NBPF5001
        return XdpAction.Pass;
    }
}
