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

    // Control: helpers newer than the default target kernel that take a string literal and several arguments, allowed on 6.8.
    [Fentry("bpf_fentry_test1")]
    public static int NewerFormatHelpers(FentryContext ctx)
    {
        Sixteen comm = default;
        Bpf.GetCurrentComm(ref comm);
        Bpf.TracePrintk("%d %d %d %d\n", 1, 2, 3, 4);
        sink = Bpf.Strncmp(in comm, "nbpf") == 0 ? 1UL : 0;
        return 0;
    }
}

/// <summary>A buffer of a thread name's size.</summary>
public struct Sixteen
{
    public ulong Low, High;
}
