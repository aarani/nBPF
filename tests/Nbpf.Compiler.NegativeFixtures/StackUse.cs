using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

[StructLayout(LayoutKind.Sequential, Size = 600)]
public struct BigScratch
{
    public byte First;
}

[StructLayout(LayoutKind.Sequential, Size = 300)]
public struct HalfScratch
{
    public byte First;
}

/// <summary>
/// Stack accounting (NBPF2009). The reported line is the first statement of the program.
/// A program that fits is a control.
/// </summary>
[BpfObject]
public static partial class StackUse
{
    static void Touch(ref BigScratch scratch) => scratch.First = 1;

    static void TouchHalf(ref HalfScratch scratch) => scratch.First = 1;

    [Xdp]
    public static XdpAction OneBigLocal(XdpContext ctx)
    {
        BigScratch big = default; // error NBPF2009
        Touch(ref big);
        return XdpAction.Pass;
    }

    static int Inner()
    {
        HalfScratch inner = default;
        TouchHalf(ref inner);
        return inner.First;
    }

    [Xdp]
    public static XdpAction ChainAddsUp(XdpContext ctx)
    {
        HalfScratch outer = default; // error NBPF2009
        TouchHalf(ref outer);
        return Inner() > 0 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Fits(XdpContext ctx)
    {
        HalfScratch half = default;
        TouchHalf(ref half);
        return XdpAction.Pass;
    }
}
