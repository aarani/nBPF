using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Nbpf.Compiler.NegativeFixtures;

// Programs that misuse bpf_sk_assign, for KernelSkAssignTests: each marks the line its diagnostic must point to, the compiler's own, or the kernel's ("verifier").

/// <summary>The socket is not released: the kernel holds a reference to what a lookup found until the program gives it back.</summary>
[BpfObject(License = "GPL")]
public static partial class SkAssignUnreleased
{
    [Tc]
    public static TcAction Run(SkBuffContext skb)
    {
        BpfSockTuple tuple = default;
        tuple.Ipv4.Daddr = 0x7F000001;
        tuple.Ipv4.Dport = 80;
        var sk = Bpf.SkcLookupTcp(skb, in tuple.Ipv4, ulong.MaxValue, 0); // verifier NBPF7007
        if (!sk.IsNull)
            Bpf.SkAssign(skb, sk, default);
        return TcAction.Ok;
    }
}

/// <summary>A lookup that found nothing gives no socket to assign: the helper takes none that may be null.</summary>
[BpfObject(License = "GPL")]
public static partial class SkAssignUnchecked
{
    [Tc]
    public static TcAction Run(SkBuffContext skb)
    {
        BpfSockTuple tuple = default;
        tuple.Ipv4.Daddr = 0x7F000001;
        tuple.Ipv4.Dport = 80;
        var sk = Bpf.SkcLookupTcp(skb, in tuple.Ipv4, ulong.MaxValue, 0);
        Bpf.SkAssign(skb, sk, default); // NBPF1001
        if (!sk.IsNull)
            Bpf.SkRelease(sk);
        return TcAction.Ok;
    }
}

/// <summary>
/// The sk_lookup form takes <c>default</c>, a null socket, but not one that only may be null: up to Linux 7.0 the verifier takes what a sockmap lookup
/// gave as a socket after the check alone.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SkLookupAssignUnchecked
{
    [MaxEntries(1)] static SockMap listeners;

    [SkLookup]
    public static SkAction Run(SkLookupContext ctx)
    {
        var sk = listeners.Lookup(0);
        Bpf.SkAssign(ctx, sk, default); // NBPF1001, sk_lookup
        if (!sk.IsNull)
            Bpf.SkRelease(sk);
        return SkAction.Pass;
    }
}

/// <summary>The context of a cgroup's packet hook is that of a tc program, and the helper is not for it.</summary>
[BpfObject(License = "GPL")]
public static partial class SkAssignFromCgroup
{
    [CgroupSkb(CgroupSkbHook.Ingress)]
    public static int Run(SkBuffContext skb)
    {
        var sk = skb.Sk;
        if (!sk.IsNull)
            Bpf.SkAssign(skb, sk, default); // verifier NBPF7002
        return 1;
    }
}
