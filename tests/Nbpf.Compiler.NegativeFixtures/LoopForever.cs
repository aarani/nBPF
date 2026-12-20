using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Ends only when a packet byte is zero.</summary>
[BpfObject]
public static partial class LoopForever
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> total;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        var slot = total.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;
        ulong sum = 0;
        uint i = 0;
        while (true) // error NBPF6001
        {
            if (!ctx.Packet.TryRead(14 + (int)(i & 31), out byte b) || b == 0) break;
            sum += b;
            i++;
        }

        slot.Value = sum;
        return XdpAction.Drop;
    }
}
