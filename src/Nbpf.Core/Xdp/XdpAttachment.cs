using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Where on the receive path an XDP program runs (XDP_FLAGS_*_MODE).</summary>
public enum XdpAttachMode : uint
{
    /// <summary>The kernel chooses: native if the driver supports it, otherwise generic.</summary>
    Default = 0,

    /// <summary>Generic ("SKB") mode: runs after the kernel has built a socket buffer.
    /// Works on every interface, loopback and veth included, at a fraction of native speed.</summary>
    Generic = 2,

    /// <summary>Native ("driver") mode: runs inside the NIC driver, before any allocation.
    /// Needs driver support; attaching fails on drivers without it.</summary>
    Native = 4,

    /// <summary>Offloaded to the NIC itself. Only a few SmartNICs support it.</summary>
    Offload = 8,
}

/// <summary>How an XDP program is attached (docs/attach/xdp.md).</summary>
public enum XdpAttachMechanism
{
    /// <summary>A bpf_link where the kernel has them (5.9+), netlink otherwise.</summary>
    Auto = 0,

    /// <summary>A bpf_link (BPF_LINK_CREATE with BPF_XDP, 5.9+). Owned by a file
    /// descriptor: closing it, or the process exiting, detaches the program.</summary>
    Link,

    /// <summary>An RTM_SETLINK IFLA_XDP netlink request, the only way before 5.9. The
    /// attachment belongs to the interface, not the process: it stays after the
    /// process exits, even if it crashes, until something detaches it.</summary>
    Netlink,
}

/// <summary>
/// An XDP program attached to a network interface. <see cref="Dispose"/> detaches it,
/// and leaves alone a program that has since taken its place.
/// </summary>
/// <remarks>
/// Keep a reference for as long as the program should stay attached. A
/// <see cref="XdpAttachMechanism.Link"/> attachment that becomes unreachable is
/// detached when the garbage collector finalizes its handle, as any leaked file
/// descriptor would be closed. A <see cref="XdpAttachMechanism.Netlink"/> one is
/// the opposite: if it is never disposed, the program stays on the interface.
/// </remarks>
public sealed class XdpAttachment : BpfAttachment
{
    private const uint XDP_FLAGS_UPDATE_IF_NOEXIST = 1, XDP_FLAGS_REPLACE = 16;
    private const int EPERM = 1, EBUSY = 16, EEXIST = 17, ENODEV = 19, EINVAL = 22, EOPNOTSUPP = 95;

    private readonly BpfLinkHandle? _link;

    // For netlink only: the program on the interface, which detaching and a replacement name (XDP_FLAGS_REPLACE). Its handle is kept open by
    // a reference, so disposing the BpfProgram first doesn't strand the attachment.
    private BpfProgHandle? _program;
    private bool _detached;

    /// <summary>The interface's index (if_nametoindex).</summary>
    public int InterfaceIndex { get; }

    /// <summary>The interface's name, e.g. "eth0".</summary>
    public string InterfaceName { get; }

    /// <summary>The mode that was requested. With <see cref="XdpAttachMode.Default"/>
    /// the kernel chose between native and generic.</summary>
    public XdpAttachMode Mode { get; }

    /// <summary>How the program was attached: never <see cref="XdpAttachMechanism.Auto"/>.</summary>
    public XdpAttachMechanism Mechanism { get; }

    /// <summary>True for a bpf_link, which the kernel detaches when this process exits;
    /// false for a netlink attachment, which survives it.</summary>
    public override bool DetachesOnProcessExit => Mechanism == XdpAttachMechanism.Link && PinnedPath is null;

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        $"This XDP program is attached over netlink, which is no bpf_link and has nothing to pin: the attachment belongs to {InterfaceName} and already " +
        "outlives this process (Dispose, or `ip link set dev <interface> xdp off`, removes it). XdpAttachMechanism.Link (Linux 5.9) gives a link to pin.";

    private XdpAttachment(
        int interfaceIndex, string interfaceName, XdpAttachMode mode,
        XdpAttachMechanism mechanism, BpfLinkHandle? link, BpfProgHandle? program)
    {
        InterfaceIndex = interfaceIndex;
        InterfaceName = interfaceName;
        Mode = mode;
        Mechanism = mechanism;
        _link = link;
        _program = program;
    }

