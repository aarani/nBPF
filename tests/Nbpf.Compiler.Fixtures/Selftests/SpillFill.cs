using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// <c>verifier_spill_fill.c</c>, at Linux v6.12: <c>scalar_offset_to_skb_data_2</c> ("Spill and refill a umax=40 bounded scalar. Offset to skb-&gt;data") and
/// <c>check_valid_spill_fill</c>. The selftests are assembly; here the same facts have to survive the compiler's own spills, which more values alive across
/// helper calls than there are registers for force: a scalar the verifier knows to be at most 40 keeps that bound through the stack and can then index the
/// packet, and the context pointer comes back from the stack still the context.
/// </summary>
[BpfObject(License = "GPL")]
public static unsafe partial class SelftestSpillFill
{
    [Tc]
    public static int BoundedScalarKeptAcrossCalls(SkBuffContext skb)
    {
        var bounded = Bpf.GetPrandomU32() & 40;
        var a = Bpf.GetPrandomU32();
        var b = Bpf.GetPrandomU32();
        var c = Bpf.GetPrandomU32();
        var d = Bpf.GetPrandomU32();
        var e = Bpf.GetPrandomU32();
        var f = Bpf.GetPrandomU32();
        var sum = a ^ b ^ c ^ d ^ e ^ f;

        var data = skb.Data;
        var p = data + bounded;
        if (p + 1 > skb.DataEnd)
            return (int)skb.Len; // the context, after all the calls
        return (int)(*p + (sum & 0) + skb.Len);
    }
}
