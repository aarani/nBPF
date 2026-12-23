namespace Nbpf.Kernel;

// The program types that run on sockets, cgroups, tunnels and netfilter. Their contexts are in Contexts.g.cs and what they return in KernelConstants.g.cs.

/// <summary>Which packets of a cgroup's sockets a <see cref="CgroupSkbAttribute"/> program sees.</summary>
public enum CgroupSkbHook
{
    Ingress,
    Egress,
}

/// <summary>
/// A program on the packets a cgroup's sockets receive or send (sections <c>cgroup_skb/ingress</c> and <c>cgroup_skb/egress</c>, Linux 4.10).
/// Signature: <c>int Name(SkBuffContext ctx)</c>, returning 1 to let the packet through or 0 to drop it; an egress program may add 2 to report congestion (Linux 5.1).
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_CGROUP_SKB/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class CgroupSkbAttribute(CgroupSkbHook hook) : Attribute
{
    public CgroupSkbHook Hook { get; } = hook;
}

/// <summary>When a <see cref="CgroupSockAttribute"/> program runs.</summary>
public enum CgroupSockHook
{
    /// <summary>A socket is created (<c>cgroup/sock_create</c>).</summary>
    Create,

    /// <summary>A socket is released (<c>cgroup/sock_release</c>, Linux 5.9).</summary>
    Release,

    /// <summary>An IPv4 socket has been bound (<c>cgroup/post_bind4</c>).</summary>
    PostBind4,

    /// <summary>An IPv6 socket has been bound (<c>cgroup/post_bind6</c>).</summary>
    PostBind6,
}

/// <summary>A program on the sockets of a cgroup. Signature: <c>int Name(SockContext ctx)</c>, returning 1 to allow or 0 to refuse with <c>EPERM</c>.</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_CGROUP_SOCK/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class CgroupSockAttribute(CgroupSockHook hook) : Attribute
{
    public CgroupSockHook Hook { get; } = hook;
}

/// <summary>The socket call a <see cref="CgroupSockAddrAttribute"/> program runs in (the section is <c>cgroup/</c> and the name: <c>cgroup/connect4</c>, <c>cgroup/sendmsg_unix</c>).</summary>
public enum CgroupSockAddrHook
{
    Bind4,
    Bind6,
    Connect4,
    Connect6,
    ConnectUnix,
    SendMsg4,
    SendMsg6,
    SendMsgUnix,
    RecvMsg4,
    RecvMsg6,
    RecvMsgUnix,
    GetPeerName4,
    GetPeerName6,
    GetPeerNameUnix,
    GetSockName4,
    GetSockName6,
    GetSockNameUnix,
}

/// <summary>
/// A program on the address of a socket call of a cgroup's processes, which it may rewrite. Signature: <c>int Name(SockAddrContext ctx)</c>, returning 1 to allow or 0 to
/// refuse with <c>EPERM</c>. A <c>bind</c> program may add 2 to let the process take a privileged port (Linux 5.12); <c>recvmsg</c>, <c>getpeername</c> and <c>getsockname</c> programs return 1.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_CGROUP_SOCK_ADDR/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class CgroupSockAddrAttribute(CgroupSockAddrHook hook) : Attribute
{
    public CgroupSockAddrHook Hook { get; } = hook;
}

/// <summary>
/// Decides which device nodes a cgroup's processes may open or create (section <c>cgroup/dev</c>, Linux 4.15). Signature: <c>int Name(CgroupDevContext ctx)</c>,
/// returning 1 to allow or 0 to refuse.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_CGROUP_DEVICE/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class CgroupDeviceAttribute : Attribute;

/// <summary>
/// Decides which reads and writes of <c>/proc/sys</c> a cgroup's processes may make (section <c>cgroup/sysctl</c>, Linux 5.2). Signature: <c>int Name(SysctlContext ctx)</c>,
/// returning 1 to allow or 0 to refuse.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_CGROUP_SYSCTL/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class CgroupSysctlAttribute : Attribute;

/// <summary>Which socket option call a <see cref="CgroupSockoptAttribute"/> program runs in.</summary>
public enum CgroupSockoptHook
{
    /// <summary><c>getsockopt</c> (<c>cgroup/getsockopt</c>), after the kernel has answered.</summary>
    Get,

    /// <summary><c>setsockopt</c> (<c>cgroup/setsockopt</c>), before the kernel sees the option.</summary>
    Set,
}

/// <summary>A program on the socket options of a cgroup's processes (Linux 5.3). Signature: <c>int Name(SockoptContext ctx)</c>, returning 1 to allow or 0 to refuse.</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_CGROUP_SOCKOPT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class CgroupSockoptAttribute(CgroupSockoptHook hook) : Attribute
{
    public CgroupSockoptHook Hook { get; } = hook;
}

/// <summary>
/// A program the TCP stack calls at the events of a connection of a cgroup's sockets (section <c>sockops</c>, Linux 4.13). Signature: <c>int Name(SockOpsContext ctx)</c>,
/// returning 0 or 1; a value the kernel asked for goes in <c>ctx.Reply</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SOCK_OPS/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SockOpsAttribute : Attribute;

