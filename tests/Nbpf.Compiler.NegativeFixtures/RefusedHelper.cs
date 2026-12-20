using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// A program the compiler accepts and the kernel refuses: bpf_redirect_peer is for tc programs, and no XDP program may
/// call it. At the default target (5.15) nothing measured says so yet, so only the verifier does (M12). The marker
/// <c>verifier</c> is the line the translated error must point to.
/// </summary>
[BpfObject]
public static partial class RefusedHelper
{
    static ulong sink;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        sink = (ulong)Bpf.RedirectPeer(1, 0); // verifier NBPF7002
        return XdpAction.Pass;
    }
}
