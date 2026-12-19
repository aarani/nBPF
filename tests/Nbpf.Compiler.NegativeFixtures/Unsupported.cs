using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Constructs that are fine C# and have no BPF meaning. Markers work as in <see cref="NullChecks"/>.</summary>
[BpfObject]
public static partial class Unsupported
{
    [Xdp]
    public static XdpAction Allocates(XdpContext ctx)
    {
        var o = new object(); // error NBPF2001
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction UsesFloat(XdpContext ctx)
    {
        double d = 1.5; // error NBPF2001
        return d > 1 ? XdpAction.Drop : XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction CallsTheFramework(XdpContext ctx)
    {
        Console.WriteLine("hello"); // error NBPF2001
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Throws(XdpContext ctx)
    {
        if (ctx.Packet.TryRead(out EthHdr eth)) return XdpAction.Pass;
        throw new InvalidOperationException(); // error NBPF2001
    }

    [Xdp]
    public static XdpAction HasTryCatch(XdpContext ctx)
    {
        try
        {
            return XdpAction.Pass; // error NBPF2001 (reported at the first statement inside the try)
        }
        finally
        {
            Bpf.GetCurrentPidTgid();
        }
    }

    [Xdp]
    public static XdpAction CopiesAStructByValue(XdpContext ctx)
    {
        if (!ctx.Packet.TryRead(out EthHdr eth)) return XdpAction.Pass;
        var copy = eth; // error NBPF2003
        return copy.Proto == EtherType.IPv4 ? XdpAction.Drop : XdpAction.Pass;
    }
}
