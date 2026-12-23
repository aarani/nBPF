using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// An XDP program for packets in several pieces (section <c>xdp.frags</c>): it records the whole length, the length of the first piece, and the
/// packet's last byte, which may be in any of them.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class XdpFragsLength
{
    static ulong Length;
    static ulong FirstLength;
    static byte Last;

    [Xdp(Frags = true)]
    public static unsafe XdpAction Measure(XdpContext ctx)
    {
        var length = Bpf.XdpGetBuffLen(ctx);
        Length = length;
        FirstLength = (ulong)ctx.DataEnd - (ulong)ctx.Data;

        byte last = 0;
        if (length > 0 && Bpf.XdpLoadBytes(ctx, (uint)length - 1, ref last) == 0)
            Last = last;
        return XdpAction.Pass;
    }
}
