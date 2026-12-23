using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>The socket a context holds may be null, and is checked as a map value is. Markers work as in <see cref="ContextIndexes"/>, in a file of their own.</summary>
[BpfObject]
public static partial class ContextSockets
{
    [Tc]
    public static TcAction Checked(SkBuffContext ctx)
    {
        var sk = ctx.Sk;
        if (sk.IsNull)
            return TcAction.Ok;
        return sk.Family == 2 ? TcAction.Ok : TcAction.Shot;
    }

    [Tc]
    public static TcAction Unchecked(SkBuffContext ctx)
    {
        var sk = ctx.Sk;
        return sk.Family == 2 ? TcAction.Ok : TcAction.Shot; // error NBPF1001
    }

    [Tc]
    public static TcAction UncheckedAddress(SkBuffContext ctx) => ctx.Sk.SrcIp6(0) == 0 ? TcAction.Ok : TcAction.Shot; // error NBPF1001
}
