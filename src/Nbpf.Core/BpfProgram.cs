using Nbpf.Core.Insns;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A loaded BPF program: from a hand-assembled instruction array
/// (<see cref="Load"/>) or from a compiled object (<see cref="ObjectFile.BpfObject"/>).
/// Tracepoint programs attach with <see cref="AttachTracepoint(TracepointAttachMechanism)"/>,
/// XDP programs with <see cref="AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.
/// </summary>
public sealed class BpfProgram : IDisposable
{
    public BpfProgHandle Handle { get; }
    public BpfProgType Type { get; }

    /// <summary>The ELF section the program came from (its <c>SEC()</c> name, e.g.
    /// "tracepoint/syscalls/sys_enter_execve"), or null for a hand-assembled program.</summary>
    public string? SectionName { get; }

    internal BpfProgram(BpfProgHandle handle, BpfProgType type, string? sectionName = null)
    {
        Handle = handle;
        Type = type;
        SectionName = sectionName;
    }

    public static BpfProgram Load(
        BpfProgType type, ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null)
    {
        var handle = BpfSyscall.LoadProgram(type, insns, license, name);
        return new BpfProgram(handle, type);
    }

    /// <summary>
    /// Runs the program with the given input via BPF_PROG_TEST_RUN and returns
    /// its return value. For packet program types the input must be a plausible
    /// packet (at least 14 bytes for an Ethernet header).
    /// </summary>
    public uint TestRun(ReadOnlySpan<byte> dataIn, uint repeat = 1)
        => BpfSyscall.ProgTestRun(Handle, dataIn, repeat);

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
        => XdpAttachment.Attach(this, XdpAttachment.NetworkInterfaceIndex(interfaceName), mode, mechanism);

    /// <summary>Attaches this XDP program to the interface with the given index;
    /// see <see cref="AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.</summary>
    public XdpAttachment AttachXdp(
        int interfaceIndex,
        XdpAttachMode mode = XdpAttachMode.Default,
        XdpAttachMechanism mechanism = XdpAttachMechanism.Auto)
        => XdpAttachment.Attach(this, interfaceIndex, mode, mechanism);

    /// <summary>
    /// Attaches this tracepoint program to the tracepoint its section names, as libbpf's
    /// auto-attach does: <c>SEC("tracepoint/syscalls/sys_enter_execve")</c> attaches to
    /// syscalls/sys_enter_execve. Dispose the result to detach.
    /// </summary>
    /// <exception cref="InvalidOperationException">The program has no tracepoint section
    /// name, e.g. it was hand-assembled; use the overload that takes one.</exception>
    public TracepointAttachment AttachTracepoint(
        TracepointAttachMechanism mechanism = TracepointAttachMechanism.Auto)
    {
        if (SectionName is null)
            throw new InvalidOperationException(
                "This program has no section name to take the tracepoint from; " +
                "pass the category and name to AttachTracepoint.");
        var (category, name) = TracepointAttachment.ParseSection(SectionName);
        return TracepointAttachment.Attach(this, category, name, mechanism);
    }

    /// <summary>
    /// Attaches this tracepoint program to tracepoint <c>category/name</c>, e.g.
    /// ("sched", "sched_process_exec"); the list is under tracefs's events directory.
    /// With <see cref="TracepointAttachMechanism.Auto"/> it is a bpf_link where the kernel
    /// has perf-event links (5.15+) and PERF_EVENT_IOC_SET_BPF otherwise. Either way it
    /// is detached when this process exits. Needs tracefs mounted.
    /// </summary>
    public TracepointAttachment AttachTracepoint(
        string category, string name,
        TracepointAttachMechanism mechanism = TracepointAttachMechanism.Auto)
        => TracepointAttachment.Attach(this, category, name, mechanism);

    public void Dispose() => Handle.Dispose();
}
