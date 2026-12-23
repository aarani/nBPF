using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>Constants beside a global: a <c>const</c> is part of the code, not of the object's data.</summary>
[BpfObject]
public static partial class Constants
{
    const int Limit = 6400;
    const string Name = "constants";
    const XdpAction Verdict = XdpAction.Drop;

    static uint hits;

    [Xdp]
    public static XdpAction Check(XdpContext ctx)
    {
        hits += 1;
        return hits > Limit ? Verdict : XdpAction.Pass;
    }
}