    internal static XdpAttachment Attach(
        BpfProgram program, int interfaceIndex, XdpAttachMode mode, XdpAttachMechanism mechanism)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Xdp)
            throw new ArgumentException(
                $"Only XDP programs can be attached to an interface; this one is {program.Type}.",
                nameof(program));
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not an XDP attach mode.");
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not an XDP attach mechanism.");

        // Checked up front, so that an EINVAL from BPF_LINK_CREATE below can only mean
        // the kernel has no XDP links, not that the interface doesn't exist.
        string name = NetworkInterfaces.NameOf(interfaceIndex);

        string? linkFailure = null;
        if (mechanism != XdpAttachMechanism.Netlink)
        {
            int result = BpfSyscall.TryCreateLink(
                program.Handle, (uint)interfaceIndex, BpfAttachType.Xdp, (uint)mode);
            if (result >= 0)
            {
                var link = new BpfLinkHandle();
                link.SetFd(result);
                return new XdpAttachment(interfaceIndex, name, mode, XdpAttachMechanism.Link, link, program: null);
            }

            int errno = -result;
            if (errno == EINVAL && mechanism == XdpAttachMechanism.Link)
                throw new BpfFeatureUnsupportedException(
                    "XDP bpf_link (BPF_LINK_CREATE with BPF_XDP)", "5.9", errno);
            if (errno != EINVAL)
                throw AttachError("BPF_LINK_CREATE", errno, kernelMessage: null, name, mode);

            // 5.4–5.8: no XDP links (before 5.7 no BPF_LINK_CREATE at all). Fall back.
            linkFailure = "BPF_LINK_CREATE failed with EINVAL, so this kernel has no XDP " +
                          "links (5.9+); the netlink fallback was tried next. ";
        }

        bool added = false;
        program.Handle.DangerousAddRef(ref added);
        try
        {
            // UPDATE_IF_NOEXIST: refuse to replace a program someone else attached, as a
            // link would. Detach (below) must not carry it.
            var ack = RtNetlink.SetXdp(interfaceIndex, program.Handle.Fd, (uint)mode | XDP_FLAGS_UPDATE_IF_NOEXIST);
            if (ack.Errno != 0)
                throw AttachError("RTM_SETLINK (IFLA_XDP)", ack.Errno, ack.Message, name, mode, linkFailure);
        }
        catch
        {
            program.Handle.DangerousRelease();
            throw;
        }

        if (mechanism == XdpAttachMechanism.Auto)
            program.Report(BpfFallbackKind.NetlinkAttach,
                $"{program.Described} is attached to {name} over netlink, not with a bpf_link, which this kernel does not have for XDP (Linux 5.9): the " +
                "attachment stays on the interface if this process ends without detaching it.");

        return new XdpAttachment(
            interfaceIndex, name, mode, XdpAttachMechanism.Netlink, link: null, program.Handle);
    }

    /// <summary>
    /// Replaces the program on the interface with <paramref name="program"/> in one step. A netlink attachment does so only while the interface
    /// still has the program this object put there (Linux 5.7); before 5.7 the kernel cannot check that, and replaces what is there.
    /// </summary>
    public override void Update(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Xdp)
            throw new ArgumentException($"Only XDP programs can be attached to an interface; this one is {program.Type}.", nameof(program));
        ObjectDisposedException.ThrowIf(_detached, this);
        if (_link is not null)
        {
            base.Update(program);
            return;
        }

        var ack = RtNetlink.SetXdp(InterfaceIndex, program.Handle.Fd, (uint)Mode | XDP_FLAGS_REPLACE, expectedFd: _program!.Fd);
        if (ack.Errno == EINVAL) // 5.4–5.6 know no XDP_FLAGS_REPLACE; without it the request replaces.
        {
            Report(BpfFallbackKind.UncheckedReplace, program.Name,
                $"{program.Described} replaces the XDP program on {InterfaceName} without XDP_FLAGS_REPLACE (Linux 5.7): the kernel does not check that " +
                "what is there is still what this attachment put there.");
            ack = RtNetlink.SetXdp(InterfaceIndex, program.Handle.Fd, (uint)Mode);
        }
        if (ack.Errno == EEXIST)
            throw new BpfException(
                $"Replacing the XDP program on {InterfaceName} failed: it no longer has the program this attachment put there.", ack.Errno);
        if (ack.Errno != 0)
            throw AttachError("RTM_SETLINK (IFLA_XDP)", ack.Errno, ack.Message, InterfaceName, Mode);
        Hold(program.Handle);
        ProgramId = AttachmentOrigin.IdOf(program);
    }

    /// <summary>A link is asked what it holds; a netlink attachment is looked for on the interface.</summary>
    public override BpfAttachmentState QueryState()
    {
        if (_detached)
            return BpfAttachmentState.Detached;
        if (_link is not null)
            return LinkState(_link);
        return IsStillAttached() ? BpfAttachmentState.Attached : BpfAttachmentState.Detached;
    }

    private void Hold(BpfProgHandle program)
    {
        var added = false;
        program.DangerousAddRef(ref added);
        _program?.DangerousRelease();
        _program = program;
    }

    /// <summary>Detaches the program. A link is closed; a netlink attachment is
    /// removed with another RTM_SETLINK, only if the interface still runs this program.
    /// It is not an error if it no longer does, or if the interface has disappeared.</summary>
    /// <exception cref="BpfException">The netlink detach failed. The attachment is unchanged;
    /// calling <see cref="Dispose"/> again retries.</exception>
    public override void Dispose()
    {
        if (_detached)
            return;

        if (_link is not null)
        {
            _link.Dispose();
        }
        else
        {
            DetachNetlink();
            _program!.DangerousRelease();
        }
        _detached = true;
    }

    private void DetachNetlink()
    {
        // XDP_FLAGS_REPLACE (5.7+): the kernel detaches only if the program there is this one.
        var ack = RtNetlink.SetXdp(
            InterfaceIndex, RtNetlink.DetachFd, (uint)Mode | XDP_FLAGS_REPLACE, expectedFd: _program!.Fd);
        if (ack.Errno == EINVAL)
        {
            // 5.4–5.6 reject the unknown flag. Compare program ids, then detach.
            if (!IsStillAttached())
                return;
            Report(BpfFallbackKind.UncheckedReplace, null,
                $"The XDP program on {InterfaceName} is detached after its id was compared, as this kernel has no XDP_FLAGS_REPLACE (Linux 5.7).");
            ack = RtNetlink.SetXdp(InterfaceIndex, RtNetlink.DetachFd, (uint)Mode);
        }
        // EEXIST: another program, or none, is there. EBUSY: a link has taken the place.
        else if (ack.Errno is EEXIST or EBUSY && !IsStillAttached())
        {
            return;
        }

        if (ack.Errno != 0 && ack.Errno != ENODEV)
            throw new BpfException(
                $"Detaching the XDP program from {InterfaceName} failed with errno {ack.Errno}" +
                (ack.Message is null ? "." : $": {ack.Message}.") +
                " It is still attached; netlink attachments outlive the process.",
                ack.Errno);
    }

    private bool IsStillAttached()
    {
        if (RtNetlink.GetXdpProgramIds(InterfaceIndex) is not { } ids)
            return false;
        uint id = BpfSyscall.GetProgramId(_program!);
        return Mode switch
        {
            XdpAttachMode.Generic => ids.Generic == id,
            XdpAttachMode.Native => ids.Driver == id,
            XdpAttachMode.Offload => ids.Offload == id,
            _ => ids.Driver == id || ids.Generic == id,
        };
    }

    private static BpfException AttachError(
        string operation, int errno, string? kernelMessage, string interfaceName,
        XdpAttachMode mode, string? earlierFailure = null)
    {
        string kernel = kernelMessage is null ? "" : $" The kernel says: {kernelMessage}.";
        string prefix = earlierFailure ?? "";
        string modeText = mode == XdpAttachMode.Default ? "" : $" in {mode} mode";

        return errno switch
        {
            EPERM => new BpfPermissionException(
                operation, errno,
                $"{prefix}Attaching XDP needs CAP_NET_ADMIN, plus CAP_BPF (5.8+) or CAP_SYS_ADMIN.{kernel}"),
            EBUSY or EEXIST => new BpfException(
                $"{prefix}{operation} failed: an XDP program is already attached to " +
                $"{interfaceName}{modeText}. Detach it first; nBPF won't replace a program " +
                $"it didn't attach.{kernel}",
                errno),
            EOPNOTSUPP => new BpfException(
                $"{prefix}{operation} failed: {interfaceName} doesn't support XDP{modeText}. " +
                $"Generic mode works on any interface.{kernel}",
                errno),
            ENODEV => new BpfException(
                $"{prefix}{operation} failed: interface {interfaceName} went away.{kernel}", errno),
            _ => new BpfException(
                $"{prefix}{operation} failed with errno {errno} attaching XDP to {interfaceName}{modeText}.{kernel}",
                errno),
        };
    }
}