/// <summary>A verdict on each message sent on the sockets of a sockmap or sockhash (section <c>sk_msg</c>, Linux 4.17). Signature: <c>SkAction Name(SkMsgContext ctx)</c>.</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SK_MSG/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SkMsgAttribute : Attribute;

/// <summary>What a <see cref="SkSkbAttribute"/> program does with what the sockets of a sockmap receive.</summary>
public enum SkSkbHook
{
    /// <summary>Says how long the next message is (<c>sk_skb/stream_parser</c>).</summary>
    StreamParser,

    /// <summary>Decides where each parsed message goes (<c>sk_skb/stream_verdict</c>).</summary>
    StreamVerdict,

    /// <summary>Decides where each received packet goes, with no parser (<c>sk_skb/verdict</c>, Linux 5.13).</summary>
    Verdict,
}

/// <summary>
/// A program on what the sockets of a sockmap or sockhash receive (Linux 4.14). Signature: <c>int Name(SkBuffContext ctx)</c> for a stream parser, which returns the
/// length of the message, and <c>SkAction Name(SkBuffContext ctx)</c> for a verdict.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SK_SKB/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SkSkbAttribute(SkSkbHook hook) : Attribute
{
    public SkSkbHook Hook { get; } = hook;
}

/// <summary>
/// Chooses the socket of a <c>SO_REUSEPORT</c> group that takes a connection or a datagram (section <c>sk_reuseport</c>, Linux 4.19).
/// Signature: <c>SkAction Name(SkReuseportContext ctx)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SK_REUSEPORT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SkReuseportAttribute : Attribute
{
    /// <summary>The program also moves the connections of a socket that closes to another of the group (<c>sk_reuseport/migrate</c>, Linux 5.14).</summary>
    public bool Migrate { get; init; }
}

/// <summary>
/// Chooses the listening socket for a new connection or datagram of a network namespace (section <c>sk_lookup</c>, Linux 5.9).
/// Signature: <c>SkAction Name(SkLookupContext ctx)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SK_LOOKUP/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SkLookupAttribute : Attribute;

/// <summary>
/// Dissects the headers of a packet into <c>ctx.FlowKeys</c>, in place of the kernel's own dissector (section <c>flow_dissector</c>, Linux 4.20).
/// Signature: <c>BpfRetCode Name(SkBuffContext ctx)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_FLOW_DISSECTOR/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FlowDissectorAttribute : Attribute;

/// <summary>
/// A filter on a socket (section <c>socket</c>). Signature: <c>int Name(SkBuffContext ctx)</c>, returning how many bytes of the packet the socket keeps, 0 to drop it.
/// The kernel does not let it read <c>ctx.Data</c>: it reads the packet with <c>Bpf.SkbLoadBytes</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_SOCKET_FILTER/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SocketFilterAttribute : Attribute;

/// <summary>Where on a route a <see cref="LwtAttribute"/> program runs.</summary>
public enum LwtHook
{
    /// <summary><c>lwt_in</c>: on packets the route delivers.</summary>
    In,

    /// <summary><c>lwt_out</c>: on packets the route sends.</summary>
    Out,

    /// <summary><c>lwt_xmit</c>: before a packet is transmitted, where it may add headers and redirect.</summary>
    Xmit,

    /// <summary><c>lwt_seg6local</c>: an SRv6 <c>End.BPF</c> action (Linux 4.18).</summary>
    Seg6Local,
}

/// <summary>A lightweight tunnel program, attached to a route (Linux 4.10). Signature: <c>BpfRetCode Name(SkBuffContext ctx)</c>.</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_LWT_XMIT/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class LwtAttribute(LwtHook hook) : Attribute
{
    public LwtHook Hook { get; } = hook;
}

/// <summary>A decoder of infrared samples, attached to a <c>/dev/lirc</c> device (section <c>lirc_mode2</c>, Linux 4.18). Signature: <c>int Name(LircContext ctx)</c>.</summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_LIRC_MODE2/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class LircMode2Attribute : Attribute;

/// <summary>The context of a <c>lirc_mode2</c> program: one sample.</summary>
public readonly ref struct LircContext
{
    /// <summary>The sample: <see cref="LircMode2.Mask"/> takes its kind, and the other bits are its length in microseconds, or the carrier's frequency.</summary>
    [ContextField(0, 4, 4, 18)]
    public uint Sample => throw KernelOnly.Exception();
}

/// <summary>
/// A program on a netfilter hook (section <c>netfilter</c>, Linux 6.4), which the host attaches to a protocol family and hook. Signature:
/// <c>NfVerdict Name(KPtr&lt;Vmlinux.NfHookState&gt; state, KPtr&lt;Vmlinux.SkBuff&gt; skb)</c>.
/// </summary>
/// <seealso href="https://docs.ebpf.io/linux/program-type/BPF_PROG_TYPE_NETFILTER/"/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class NetfilterAttribute : Attribute;
