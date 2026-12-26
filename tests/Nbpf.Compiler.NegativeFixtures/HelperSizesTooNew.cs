using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// A structure size that the default target kernel, older than the release that made the structure larger, does not take: a warning. Markers work as in
/// <see cref="Restrictions"/>, with <c>warning</c> for <c>error</c>.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class HelperSizesTooNew
{
    static long sink;

    [Tc]
    public static TcAction TheWholeKey(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        sink = Bpf.SkbSetTunnelKey(skb, in key, default); // warning NBPF5004
        sink = Bpf.SkbGetTunnelKey(skb, ref key, default); // warning NBPF5004
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction ASizeTooLarge(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        sink = Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux5_19, default); // warning NBPF5004
        sink = Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_6 + 1, default); // warning NBPF5004
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction ASizeTheKernelTakes(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        sink = Bpf.SkbSetTunnelKey(skb, in key, BpfTunnelKey.SizeFromLinux4_6, default);
        sink = Bpf.SkbGetTunnelKey(skb, ref key, BpfTunnelKey.SizeFromLinux4_3, default);
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction ASizeTheCompilerCannotSee(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        var size = skb.Len > 100 ? BpfTunnelKey.SizeFromLinux5_19 : BpfTunnelKey.SizeFromLinux4_6;
        sink = Bpf.SkbSetTunnelKey(skb, in key, size, default);
        return TcAction.Ok;
    }

    // Two programs reach this call, and it is reported once.
    [Tc]
    public static TcAction Shared(SkBuffContext skb) => Set(skb);

    [Tc]
    public static TcAction SharedAgain(SkBuffContext skb) => Set(skb);

    private static TcAction Set(SkBuffContext skb)
    {
        BpfTunnelKey key = default;
        sink = Bpf.SkbSetTunnelKey(skb, in key, default); // warning NBPF5004
        return TcAction.Ok;
    }
}
