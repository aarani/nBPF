using Nbpf.Kernel;

namespace Nbpf.Core.Tests.Programs;

/// <summary>A GPL-only helper in a program whose license is not GPL: the compiler does not look at licenses, the verifier does.</summary>
[BpfObject(License = "Proprietary")]
public static partial class RefusedLicense
{
    static ulong sink;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        sink = Bpf.GetCurrentTask(); // refused here
        return XdpAction.Pass;
    }
}
