using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A GPL-only helper called from a program whose license is not GPL: the compiler does not look at licenses, the verifier does.</summary>
[BpfObject(License = "Proprietary")]
public static partial class RefusedLicense
{
    static ulong sink;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        sink = Bpf.GetCurrentTask(); // verifier NBPF7004
        return XdpAction.Pass;
    }
}
