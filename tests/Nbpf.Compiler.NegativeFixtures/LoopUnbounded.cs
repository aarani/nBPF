using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Bounded only by a 32-bit value read from the packet: the verifier would walk four billion iterations.</summary>
[BpfObject]
public static partial class LoopUnbounded
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        if (!ctx.Packet.TryRead(0, out byte first)) return XdpAction.Pass;
        if (!ctx.Packet.TryRead(1, out uint wide)) return XdpAction.Pass;
        uint n = first;
        ulong sum = 0;
        for (uint i = 0; i < wide; i++) sum += i + n; // error NBPF6001
        slot.Value = sum;
        return XdpAction.Drop;
    }
}
