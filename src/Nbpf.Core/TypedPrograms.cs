using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A loaded program as the kind it is, with the ways of attaching that kind has and no others: <see cref="XdpProgram"/> attaches to an interface, <see cref="TracepointProgram"/> to the
/// tracepoint its section names, and so on, so attaching a program the wrong way is a compile error and not a run-time one. Each wraps a <see cref="BpfProgram"/> (its <c>Program</c>), which is what
/// everything else (<c>TestRun</c>, the handle) is reached through, and converts to it implicitly; none owns it (the object that loaded it does). A generated skeleton has its programs as these.
/// </summary>
internal static class TypedProgram
{
    /// <summary>The program, if it is one of <paramref name="types"/>; otherwise the exception that says what it is.</summary>
    internal static BpfProgram Expect(BpfProgram program, string kind, params BpfProgType[] types)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (Array.IndexOf(types, program.Type) < 0)
            throw new ArgumentException($"This program's type is {program.Type}, so it is not {kind} program.", nameof(program));
        return program;
    }
}

/// <summary>An XDP program (section <c>xdp</c>): attached to a network interface.</summary>
public sealed class XdpProgram
{
    public BpfProgram Program { get; }

    public XdpProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "an XDP", BpfProgType.Xdp);

    /// <summary>Attaches to the named interface (<c>"eth0"</c>, <c>"lo"</c>); dispose the result to detach. See <see cref="BpfProgram.AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.</summary>
    public XdpAttachment Attach(string interfaceName, XdpAttachMode mode = XdpAttachMode.Default, XdpAttachMechanism mechanism = XdpAttachMechanism.Auto)
        => Program.AttachXdp(interfaceName, mode, mechanism);

    /// <summary>Attaches to the interface with the given index.</summary>
    public XdpAttachment Attach(int interfaceIndex, XdpAttachMode mode = XdpAttachMode.Default, XdpAttachMechanism mechanism = XdpAttachMechanism.Auto)
        => Program.AttachXdp(interfaceIndex, mode, mechanism);

    /// <summary>Runs the program on a packet without attaching it (<c>BPF_PROG_TEST_RUN</c>) and returns the XDP action.</summary>
    public uint TestRun(ReadOnlySpan<byte> packet, uint repeat = 1) => Program.TestRun(packet, repeat);

    public static implicit operator BpfProgram(XdpProgram program) => program.Program;
}

/// <summary>A traffic control classifier (section <c>tc</c>, <c>tc/ingress</c>, <c>tcx/egress</c>, <c>classifier</c>): attached to the ingress or egress of an interface.</summary>
public sealed class TcProgram
{
    public BpfProgram Program { get; }

    public TcProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a tc", BpfProgType.SchedCls);

    /// <summary>Attaches to the interface at the direction the program's section names (<c>tc/ingress</c>); a section that names none (<c>tc</c>) is an <see cref="InvalidOperationException"/>, and takes the overload with a direction.</summary>
    public TcAttachment Attach(string interfaceName, TcAttachMechanism mechanism = TcAttachMechanism.Auto, BpfAttachOrder? order = null)
        => Program.AttachTc(interfaceName, mechanism, order);

    /// <summary>Attaches to the interface's ingress or egress.</summary>
    public TcAttachment Attach(string interfaceName, TcAttachType attachType, TcAttachMechanism mechanism = TcAttachMechanism.Auto, BpfAttachOrder? order = null)
        => Program.AttachTc(interfaceName, attachType, mechanism, order);

    /// <summary>Runs the program on a packet without attaching it (<c>BPF_PROG_TEST_RUN</c>) and returns the verdict.</summary>
    public uint TestRun(ReadOnlySpan<byte> packet, uint repeat = 1) => Program.TestRun(packet, repeat);

    public static implicit operator BpfProgram(TcProgram program) => program.Program;
}

/// <summary>A program for a netkit device (section <c>netkit/primary</c>, <c>netkit/peer</c>; Linux 6.7): attached to one end of a pair.</summary>
public sealed class NetkitProgram
{
    public BpfProgram Program { get; }

