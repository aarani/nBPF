using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// The arrays of a context take a constant index, which the verifier needs a fixed offset for. A line that ends in a marker comment naming a code (error, then the
/// NBPF number) must be reported with exactly that code; every other line must be clean.
/// </summary>
[BpfObject]
public static partial class ContextIndexes
{
    [Tc]
    public static TcAction Constant(SkBuffContext ctx)
    {
        const int Last = 4;
        ctx.SetCb(0, ctx.Cb(Last));
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction ReadAtAVariableIndex(SkBuffContext ctx)
    {
        var index = (int)(ctx.Len & 3);
        return ctx.Cb(index) == 0 ? TcAction.Ok : TcAction.Shot; // error NBPF2005
    }

    [Tc]
    public static TcAction WrittenAtAVariableIndex(SkBuffContext ctx)
    {
        var index = (int)(ctx.Len & 3);
        ctx.SetCb(index, 1); // error NBPF2005
        return TcAction.Ok;
    }

    [Tc]
    public static TcAction PastTheEnd(SkBuffContext ctx) => ctx.Cb(5) == 0 ? TcAction.Ok : TcAction.Shot; // error NBPF2005
}

/// <summary>
/// The IPv6 addresses of the context itself, which the kernel lets <c>cgroup_skb</c> and <c>sk_skb</c> programs read. The compiler has neither, so this traffic
/// control program, which the verifier refuses, is only compiled: what the accessors compile to is the same.
/// </summary>
[BpfObject]
public static partial class ContextAddresses
{
    [Tc]
    public static TcAction Reads(SkBuffContext ctx) =>
        ctx.RemoteIp6(0) == ctx.LocalIp6(0) && ctx.RemoteIp6(3) == ctx.LocalIp6(3) ? TcAction.Ok : TcAction.Shot;
}
