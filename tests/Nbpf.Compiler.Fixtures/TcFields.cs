using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// Fields of a traffic control program's context, read as the kernel's own <c>struct __sk_buff</c> has them (the properties of
/// <c>SkBuffContext</c> are generated from the UAPI header). Each goes in its own slot of <c>seen</c>: 0 <c>Len</c>, 1 <c>Protocol</c>, 2 <c>Ifindex</c>.
/// </summary>
[BpfObject]
public static partial class TcFields
{
    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Reads(SkBuffContext ctx)
    {
        var len = seen.Lookup(0);
        var protocol = seen.Lookup(1);
        var ifindex = seen.Lookup(2);
        if (len.IsNull || protocol.IsNull || ifindex.IsNull)
            return TcAction.Ok;

        len.Value = ctx.Len;
        protocol.Value = ctx.Protocol;
        ifindex.Value = ctx.Ifindex;
        return TcAction.Ok;
    }
}
