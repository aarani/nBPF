using Nbpf.Core.Insns;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A loaded BPF program: from a hand-assembled instruction array
/// (<see cref="Load"/>) or from a compiled object (<see cref="ObjectFile.BpfObject"/>).
/// Tracepoint programs attach with <see cref="AttachTracepoint(PerfEventAttachMechanism)"/>,
/// kprobe programs with <see cref="AttachKprobe(PerfEventAttachMechanism)"/> or, on user-space
/// code, <see cref="AttachUprobe(PerfEventAttachMechanism)"/>,
/// cgroup programs with <see cref="AttachCgroup(string, CgroupAttachMechanism)"/>,
/// tc programs with <see cref="AttachTc(string, TcAttachMechanism, BpfAttachOrder)"/> or, on a netkit device, <see cref="AttachNetkit(string, BpfAttachOrder)"/>,
/// fentry, fexit, fmod_ret, tp_btf and LSM programs with <see cref="AttachTracing"/>,
/// freplace programs with <see cref="AttachFreplace()"/>,
/// raw tracepoint programs with <see cref="AttachRawTracepoint()"/>, iterators with <see cref="AttachIterator"/>,
/// perf_event programs with <see cref="AttachPerfEvent(PerfEventOptions, PerfEventAttachMechanism)"/> (syscall programs are not attached but run,
/// with <see cref="RunSyscall()"/>, and struct_ops programs are registered through <see cref="ObjectFile.BpfObject.StructOps"/>),
/// XDP programs with <see cref="AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.
/// </summary>
public sealed partial class BpfProgram : IDisposable
{
    public BpfProgHandle Handle { get; }
    public BpfProgType Type { get; }

    /// <summary>The ELF section the program came from (its <c>SEC()</c> name, e.g.
    /// "tracepoint/syscalls/sys_enter_execve"), or null for a hand-assembled program.</summary>
    public string? SectionName { get; }

    /// <summary>For a BTF-typed program (fentry, fexit, fmod_ret, tp_btf, LSM, iterator), what it
    /// was loaded for; null for every other program.</summary>
    public TracingTarget? TracingTarget { get; }

    /// <summary>Set once the program has been attached, so a refused second attach can say why.</summary>
    internal bool TracingAttachedBefore { get; set; }

    /// <summary>For an freplace, fentry or fexit program loaded for a function of another program, that function; null for every other program.</summary>
    internal ResolvedProgramTarget? ProgramTarget { get; init; }

    /// <summary>
    /// Whether the program was loaded for a multi-probe link, which the kernel then refuses anything else; false when it was not, and null for a
    /// program opened from a pin, which the kernel does not say it of.
    /// </summary>
    internal bool? LoadedForMulti { get; init; } = false;

    /// <summary>For a kprobe or uprobe session program, the attach type it was loaded for; null for every other program.</summary>
    internal BpfAttachType? SessionAttach { get; init; }

    /// <summary>For a cgroup program, the hook it was loaded for: from its section name
    /// (e.g. <c>SEC("cgroup/connect4")</c>) or <see cref="LoadCgroup"/>. A cgroup_sock
    /// program from <see cref="Load"/> is a sock_create one, as the kernel reads it. Null for
    /// every other program, including other cgroup programs loaded with <see cref="Load"/>,
    /// which may attach at any hook of their type.</summary>
    public CgroupAttachType? CgroupAttachType { get; }

    /// <summary>The program's name in the object it was loaded from; null for any other program.</summary>
    internal string? Name { get; init; }

    /// <summary>Where the fallbacks taken for this program are reported (<see cref="ObjectFile.BpfLoadOptions.OnFallback"/>).</summary>
    internal Action<BpfFallback>? OnFallback { get; init; }

    /// <summary>How a fallback's message begins.</summary>
    internal string Described => Name is null ? "The program" : $"Program '{Name}'";

    internal void Report(BpfFallbackKind kind, string message) => OnFallback?.Invoke(new BpfFallback(kind, Name, message));

    internal BpfProgram(
        BpfProgHandle handle, BpfProgType type, string? sectionName = null,
        TracingTarget? tracingTarget = null, CgroupAttachType? cgroupAttachType = null)
    {
        Handle = handle;
        Type = type;
        SectionName = sectionName;
        SessionAttach = sectionName is null ? null : ObjectFile.ProgSections.SessionAttachType(sectionName);
        TracingTarget = tracingTarget;
        CgroupAttachType = cgroupAttachType;
    }

