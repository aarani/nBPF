using System.Runtime.CompilerServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Names that would mean two things (NBPF3009). The rule has no statement to point at, so each test reads one object alone.</summary>
[BpfObject]
public static partial class OverloadedPrograms
{
    [Xdp]
    public static XdpAction Run(XdpContext ctx) => XdpAction.Pass;

    [Tc]
    public static TcAction Run(SkBuffContext ctx) => TcAction.Ok;
}

[BpfObject]
public static partial class TwoAttributes
{
    [Xdp, Tc]
    public static XdpAction Run(XdpContext ctx) => XdpAction.Pass;
}

[BpfObject]
public static partial class ProgramNamedAsKfunc
{
    [Xdp]
    public static XdpAction bpf_rcu_read_lock(XdpContext ctx)
    {
        Kfuncs.BpfRcuReadLock();
        Kfuncs.BpfRcuReadUnlock();
        return XdpAction.Pass;
    }
}

/// <summary>Clean: programs that differ only by case, and callees that would have one symbol name and get one each.</summary>
[BpfObject]
public static partial class SharedNames
{
    static ulong SharedNames_Add;

    [Xdp]
    public static XdpAction Run(XdpContext ctx)
    {
        SharedNames_Add += Add(Bpf.GetSmpProcessorId()) + Add(Bpf.KtimeGetNs()) + Nested.SharedNames.Add(1);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction run(XdpContext ctx) => XdpAction.Pass;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static ulong Add(uint value) => value + SharedNames_Add;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static ulong Add(ulong value) => value * 3 + SharedNames_Add;

    public static class Nested
    {
        public static class SharedNames
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static ulong Add(int value) => (ulong)value + 7;
        }
    }
}
/// <summary>A program of a [StructOps] class is named after the class and the method, and that name is a kernel function's too.</summary>
[BpfObject(License = "GPL")]
public static partial class StructOpsProgramNamedAsKfunc
{
    [StructOps("tcp_congestion_ops")]
    public static class tcp_reno
    {
        public const string Name = "nbpf_clash";

        [StructOpsMember]
        public static uint ssthresh(KPtr<Vmlinux.Sock> sk) => Kfuncs.TcpRenoSsthresh(sk);
    }
}