    public NetkitProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a netkit", BpfProgType.SchedCls);

    /// <summary>Attaches to the end the program's section names, through the pair's primary device; dispose the result to detach.</summary>
    public NetkitAttachment Attach(string interfaceName, BpfAttachOrder? order = null) => Program.AttachNetkit(interfaceName, order);

    /// <summary>Attaches to one end of the pair whose primary device is <paramref name="interfaceName"/>.</summary>
    public NetkitAttachment Attach(string interfaceName, NetkitAttachType attachType, BpfAttachOrder? order = null)
        => Program.AttachNetkit(interfaceName, attachType, order);

    /// <summary>Runs the program on a packet without attaching it (<c>BPF_PROG_TEST_RUN</c>) and returns the verdict.</summary>
    public uint TestRun(ReadOnlySpan<byte> packet, uint repeat = 1) => Program.TestRun(packet, repeat);

    public static implicit operator BpfProgram(NetkitProgram program) => program.Program;
}

/// <summary>A tracepoint program (section <c>tracepoint/category/name</c>): attached to the tracepoint its section names, or to another.</summary>
public sealed class TracepointProgram
{
    public BpfProgram Program { get; }

    public TracepointProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a tracepoint", BpfProgType.Tracepoint);

    /// <summary>Attaches to the tracepoint the section names (<c>tracepoint/syscalls/sys_enter_execve</c>); dispose the result to detach.</summary>
    public TracepointAttachment Attach(PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto) => Program.AttachTracepoint(mechanism);

    /// <summary>Attaches to the tracepoint <c>category/name</c>.</summary>
    public TracepointAttachment Attach(string category, string name, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachTracepoint(category, name, mechanism);

    public static implicit operator BpfProgram(TracepointProgram program) => program.Program;
}

/// <summary>A kprobe or kretprobe program (section <c>kprobe/function</c>, <c>kretprobe/function</c>): attached to the kernel function its section names, or to another.</summary>
public sealed class KprobeProgram
{
    public BpfProgram Program { get; }

    public KprobeProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a kprobe", BpfProgType.Kprobe);

    /// <summary>Attaches as the section says (<c>kprobe/do_sys_openat2</c> its entry, <c>kretprobe/…</c> its return); dispose the result to detach.</summary>
    public KprobeAttachment Attach(PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto) => Program.AttachKprobe(mechanism);