    /// <summary>Loads a hand-assembled program. For BTF-typed programs (tracing and LSM), which need
    /// their target at load time, use <see cref="LoadTracing"/>; for cgroup_sock_addr
    /// and cgroup_sockopt programs, which need their hook, <see cref="LoadCgroup"/>. struct_ops programs come from objects.</summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram Load(
        BpfProgType type, ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
    {
        if (type is BpfProgType.Tracing or BpfProgType.Lsm)
            throw new ArgumentException(
                "Tracing and LSM programs are loaded for a specific kernel function; use LoadTracing.", nameof(type));
        if (type == BpfProgType.Ext)
            throw new ArgumentException(
                "freplace programs are loaded for a function of a loaded program; load an object that has one, with BpfLoadOptions.AttachTargets.", nameof(type));
        if (type == BpfProgType.StructOps)
            throw new ArgumentException(
                "struct_ops programs are loaded for a member of a kernel structure; load an object that declares it.", nameof(type));
        if (type is BpfProgType.CgroupSockAddr or BpfProgType.CgroupSockopt)
            throw new ArgumentException(
                "cgroup_sock_addr and cgroup_sockopt programs are loaded for a specific cgroup hook; use LoadCgroup.", nameof(type));
        var handle = BpfSyscall.LoadProgram(type, insns, license, name);
        // With no expected_attach_type, the kernel takes a cgroup_sock program as sock_create.
        return new BpfProgram(handle, type,
            cgroupAttachType: type == BpfProgType.CgroupSock ? Nbpf.Core.CgroupAttachType.InetSockCreate : null);
    }

    /// <summary>
    /// Loads a hand-assembled cgroup program for <paramref name="attachType"/>: its program
    /// type is the one that hook takes (<see cref="CgroupAttachment.ProgramTypeFor"/>), and
    /// the verifier checks it for that hook, as a <c>SEC("cgroup/...")</c> object load does.
    /// <see cref="AttachCgroup(string, CgroupAttachMechanism)"/> then attaches it there.
    /// </summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram LoadCgroup(
        CgroupAttachType attachType, ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
    {
        if (attachType == Nbpf.Core.CgroupAttachType.LsmCgroup)
            throw new ArgumentException("lsm_cgroup programs are loaded for a security hook; use LoadTracing.", nameof(attachType));
        var type = CgroupAttachment.ProgramTypeFor(attachType);
        var handle = BpfSyscall.LoadProgram(type, insns, license, name, expectedAttachType: (uint)attachType);
        return new BpfProgram(handle, type, cgroupAttachType: attachType);
    }

    /// <summary>
    /// Loads a hand-assembled BTF-typed program for <paramref name="function"/> (a kernel function, tracepoint, security hook or iterator, as
    /// <paramref name="attachType"/> says), which is looked up in the running kernel's BTF and then in its modules' (<c>module:function</c> names the module). Attach it with <see cref="AttachTracing"/>,
    /// <see cref="AttachIterator"/> or, for lsm_cgroup, <see cref="AttachCgroup(string, CgroupAttachMechanism)"/>.
    /// </summary>
    /// <remarks>The license is what the kernel is told the program has, and decides whether it may call GPL-only helpers: leaving <c>license</c> out declares the program GPL.</remarks>
    public static BpfProgram LoadTracing(
        TracingAttachType attachType, string function, ReadOnlySpan<BpfInsn> insns,
        string license = "GPL", string? name = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(function);
        var target = TracingTarget.Of(attachType, function);
        using var kernel = KernelTypes.Running(KernelFeatures.Running);
        var (expectedAttachType, attachBtfId, moduleFd) = TracingAttachment.ResolveForLoad(target, kernel, KernelFeatures.Running);
        var type = TracingAttachment.ProgramTypeFor(attachType);
        var handle = BpfSyscall.LoadProgram(type, insns, license, name, expectedAttachType, attachBtfId, attachProgFd: moduleFd);
        return new BpfProgram(handle, type, tracingTarget: target,
            cgroupAttachType: attachType == TracingAttachType.LsmCgroup ? Nbpf.Core.CgroupAttachType.LsmCgroup : null);
    }

