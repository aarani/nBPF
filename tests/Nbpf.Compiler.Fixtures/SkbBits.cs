using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// A bit-field read, for the host tests: <c>sk_buff.pkt_type</c> is a 3-bit field that Ubuntu's 5.4 has as a direct member and its 6.8 has nested in an
/// anonymous union, so the byte offset, byte size and both shifts the loader computes are different questions on the two kernels, and clang's own object
/// (<c>core-kernels.bpf.o</c>) answers the same questions for the same field. The pointer is null, so on a real kernel the program reads nothing and
/// the tests that run it only show that the kernel accepts the object.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SkbBits
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Tracepoint("syscalls", "sys_enter_getpgid")]
    public static int Run(TracepointContext ctx)
    {
        KPtr<Vmlinux.SkBuff> skb = default;
        var slot = seen.Lookup(0);
        if (!slot.IsNull)
            slot.Value = PacketType(skb);
        return 0;
    }

    /// <summary>The field, in a function of its own so that the host tests can run just it over memory they control.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static uint PacketType(KPtr<Vmlinux.SkBuff> skb) => skb.PktType;
}
