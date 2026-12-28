using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>
/// Deletes from a socket map. From Linux 7.3 the verifier refuses them in XDP, tc, socket filter and flow dissector programs, and from 7.4 in iterators over
/// anything but a socket map: each marked line is warned about for a target older than its release and is an error from it. The rest may delete on every
/// kernel that lets them at all.
/// </summary>
[BpfObject]
public static partial class SocketMapDeletes
{
    [MaxEntries(4)] static SockMap socks;
    [MaxEntries(4)] static SockHash<ulong> named;

    [Xdp]
    public static XdpAction FromXdp(XdpContext ctx)
    {
        socks.Delete(0); // refused from 7.3: Xdp
        return XdpAction.Pass;
    }

    [Tc]
    public static TcAction FromTc(SkBuffContext ctx)
    {
        ulong name = 42;
        named.Delete(in name); // refused from 7.3: Tc
        Forget();
        return TcAction.Ok;
    }

    [SocketFilter]
    public static int FromSocketFilter(SkBuffContext ctx)
    {
        socks.Delete(1); // refused from 7.3: SocketFilter
        return 0;
    }

    [FlowDissector]
    public static BpfRetCode FromFlowDissector(SkBuffContext ctx)
    {
        ulong name = 43;
        named.Delete(in name); // refused from 7.3: FlowDissector
        return BpfRetCode.Ok;
    }

    /// <summary>A function a tc program and a sockops program share is told of once, for the program that may not.</summary>
    private static void Forget() => socks.Delete(2); // refused from 7.3: Tc

    [SockOps]
    public static int FromSockOps(SockOpsContext ctx)
    {
        socks.Delete(3);
        Forget();
        return 1;
    }

    [SkLookup]
    public static SkAction FromSkLookup(SkLookupContext ctx)
    {
        socks.Delete(3);
        return SkAction.Pass;
    }

    [Iterator("task")]
    public static int FromTaskIterator(IteratorContext ctx, KPtr<Vmlinux.TaskStruct> task)
    {
        socks.Delete(4); // refused from 7.4: Iterator
        return 0;
    }

    [Iterator("sockmap")]
    public static int FromSockMapIterator(IteratorContext ctx)
    {
        socks.Delete(5);
        return 0;
    }

    [SkReuseport]
    public static SkAction FromSkReuseport(SkReuseportContext ctx)
    {
        ulong name = 44;
        named.Delete(in name);
        return SkAction.Pass;
    }
}