    /// <summary>
    /// Runs the program with the given input via BPF_PROG_TEST_RUN and returns
    /// its return value. For packet program types the input must be a plausible
    /// packet (at least 14 bytes for an Ethernet header).
    /// </summary>
    public uint TestRun(ReadOnlySpan<byte> dataIn, uint repeat = 1)
        => BpfSyscall.ProgTestRun(Handle, dataIn, repeat);

    /// <summary>
    /// Runs the program via BPF_PROG_TEST_RUN with everything it takes: data and context, in and out, repeat count and flags. <c>Nbpf.Testing</c> has typed
    /// runs for each program type that can be test-run.
    /// </summary>
    /// <exception cref="BpfFeatureUnsupportedException">The kernel has no test run for this program type.</exception>
    /// <exception cref="BpfException">The kernel refused the run: EINVAL for what the program type does not take, ENOSPC when an output does not fit its room.</exception>
    public BpfTestRunResult TestRun(BpfTestRunOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return BpfSyscall.ProgTestRun(Handle, options);
    }

    /// <summary>
    /// Runs this fentry/fexit program's BPF_PROG_TEST_RUN, which takes no input. The kernel
    /// calls its bpf_fentry_test* functions; programs attached to them (this one included,
    /// if it is attached to one) run as those calls happen. Returns the test run's retval.
    /// </summary>
    public uint TestRunTracing()
    {
        if (Type != BpfProgType.Tracing)
            throw new InvalidOperationException($"TestRunTracing is for fentry/fexit programs; this one is {Type}.");
        // No data, and repeat 0: tracing test runs reject anything else on some kernels.
        return BpfSyscall.ProgTestRun(Handle, ReadOnlySpan<byte>.Empty, repeat: 0);
    }

    /// <summary>
    /// Attaches this XDP program to the named network interface (e.g. "eth0", "lo").
    /// Dispose the result to detach. With <see cref="XdpAttachMechanism.Auto"/> it is a
    /// bpf_link where the kernel has them (5.9+) and a netlink attachment otherwise;
    /// <see cref="XdpAttachment.DetachesOnProcessExit"/> says which happened.
    /// </summary>
    public XdpAttachment AttachXdp(
        string interfaceName,
        XdpAttachMode mode = XdpAttachMode.Default,
        XdpAttachMechanism mechanism = XdpAttachMechanism.Auto)
        => XdpAttachment.Attach(this, NetworkInterfaces.IndexOf(interfaceName), mode, mechanism).Of(this);

    /// <summary>Attaches this XDP program to the interface with the given index;
    /// see <see cref="AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.</summary>
    public XdpAttachment AttachXdp(
        int interfaceIndex,
        XdpAttachMode mode = XdpAttachMode.Default,
        XdpAttachMechanism mechanism = XdpAttachMechanism.Auto)
        => XdpAttachment.Attach(this, interfaceIndex, mode, mechanism).Of(this);

