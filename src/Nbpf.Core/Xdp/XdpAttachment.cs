using System.Runtime.InteropServices;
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

/// <summary>How an XDP program is attached (DESIGN §4.6).</summary>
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
/// An XDP program attached to a network interface. <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// Keep a reference for as long as the program should stay attached. A
/// <see cref="XdpAttachMechanism.Link"/> attachment that becomes unreachable is
/// detached when the garbage collector finalizes its handle, as any leaked file
/// descriptor would be closed. A <see cref="XdpAttachMechanism.Netlink"/> one is
/// the opposite: if it is never disposed, the program stays on the interface.
/// </remarks>
public sealed class XdpAttachment : IDisposable
{
    private const uint XDP_FLAGS_UPDATE_IF_NOEXIST = 1;
    private const int EPERM = 1, EBUSY = 16, EEXIST = 17, ENODEV = 19, EINVAL = 22, EOPNOTSUPP = 95;

    private readonly BpfLinkHandle? _link;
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
    public bool DetachesOnProcessExit => Mechanism == XdpAttachMechanism.Link;

    private XdpAttachment(
        int interfaceIndex, string interfaceName, XdpAttachMode mode,
        XdpAttachMechanism mechanism, BpfLinkHandle? link)
    {
        InterfaceIndex = interfaceIndex;
        InterfaceName = interfaceName;
        Mode = mode;
        Mechanism = mechanism;
        _link = link;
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
        string name = NetworkInterfaceName(interfaceIndex);

        string? linkFailure = null;
        if (mechanism != XdpAttachMechanism.Netlink)
        {
            int result = BpfSyscall.TryCreateLink(
                program.Handle, (uint)interfaceIndex, BpfAttachType.Xdp, (uint)mode);
            if (result >= 0)
            {
                var link = new BpfLinkHandle();
                link.SetFd(result);
                return new XdpAttachment(interfaceIndex, name, mode, XdpAttachMechanism.Link, link);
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

        // UPDATE_IF_NOEXIST: refuse to replace a program someone else attached, as a
        // link would. Detach (below) must not carry it.
        var ack = RtNetlink.SetXdp(interfaceIndex, program.Handle.Fd, (uint)mode | XDP_FLAGS_UPDATE_IF_NOEXIST);
        if (ack.Errno != 0)
            throw AttachError("RTM_SETLINK (IFLA_XDP)", ack.Errno, ack.Message, name, mode, linkFailure);

        return new XdpAttachment(interfaceIndex, name, mode, XdpAttachMechanism.Netlink, link: null);
    }

    /// <summary>Detaches the program. A link is closed; a netlink attachment is
    /// removed with another RTM_SETLINK. Detaching from an interface that has since
    /// disappeared is not an error.</summary>
    public void Dispose()
    {
        if (_detached)
            return;
        _detached = true;

        if (_link is not null)
        {
            _link.Dispose();
            return;
        }

        var ack = RtNetlink.SetXdp(InterfaceIndex, RtNetlink.DetachFd, (uint)Mode);
        if (ack.Errno != 0 && ack.Errno != ENODEV)
            throw new BpfException(
                $"Detaching the XDP program from {InterfaceName} failed with errno {ack.Errno}" +
                (ack.Message is null ? "." : $": {ack.Message}.") +
                " It is still attached; netlink attachments outlive the process.",
                ack.Errno);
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

    /// <summary>The index of the named interface.</summary>
    internal static int NetworkInterfaceIndex(string interfaceName)
    {
        ArgumentException.ThrowIfNullOrEmpty(interfaceName);
        uint index = Libc.if_nametoindex(interfaceName);
        if (index == 0)
            throw new ArgumentException($"There is no network interface named '{interfaceName}'.",
                nameof(interfaceName));
        return (int)index;
    }

    /// <summary>The name of interface <paramref name="interfaceIndex"/>, which must exist.</summary>
    internal static unsafe string NetworkInterfaceName(int interfaceIndex)
    {
        if (interfaceIndex <= 0)
            throw new ArgumentOutOfRangeException(nameof(interfaceIndex), interfaceIndex,
                "Interface indexes start at 1.");

        byte* name = stackalloc byte[Libc.IF_NAMESIZE];
        if (Libc.if_indextoname((uint)interfaceIndex, name) is null)
            throw new ArgumentException($"There is no network interface with index {interfaceIndex}.",
                nameof(interfaceIndex));
        return Marshal.PtrToStringUTF8((nint)name) ?? "";
    }
}
