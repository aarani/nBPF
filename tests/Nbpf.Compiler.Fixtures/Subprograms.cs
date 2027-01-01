using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Values held across BPF-to-BPF calls: the compiler keeps them in R6 to R9, which the kernel must preserve
/// for the caller. The map value pointer is one of them, so the verifier also has to carry a pointer's
/// type through the calls.
/// </summary>
[BpfObject]
public static partial class Subprograms
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> result;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static uint Mix(uint a, uint b) => (a * 31) ^ (b + 7);

    [Xdp]
    public static XdpAction KeepsValuesAcrossCalls(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(0, out OddFields o)) return XdpAction.Pass;
        var slot = result.Lookup(0);
        if (slot.IsNull) return XdpAction.Aborted;

        uint x = o.C, y = o.B, z = o.A;
        var m1 = Mix(x, y);
        var m2 = Mix(m1, z);
        var m3 = Again(m2, x);

        slot.Value = (((ulong)m1 << 32) | m2) ^ ((ulong)m3 * 7 + y + z);
        return XdpAction.Drop;

        // A local function: C'#s name for it (<KeepsValuesAcrossCalls>g__Again|1_0) is no name a kernel takes in BTF.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static uint Again(uint a, uint b) => Mix(a, b);
    }
}
