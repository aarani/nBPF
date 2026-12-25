using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>A context is a variable of the compiler's own, which a field cannot hold: a member of one asked for through a field read the field's memory. Markers work as in <see cref="Restrictions"/>.</summary>
[BpfObject]
public static partial class WrapperFields
{
    public ref struct SockOpsHolder
    {
        public SockOpsContext Context;
    }

    public ref struct ProbeHolder
    {
        public KprobeContext Context;
    }

    [SockOps]
    public static int Member(SockOpsContext ctx)
    {
        SockOpsHolder holder = default;
        return (int)holder.Context.Op; // error NBPF2006
    }

    [Kprobe("vfs_read")]
    public static int Argument(KprobeContext ctx)
    {
        ProbeHolder holder = default;
        return holder.Context.Arg1 == 0 ? 1 : 2; // error NBPF2006
    }
}
