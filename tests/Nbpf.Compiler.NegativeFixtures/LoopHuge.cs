using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A constant bound, but two million iterations is more than the verifier's budget of a million instructions.</summary>
[BpfObject]
public static partial class LoopHuge
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        for (uint i = 0; i < 2000000; i++) sum += i; // error NBPF6002
        slot.Value = sum;
        return XdpAction.Drop;
    }
}
