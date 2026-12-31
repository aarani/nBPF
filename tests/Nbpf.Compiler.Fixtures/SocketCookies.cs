using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>
/// <c>bpf_get_socket_cookie</c> in the forms the header documents beside the packet program's: of a <c>sockops</c> program's connection, of a socket address
/// program's socket, and of a kernel <c>struct sock</c> in a tracing program (Linux 5.12). Slot 0 of <c>cookies</c> is the last one seen.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class SocketCookies
{
    [MaxEntries(1)] static ArrayMap<uint, ulong> cookies;

    private static void Keep(ulong cookie)
    {
        var slot = cookies.Lookup(0);
        if (!slot.IsNull)
            slot.Value = cookie;
    }

    [SockOps]
    public static int Operation(SockOpsContext ctx)
    {
        Keep(Bpf.GetSocketCookie(ctx));
        return 1;
    }

    [CgroupSockAddr(CgroupSockAddrHook.Connect4)]
    public static int Connect(SockAddrContext ctx)
    {
        Keep(Bpf.GetSocketCookie(ctx));
        return 1;
    }

    [Fentry("tcp_close")]
    public static int Close(FentryContext ctx, KPtr<Vmlinux.Sock> sk)
    {
        Keep(Bpf.GetSocketCookie(sk));
        return 0;
    }
}