    /// <summary>
    /// Attaches this tracepoint program to the tracepoint its section names, as libbpf's
    /// auto-attach does: <c>SEC("tracepoint/syscalls/sys_enter_execve")</c> attaches to
    /// syscalls/sys_enter_execve. Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The program has no tracepoint section
    /// name, e.g. it was hand-assembled; use the overload that takes one.</exception>
    public TracepointAttachment AttachTracepoint(
        PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
    {
        if (SectionName is null)
            throw new InvalidOperationException(
                "This program has no section name to take the tracepoint from; " +
                "pass the category and name to AttachTracepoint.");
        var (category, name) = TracepointAttachment.ParseSection(SectionName);
        return TracepointAttachment.Attach(this, category, name, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this tracepoint program to tracepoint <c>category/name</c>, e.g.
    /// ("sched", "sched_process_exec"); the list is under tracefs's events directory.
    /// With <see cref="PerfEventAttachMechanism.Auto"/> it is a bpf_link where the kernel
    /// has perf-event links (5.15+) and PERF_EVENT_IOC_SET_BPF otherwise. Either way it
    /// is detached when this process exits. Needs tracefs mounted.
    /// </summary>
    public TracepointAttachment AttachTracepoint(
        string category, string name,
        PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => TracepointAttachment.Attach(this, category, name, mechanism).Of(this);

    /// <summary>
    /// Attaches this kprobe program to the probe its section names, as libbpf's
    /// auto-attach does: <c>SEC("kprobe/do_sys_openat2")</c> probes the function's entry,
    /// <c>SEC("kprobe/do_sys_openat2+0x10")</c> an offset into it, and
    /// <c>SEC("kretprobe/do_sys_openat2")</c> its return. Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The program has no kprobe section
    /// name, e.g. it was hand-assembled; use AttachKprobe or AttachKretprobe with a function.</exception>
    public KprobeAttachment AttachKprobe(PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
    {
        if (SectionName is null)
            throw new InvalidOperationException(
                "This program has no section name to take the probe from; " +
                "pass the function to AttachKprobe or AttachKretprobe.");
        var (function, offset, isReturnProbe) = KprobeAttachment.ParseSection(SectionName);
        return KprobeAttachment.Attach(this, function, offset, isReturnProbe, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this kprobe program to kernel function <paramref name="function"/>'s entry,
    /// or <paramref name="offset"/> bytes into it. The probe is created through the kprobe
    /// perf PMU (4.17+) and held by a bpf_link (5.15+) or PERF_EVENT_IOC_SET_BPF; either
    /// way it is removed when this process exits.
    /// </summary>
    public KprobeAttachment AttachKprobe(
        string function, ulong offset = 0,
        PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => KprobeAttachment.Attach(this, function, offset, isReturnProbe: false, mechanism).Of(this);

    /// <summary>Attaches this kprobe program to kernel function <paramref name="function"/>'s
    /// return (a kretprobe); see <see cref="AttachKprobe(string, ulong, PerfEventAttachMechanism)"/>.</summary>
    public KprobeAttachment AttachKretprobe(
        string function, PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => KprobeAttachment.Attach(this, function, offset: 0, isReturnProbe: true, mechanism).Of(this);

    /// <summary>
    /// Attaches this kprobe-type program as the uprobe its section names, as libbpf's
    /// auto-attach does: <c>SEC("uprobe/usr/lib/libc.so.6:malloc")</c> probes that
    /// function's entry, <c>…:malloc+0x10</c> an offset into it, and
    /// <c>SEC("uretprobe/…:malloc")</c> its return. It fires in every process that maps the
    /// binary. Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no binary and
    /// function (plain <c>SEC("uprobe")</c>, or a hand-assembled program); use AttachUprobe
    /// or AttachUretprobe with them.</exception>
    public UprobeAttachment AttachUprobe(PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
    {
        if (SectionName is null)
            throw new InvalidOperationException(
                "This program has no section name to take the probe from; " +
                "pass the binary and function to AttachUprobe or AttachUretprobe.");
        var (path, function, offset, isReturnProbe) = UprobeAttachment.ParseSection(SectionName);
        return UprobeAttachment.Attach(this, path, function, offset, isReturnProbe, processId: null, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this kprobe-type program as a uprobe on <paramref name="function"/> in the
    /// executable or shared library <paramref name="binaryPath"/> (looked up in its symbol
    /// tables: a bare name is the default version, <c>name@VERSION</c> another), <paramref name="offset"/> bytes in. It fires in every process that maps the
    /// binary, or only in <paramref name="processId"/>. The probe is created through the
    /// uprobe perf PMU (4.17+) and removed when this process exits.
    /// <para>A <paramref name="binaryPath"/> without a slash is searched for as libbpf searches, here, in a <c>uprobe</c> or <c>usdt</c> section and in
    /// the other methods that take one: a shared library (<c>libc.so.6</c>) in <c>LD_LIBRARY_PATH</c> and the system's library directories, a program
    /// in <c>PATH</c>, <c>/usr/bin</c> and <c>/usr/sbin</c>. Write <c>./name</c> for a file of the current directory.</para>
    /// </summary>
    /// <exception cref="FileNotFoundException">No directory searched has the file.</exception>
    public UprobeAttachment AttachUprobe(
        string binaryPath, string function, ulong offset = 0, int? processId = null,
        PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
    {
        ArgumentException.ThrowIfNullOrEmpty(function);
        return UprobeAttachment.Attach(this, binaryPath, function, offset, isReturnProbe: false, processId, mechanism).Of(this);
    }

    /// <summary>Attaches this kprobe-type program as a uretprobe on <paramref name="function"/>'s
    /// return; see <see cref="AttachUprobe(string, string, ulong, int?, PerfEventAttachMechanism)"/>.</summary>
    public UprobeAttachment AttachUretprobe(
        string binaryPath, string function, int? processId = null,
        PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
    {
        ArgumentException.ThrowIfNullOrEmpty(function);
        return UprobeAttachment.Attach(this, binaryPath, function, offset: 0, isReturnProbe: true, processId, mechanism).Of(this);
    }

    /// <summary>Attaches this kprobe-type program as a uprobe (or uretprobe) at a raw file
    /// offset in <paramref name="binaryPath"/>, for binaries without symbols.</summary>
    public UprobeAttachment AttachUprobeAtOffset(
        string binaryPath, ulong fileOffset, bool returnProbe = false, int? processId = null,
        PerfEventAttachMechanism mechanism = PerfEventAttachMechanism.Auto)
        => UprobeAttachment.Attach(this, binaryPath, function: null, fileOffset, returnProbe, processId, mechanism).Of(this);

    /// <summary>
    /// Attaches this cgroup program to the cgroup v2 directory <paramref name="cgroupPath"/>,
    /// at the hook it was loaded for (<see cref="CgroupAttachType"/>): the one its section
    /// names, such as <c>SEC("cgroup_skb/egress")</c> or <c>SEC("cgroup/connect4")</c>, or
    /// the one given to <see cref="LoadCgroup"/>. It then runs for every process in that
    /// cgroup or below it. Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The program wasn't loaded for a cgroup
    /// hook, e.g. it came from <see cref="Load"/>; use the overload that takes the attach type.</exception>
    public CgroupAttachment AttachCgroup(
        string cgroupPath, CgroupAttachMechanism mechanism = CgroupAttachMechanism.Auto)
    {
        if (CgroupAttachType is not { } attachType)
            throw new InvalidOperationException(
                SectionName is null
                    ? "This program wasn't loaded for a cgroup hook; pass the attach type to AttachCgroup."
                    : $"Section '{SectionName}' doesn't name a cgroup hook (such as 'cgroup_skb/egress' " +
                      "or 'cgroup/connect4'); pass the attach type to AttachCgroup.");
        return CgroupAttachment.Attach(this, cgroupPath, attachType, mechanism).Of(this);
    }

    /// <summary>
    /// Attaches this cgroup program to the cgroup v2 directory <paramref name="cgroupPath"/>
    /// at <paramref name="attachType"/>, which must take this program's type. With
    /// <see cref="CgroupAttachMechanism.Auto"/> it is a bpf_link where the kernel has cgroup
    /// links (5.7+), and BPF_PROG_ATTACH (with BPF_F_ALLOW_MULTI, so other programs on the
    /// cgroup stay) otherwise; <see cref="CgroupAttachment.DetachesOnProcessExit"/> says
    /// which happened. cgroup_sock and cgroup_sock_addr programs attach only at the hook
    /// they were loaded for.
    /// </summary>
    public CgroupAttachment AttachCgroup(
        string cgroupPath, CgroupAttachType attachType,
        CgroupAttachMechanism mechanism = CgroupAttachMechanism.Auto)
        => CgroupAttachment.Attach(this, cgroupPath, attachType, mechanism).Of(this);

    /// <summary>
    /// Attaches this tc program to the named interface's tc hook its section names:
    /// <c>SEC("tc/ingress")</c>, <c>SEC("tc/egress")</c>, or the <c>tcx/</c> spellings.
    /// Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no direction (plain
    /// <c>tc</c> or <c>classifier</c>, or a hand-assembled program); use the overload
    /// that takes the attach type.</exception>
    public TcAttachment AttachTc(string interfaceName, TcAttachMechanism mechanism = TcAttachMechanism.Auto, BpfAttachOrder? order = null)
    {
        if (SectionName is null)
            throw new InvalidOperationException(
                "This program has no section name to take the direction from; pass the attach type to AttachTc.");
        var attachType = TcAttachment.ParseSection(SectionName);
        return TcAttachment.Attach(this, NetworkInterfaces.IndexOf(interfaceName), attachType, mechanism, order).Of(this);
    }

    /// <summary>
    /// Attaches this tc program to the named interface's ingress or egress. With
    /// <see cref="TcAttachMechanism.Auto"/> it is a TCX link where the kernel has one
    /// (6.6+) and a direct-action cls_bpf filter on a clsact qdisc otherwise;
    /// <see cref="TcAttachment.DetachesOnProcessExit"/> says which happened. An
    /// <paramref name="order"/> places the program among a TCX hook's others, and needs TCX.
    /// </summary>
    public TcAttachment AttachTc(
        string interfaceName, TcAttachType attachType, TcAttachMechanism mechanism = TcAttachMechanism.Auto, BpfAttachOrder? order = null)
        => TcAttachment.Attach(this, NetworkInterfaces.IndexOf(interfaceName), attachType, mechanism, order).Of(this);

    /// <summary>Attaches this tc program to the interface with the given index; see
    /// <see cref="AttachTc(string, TcAttachType, TcAttachMechanism, BpfAttachOrder)"/>.</summary>
    public TcAttachment AttachTc(
        int interfaceIndex, TcAttachType attachType, TcAttachMechanism mechanism = TcAttachMechanism.Auto, BpfAttachOrder? order = null)
        => TcAttachment.Attach(this, interfaceIndex, attachType, mechanism, order).Of(this);

    /// <summary>
    /// Attaches this program to the end of a netkit pair its section names (<c>netkit/primary</c> or <c>netkit/peer</c>), through the pair's primary
    /// device <paramref name="interfaceName"/> (Linux 6.7). Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The section names no end; use the overload that takes it.</exception>
    public NetkitAttachment AttachNetkit(string interfaceName, BpfAttachOrder? order = null)
    {
        if (SectionName is null)
            throw new InvalidOperationException("This program has no section name to take the end from; pass the attach type to AttachNetkit.");
        var attachType = NetkitAttachment.ParseSection(SectionName);
        return NetkitAttachment.Attach(this, NetworkInterfaces.IndexOf(interfaceName), attachType, order).Of(this);
    }

    /// <summary>Attaches this program to one end of the netkit pair whose primary device is <paramref name="interfaceName"/> (Linux 6.7).</summary>
    public NetkitAttachment AttachNetkit(string interfaceName, NetkitAttachType attachType, BpfAttachOrder? order = null)
        => NetkitAttachment.Attach(this, NetworkInterfaces.IndexOf(interfaceName), attachType, order).Of(this);

    /// <summary>Attaches this program to one end of the netkit pair whose primary device has the given index.</summary>
    public NetkitAttachment AttachNetkit(int interfaceIndex, NetkitAttachType attachType, BpfAttachOrder? order = null)
        => NetkitAttachment.Attach(this, interfaceIndex, attachType, order).Of(this);

    /// <summary>
    /// Attaches this fentry, fexit, fmod_ret, tp_btf or LSM program to what it was loaded for:
    /// <c>SEC("fentry/do_unlinkat")</c> runs on that function's entry, <c>SEC("fexit/…")</c>
    /// on its return, <c>SEC("lsm/file_open")</c> on that security hook. The attachment is a file descriptor, so the program detaches when
    /// this process exits. Dispose the result to detach sooner.
    /// </summary>
    public TracingAttachment AttachTracing() => TracingAttachment.Attach(this).Of(this);

    /// <summary>
    /// Puts this freplace program in the place of the function it was loaded for (<see cref="ObjectFile.BpfLoadOptions.AttachTargets"/>): from now on the
    /// target program runs this instead. Dispose the result to put the function back.
    /// </summary>
    public FreplaceAttachment AttachFreplace() => FreplaceAttachment.Attach(this).Of(this);

    /// <summary>
    /// Puts this freplace program in the place of <paramref name="function"/> of <paramref name="target"/>, another program or function than it was loaded
    /// for, with the same signature and of the same program type (Linux 5.10).
    /// </summary>
    public FreplaceAttachment AttachFreplace(BpfProgram target, string function) => FreplaceAttachment.Attach(this, target, function).Of(this);

    public void Dispose() => Handle.Dispose();
}
