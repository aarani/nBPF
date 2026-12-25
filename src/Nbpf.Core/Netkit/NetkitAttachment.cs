using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A program on one end of a netkit pair (Linux 6.7), a bpf_link on the pair's primary device. <see cref="Dispose"/> detaches it, unless it is
/// pinned. The program is of the tc type (<c>SchedCls</c>) and returns a netkit verdict: <c>NETKIT_PASS</c> (0), <c>NETKIT_DROP</c> (2),
/// <c>NETKIT_REDIRECT</c> (7) or <c>NETKIT_NEXT</c> (-1), which leaves the packet to the program after it. A drop is reported to whoever sent the
/// packet: a <c>send</c> on the device fails with ENOBUFS.
/// </summary>
public sealed class NetkitAttachment : BpfAttachment
{
    private const int EPERM = 1, ENXIO = 6, EACCES = 13, ENODEV = 19, EINVAL = 22;

    private readonly BpfLinkHandle _link;

    /// <summary>The index of the pair's primary device, through which the program was attached.</summary>
    public int InterfaceIndex { get; }

    /// <summary>The primary device's name.</summary>
    public string InterfaceName { get; }

    /// <summary>Which end of the pair the program is on.</summary>
    public NetkitAttachType AttachType { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable => "";

    private NetkitAttachment(int interfaceIndex, string interfaceName, NetkitAttachType attachType, BpfLinkHandle link)
    {
        InterfaceIndex = interfaceIndex;
        InterfaceName = interfaceName;
        AttachType = attachType;
        _link = link;
    }

    internal static NetkitAttachment Attach(BpfProgram program, int interfaceIndex, NetkitAttachType attachType, BpfAttachOrder? order)
    {
        ArgumentNullException.ThrowIfNull(program);
        Require(program);
        if (!Enum.IsDefined(attachType))
            throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not an end of a netkit pair.");
        // Checked first, so that an EINVAL below can only be the kernel's answer for what it does not have.
        string name = NetworkInterfaces.NameOf(interfaceIndex);
        var type = attachType == NetkitAttachType.Primary ? BpfAttachType.NetkitPrimary : BpfAttachType.NetkitPeer;

        int result = BpfAttachOrder.TryCreateLink(program.Handle, interfaceIndex, type, order);
        if (result >= 0)
        {
            var link = new BpfLinkHandle();
            link.SetFd(result);
            return new NetkitAttachment(interfaceIndex, name, attachType, link);
        }

        int errno = -result;
        var operation = $"BPF_LINK_CREATE ({type}, {name})";
        if (errno == EINVAL && !KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.Netkit))
            throw KernelFeatureCatalog.Unsupported(BpfAttachFeature.Netkit, errno);
        if (errno == EPERM)
            throw new BpfPermissionException(operation, errno, "Attaching to netkit needs CAP_NET_ADMIN, plus CAP_BPF or CAP_SYS_ADMIN.");
        var reason = errno switch
        {
            ENXIO => $"{name} is not a netkit device.",
            EACCES => $"{name} is the peer of a netkit pair: attach through the primary device, to NetkitAttachType.Peer.",
            ENODEV => $"interface {name}, or its peer, went away.",
            _ => BpfAttachOrder.Refusal(errno),
        };
        throw reason is null
            ? BpfSyscall.TranslateError(errno, operation)
            : new BpfException($"{operation} failed with errno {errno}: {reason}", errno);
    }

    /// <summary>The end a netkit section names: <c>netkit/primary</c> or <c>netkit/peer</c>, as libbpf reads them.</summary>
    internal static NetkitAttachType ParseSection(string sectionName) => sectionName switch
    {
        "netkit/primary" => NetkitAttachType.Primary,
        "netkit/peer" => NetkitAttachType.Peer,
        _ => throw new InvalidOperationException(
            $"Section '{sectionName}' doesn't name an end of a netkit pair; expected 'netkit/primary' or 'netkit/peer'. Pass the attach type to AttachNetkit instead."),
    };

    private static void Require(BpfProgram program)
    {
        if (program.Type != BpfProgType.SchedCls)
            throw new ArgumentException($"Only tc (SchedCls) programs can be attached to a netkit device; this one is {program.Type}.", nameof(program));
    }

    /// <summary>Replaces the program with <paramref name="program"/> in one step, in the place the old one has among the others (BPF_LINK_UPDATE).</summary>
    public override void Update(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        Require(program);
        base.Update(program);
    }

    /// <summary>Closes the link, which detaches the program unless the link is pinned.</summary>
    public override void Dispose() => _link.Dispose();
}