    /// <summary>Attaches to the entry of <paramref name="function"/>, or <paramref name="offset"/> bytes into it.</summary>
    public KprobeAttachment Attach(string function, ulong offset = 0, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachKprobe(function, offset, mechanism);

    /// <summary>Attaches to the return of <paramref name="function"/>.</summary>
    public KprobeAttachment AttachReturn(string function, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachKretprobe(function, mechanism);

    public static implicit operator BpfProgram(KprobeProgram program) => program.Program;
}

/// <summary>A uprobe or uretprobe program (section <c>uprobe/binary:function</c>, <c>uretprobe/…</c>): attached to a function of an executable or library.</summary>
public sealed class UprobeProgram
{
    public BpfProgram Program { get; }

    public UprobeProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a uprobe", BpfProgType.Kprobe);

    /// <summary>Attaches as the section says (<c>uprobe/usr/lib/libc.so.6:malloc</c>); a section that names no binary and function is an <see cref="InvalidOperationException"/>.</summary>
    public UprobeAttachment Attach(PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto) => Program.AttachUprobe(mechanism);

    /// <summary>Attaches to <paramref name="function"/> in <paramref name="binaryPath"/>, <paramref name="offset"/> bytes in, in every process that maps it or only in <paramref name="processId"/>.</summary>
    public UprobeAttachment Attach(string binaryPath, string function, ulong offset = 0, int? processId = null, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachUprobe(binaryPath, function, offset, processId, mechanism);

    /// <summary>Attaches to the return of <paramref name="function"/> in <paramref name="binaryPath"/>.</summary>
    public UprobeAttachment AttachReturn(string binaryPath, string function, int? processId = null, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => Program.AttachUretprobe(binaryPath, function, processId, mechanism);

    public static implicit operator BpfProgram(UprobeProgram program) => program.Program;
}

/// <summary>
/// A kprobe program for many kernel functions (section <c>kprobe.multi/pattern</c>, <c>kretprobe.multi/pattern</c>): attached to all of them at once,
/// with a kprobe_multi link where the kernel has one.
/// </summary>
public sealed class KprobeMultiProgram
{
    public BpfProgram Program { get; }

    public KprobeMultiProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a kprobe", BpfProgType.Kprobe);

    /// <summary>Attaches as the section says. See <see cref="BpfProgram.AttachKprobeMulti(MultiProbeMechanism)"/>; dispose the result to detach.</summary>
    public KprobeMultiAttachment Attach(MultiProbeMechanism mechanism = MultiProbeMechanism.Auto) => Program.AttachKprobeMulti(mechanism);

    /// <summary>Attaches to the entry of every function that matches <paramref name="pattern"/>.</summary>
    public KprobeMultiAttachment Attach(string pattern, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto) => Program.AttachKprobeMulti(pattern, mechanism);

    /// <summary>Attaches to the entry of <paramref name="functions"/>, with a cookie for each where given.</summary>
    public KprobeMultiAttachment Attach(IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachKprobeMulti(functions, cookies, mechanism);

    /// <summary>Attaches to the return of every function that matches <paramref name="pattern"/>.</summary>
    public KprobeMultiAttachment AttachReturn(string pattern, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto) => Program.AttachKretprobeMulti(pattern, mechanism);

    /// <summary>Attaches to the returns of <paramref name="functions"/>.</summary>
    public KprobeMultiAttachment AttachReturn(IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachKretprobeMulti(functions, cookies, mechanism);

    public static implicit operator BpfProgram(KprobeMultiProgram program) => program.Program;
}

/// <summary>
/// A uprobe program for many functions of a binary (section <c>uprobe.multi/binary:pattern</c>, <c>uretprobe.multi/…</c>): attached to all of them at once,
/// with a uprobe_multi link where the kernel has one.
/// </summary>
public sealed class UprobeMultiProgram
{
    public BpfProgram Program { get; }

    public UprobeMultiProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a uprobe", BpfProgType.Kprobe);

    /// <summary>Attaches as the section says; a section that names no binary and functions is an <see cref="InvalidOperationException"/>.</summary>
    public UprobeMultiAttachment Attach(MultiProbeMechanism mechanism = MultiProbeMechanism.Auto) => Program.AttachUprobeMulti(mechanism);

    /// <summary>Attaches to every function of <paramref name="binaryPath"/> that matches <paramref name="pattern"/>, in every process that maps it or only in <paramref name="processId"/>.</summary>
    public UprobeMultiAttachment Attach(string binaryPath, string pattern, int? processId = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachUprobeMulti(binaryPath, pattern, processId, mechanism);

    /// <summary>Attaches to <paramref name="functions"/> of <paramref name="binaryPath"/>, with a cookie for each where given.</summary>
    public UprobeMultiAttachment Attach(
        string binaryPath, IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, int? processId = null,
        MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachUprobeMulti(binaryPath, functions, cookies, processId, mechanism);

    /// <summary>Attaches to the return of every function of <paramref name="binaryPath"/> that matches <paramref name="pattern"/>.</summary>
    public UprobeMultiAttachment AttachReturn(string binaryPath, string pattern, int? processId = null, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachUretprobeMulti(binaryPath, pattern, processId, mechanism);

    /// <summary>Attaches to the returns of <paramref name="functions"/> of <paramref name="binaryPath"/>.</summary>
    public UprobeMultiAttachment AttachReturn(
        string binaryPath, IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies = null, int? processId = null,
        MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachUretprobeMulti(binaryPath, functions, cookies, processId, mechanism);

    public static implicit operator BpfProgram(UprobeMultiProgram program) => program.Program;
}

/// <summary>A USDT program (section <c>usdt/binary:provider:name</c>): attached to every place a probe is compiled into an executable or library.</summary>
public sealed class UsdtProgram
{
    public BpfProgram Program { get; }

    public UsdtProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a USDT", BpfProgType.Kprobe);

    /// <summary>Attaches to the probe the section names; a section that names none (<c>usdt</c>) is an <see cref="InvalidOperationException"/>. It fires in every process or only in <paramref name="processId"/>; <paramref name="cookie"/> is the program's USDT cookie.</summary>
    public UsdtAttachment Attach(int? processId = null, ulong cookie = 0, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachUsdt(processId, cookie, mechanism);

    /// <summary>Attaches to <paramref name="provider"/>:<paramref name="name"/> of <paramref name="binaryPath"/>. See <see cref="BpfProgram.AttachUsdt(string, string, string, int?, ulong, MultiProbeMechanism)"/>.</summary>
    public UsdtAttachment Attach(
        string binaryPath, string provider, string name, int? processId = null, ulong cookie = 0, MultiProbeMechanism mechanism = MultiProbeMechanism.Auto)
        => Program.AttachUsdt(binaryPath, provider, name, processId, cookie, mechanism);

    public static implicit operator BpfProgram(UsdtProgram program) => program.Program;
}

/// <summary>A cgroup program (sections <c>cgroup_skb/ingress</c>, <c>cgroup/connect4</c>, <c>lsm_cgroup/socket_bind</c>, …): attached to a cgroup v2 directory, at the hook it was loaded for.</summary>
public sealed class CgroupProgram
{
    public BpfProgram Program { get; }

    public CgroupProgram(BpfProgram program)
    {
        Program = TypedProgram.Expect(
            program, "a cgroup", BpfProgType.CgroupSkb, BpfProgType.CgroupSock, BpfProgType.CgroupSockAddr, BpfProgType.CgroupDevice, BpfProgType.CgroupSysctl,
            BpfProgType.SockOps, BpfProgType.CgroupSockopt, BpfProgType.Lsm);
        if (program.Type == BpfProgType.Lsm && program.CgroupAttachType != CgroupAttachType.LsmCgroup)
            throw new ArgumentException("This LSM program is for the whole system, so it is an LsmProgram.", nameof(program));
    }

    /// <summary>Attaches to the cgroup directory at the hook the section names; it then runs for every process in that cgroup and below. Dispose the result to detach.</summary>
    public CgroupAttachment Attach(string cgroupPath, CgroupAttachMechanism mechanism = CgroupAttachMechanism.Auto) => Program.AttachCgroup(cgroupPath, mechanism);

    /// <summary>Attaches at <paramref name="attachType"/>, which must take this program's type.</summary>
    public CgroupAttachment Attach(string cgroupPath, CgroupAttachType attachType, CgroupAttachMechanism mechanism = CgroupAttachMechanism.Auto)
        => Program.AttachCgroup(cgroupPath, attachType, mechanism);

    public static implicit operator BpfProgram(CgroupProgram program) => program.Program;
}

/// <summary>An fentry, fexit, fmod_ret or tp_btf program (section <c>fentry/function</c>, <c>tp_btf/tracepoint</c>, …): attached to what it was loaded for.</summary>
public sealed class TracingProgram
{
    public BpfProgram Program { get; }

    public TracingProgram(BpfProgram program)
    {
        Program = TypedProgram.Expect(program, "an fentry or fexit", BpfProgType.Tracing);
        if (program.TracingTarget?.AttachType == TracingAttachType.Iterator)
            throw new ArgumentException("This tracing program is an iterator, so it is an IteratorProgram.", nameof(program));
    }

    /// <summary>Attaches to what the program was loaded for. The attachment is a file descriptor, so it ends when this process does; dispose it to end it sooner.</summary>
    public TracingAttachment Attach() => Program.AttachTracing();

    public static implicit operator BpfProgram(TracingProgram program) => program.Program;
}
