using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Helpers an XDP program may not call. Compiled for Linux 6.8, one of the kernels whose helper availability
/// was measured (eng/helper-probes). Markers work as in <see cref="Restrictions"/>.
/// </summary>
[BpfObject]
public static partial class HelperUse
{
    static ulong sink;

    [Xdp]
    public static XdpAction Allowed(XdpContext ctx)
    {
        sink = Bpf.KtimeGetNs() + Bpf.GetPrandomU32();
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction RefusedOnEveryKernelMeasured(XdpContext ctx)
    {
        sink = (ulong)Bpf.RedirectPeer(1, 0); // error NBPF5002
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction RefusedOn68AndAllowedOn618(XdpContext ctx)
    {
        sink = Bpf.GetCurrentPidTgid(); // error NBPF5003
        return XdpAction.Pass;
    }

    private static ulong Identify() => Bpf.GetCurrentUidGid(); // error NBPF5003

    [Xdp]
    public static XdpAction ThroughACallee(XdpContext ctx)
    {
        sink = Identify();
        return XdpAction.Pass;
    }
}
