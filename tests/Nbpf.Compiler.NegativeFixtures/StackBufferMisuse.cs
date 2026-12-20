using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A buffer the checksum helper cannot take. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class StackBufferMisuse
{
    static long sink;

    public struct Odd
    {
        public byte A;
        public byte B;
        public byte C;
    }

    [Xdp]
    public static XdpAction NotWholeWords(XdpContext ctx)
    {
        Odd odd = default;
        sink = Bpf.CsumDiff(in odd, 0); // error NBPF2006
        return XdpAction.Pass;
    }
}
