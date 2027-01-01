using Nbpf.Kernel;

namespace Nbpf.Core.Tests.Programs;

/// <summary>bpf_redirect_peer is for tc programs, and no XDP program may call it: the loader says the kernel lacks it (<c>BpfFeatureUnsupportedException</c>).</summary>
[BpfObject]
public static partial class RefusedHelper
{
    static ulong sink;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        sink = (ulong)Bpf.RedirectPeer(1, 0); // refused here
        return XdpAction.Pass;
    }
}
