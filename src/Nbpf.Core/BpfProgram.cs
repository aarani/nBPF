using Nbpf.Core.Insns;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A loaded BPF program: from a hand-assembled instruction array
/// (<see cref="Load"/>) or from a compiled object (<see cref="ObjectFile.BpfObject"/>).
/// XDP programs can be attached to a network interface with <see cref="AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.
/// </summary>
public sealed class BpfProgram : IDisposable
{
    public BpfProgHandle Handle { get; }
    public BpfProgType Type { get; }

    internal BpfProgram(BpfProgHandle handle, BpfProgType type)
    {
        Handle = handle;
        Type = type;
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

    public void Dispose() => Handle.Dispose();
}
