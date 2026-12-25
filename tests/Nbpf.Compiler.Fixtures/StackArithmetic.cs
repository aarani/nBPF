using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Pointers into the stack moved backwards, which the verifier does not take as a subtraction. Each program answers with a byte it finds that way, so the
/// host can run the same method and compare; the first byte of the frame chooses how far back.
/// </summary>
[BpfObject]
public static unsafe partial class StackArithmetic
{
    private static int Back(XdpContext ctx) => ctx.Packet.TryRead(0, out byte b) ? b & 3 : 0;

    private static XdpAction Answer(uint found) => (XdpAction)(found % 4);

    [Xdp]
    public static XdpAction ByAConstant(XdpContext ctx)
    {
        ulong x = 0x0102030405060708;
        var p = (byte*)&x;
        return Answer((uint)(*(p + 6 - 4) + *(p + 8 - 7L)));
    }

    [Xdp]
    public static XdpAction ByAVariable(XdpContext ctx)
    {
        ulong x = 0x0102030405060708;
        var p = (byte*)&x;
        var back = Back(ctx);
        *(p + 7 - back) = 100;
        return Answer((uint)(*(p + 7 - back) + *(p + 4 - back) + p[7]));
    }

    [Xdp]
    public static XdpAction InElements(XdpContext ctx)
    {
        ulong x = 0x0102030405060708;
        var end = (ushort*)&x + 3;
        return Answer((uint)(*(end - 1) + *(end - Back(ctx))));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static byte Before(byte* end, int back) => *(end - back);

    [Xdp]
    public static XdpAction InACallee(XdpContext ctx)
    {
        ulong x = 0x0102030405060708;
        var end = (byte*)&x + 7;
        return Answer((uint)(Before(end, Back(ctx)) + Before(end, 2)));
    }
}
