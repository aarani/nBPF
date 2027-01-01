using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Which of an interface's traffic a tc program sees.</summary>
public enum TcAttachType
{
    /// <summary>Packets the interface receives, after XDP and before the IP stack.</summary>
    Ingress,

    /// <summary>Packets the interface sends, after the IP stack.</summary>
    Egress,
}

/// <summary>How a tc program is attached (docs/attach/tc-and-netkit.md).</summary>
public enum TcAttachMechanism
{
    /// <summary>A TCX link where the kernel has one (6.6+), a netlink cls_bpf filter otherwise.</summary>
    Auto = 0,

    /// <summary>A TCX link (BPF_LINK_CREATE with BPF_TCX_INGRESS/EGRESS, 6.6+). Owned by a
    /// file descriptor: closing it, or the process exiting, detaches the program.</summary>
    Tcx,

    /// <summary>A direct-action cls_bpf filter on the interface's clsact qdisc, added over
    /// rtnetlink, the only way before 6.6. It belongs to the interface, not the process:
    /// it stays after the process exits, even if it crashes, until it is deleted.</summary>
    Netlink,
}

/// <summary>
/// A tc (BPF_PROG_TYPE_SCHED_CLS) program attached to a network interface's ingress or
/// egress. <see cref="Dispose"/> detaches it. The program returns a TC_ACT_* verdict:
/// TC_ACT_OK (0) to pass the packet, TC_ACT_SHOT (2) to drop it.
/// </summary>
/// <remarks>
/// Keep a reference for as long as the program should stay attached. A
/// <see cref="TcAttachMechanism.Tcx"/> attachment that becomes unreachable is detached
/// when the garbage collector finalizes its handle. A <see cref="TcAttachMechanism.Netlink"/>
/// one is the opposite: if it is never disposed, the filter stays on the interface.
/// Disposing deletes only nBPF's filter; the clsact qdisc stays, since other filters may
/// hang off it.
/// </remarks>
public sealed class TcAttachment : BpfAttachment
{
    private const int EPERM = 1, ENOENT = 2, ENODEV = 19, EEXIST = 17, EINVAL = 22, EOPNOTSUPP = 95;

    private readonly BpfLinkHandle? _link;
    private readonly TcNetlink.Filter _filter;
    private bool _detached;

    /// <summary>The interface's index.</summary>
    public int InterfaceIndex { get; }

    /// <summary>The interface's name, e.g. "eth0".</summary>
    public string InterfaceName { get; }

    /// <summary>Which of the interface's traffic the program sees.</summary>
    public TcAttachType AttachType { get; }

    /// <summary>How the program was attached: never <see cref="TcAttachMechanism.Auto"/>.</summary>
    public TcAttachMechanism Mechanism { get; }

    /// <summary>True for a TCX link, which the kernel detaches when this process exits;
    /// false for a netlink filter, which outlives it.</summary>
    public override bool DetachesOnProcessExit => Mechanism == TcAttachMechanism.Tcx && PinnedPath is null;

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        $"This tc program is a cls_bpf filter added over netlink, which is no bpf_link and has nothing to pin: the filter belongs to {InterfaceName} and " +
        "already outlives this process (Dispose, or `tc filter del`, removes it). TcAttachMechanism.Tcx (Linux 6.6) gives a link to pin.";

    private TcAttachment(
        int interfaceIndex, string interfaceName, TcAttachType attachType, TcAttachMechanism mechanism,
        BpfLinkHandle? link, TcNetlink.Filter filter)
    {
        InterfaceIndex = interfaceIndex;
        InterfaceName = interfaceName;
        AttachType = attachType;
        Mechanism = mechanism;
        _link = link;
        _filter = filter;
    }

    internal static TcAttachment Attach(
        BpfProgram program, int interfaceIndex, TcAttachType attachType, TcAttachMechanism mechanism, BpfAttachOrder? order = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.SchedCls)
            throw new ArgumentException(
                $"Only tc (SchedCls) programs can be attached to an interface's tc hook; this one is {program.Type}.",
                nameof(program));
        if (!Enum.IsDefined(attachType))
            throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not a tc attach type.");
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a tc attach mechanism.");
        // A netlink filter's place is its priority, which the kernel picks: it has none of these.
        if (order is not null && order != BpfAttachOrder.Last && mechanism == TcAttachMechanism.Netlink)
            throw new ArgumentException("A netlink filter takes no place among TCX programs: only a TCX link is ordered.", nameof(order));

        // Checked first, so that an EINVAL from BPF_LINK_CREATE below can only mean the
        // kernel has no TCX, not that the interface doesn't exist.
        string name = NetworkInterfaces.NameOf(interfaceIndex);
        string target = $"{name} {attachType.ToString().ToLowerInvariant()}";

        if (mechanism != TcAttachMechanism.Netlink)
        {
            var tcxType = attachType == TcAttachType.Ingress ? BpfAttachType.TcxIngress : BpfAttachType.TcxEgress;
            int result = BpfAttachOrder.TryCreateLink(program.Handle, interfaceIndex, tcxType, order);
            if (result >= 0)
            {
                var link = new BpfLinkHandle();
                link.SetFd(result);
                return new TcAttachment(interfaceIndex, name, attachType, TcAttachMechanism.Tcx, link, default);
            }

            int errno = -result;
            // Before 6.6 (and before 5.7, with no BPF_LINK_CREATE at all) the kernel answers EINVAL. One with TCX that says it has another reason.
            if (errno != EINVAL || KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.Tcx))
            {
                if (order is not null && BpfAttachOrder.Refusal(errno) is { } reason)
                    throw new BpfException($"BPF_LINK_CREATE on {target} failed with errno {errno}: {reason}", errno);
                throw AttachError("BPF_LINK_CREATE", errno, null, target);
            }

            // There is no order to keep on a kernel that has no TCX, so asking for one is asking for TCX.
            if (mechanism == TcAttachMechanism.Tcx || (order is not null && order != BpfAttachOrder.Last))
                throw KernelFeatureCatalog.Unsupported(BpfAttachFeature.Tcx, errno);
            // Fall back to clsact + cls_bpf.
        }

        // The hook: a clsact qdisc. Already there (EEXIST) is as good as created.
        uint sequence = RtNetlink.NextSequence();
        var (qdiscAck, _) = RtNetlink.Request(TcNetlink.EncodeAddClsact(sequence, interfaceIndex), sequence, "RTM_NEWQDISC");
        if (qdiscAck.Errno != 0 && qdiscAck.Errno != EEXIST)
            throw AttachError("RTM_NEWQDISC (clsact)", qdiscAck.Errno, qdiscAck.Message, target,
                ENOENT, "the clsact qdisc (CONFIG_NET_SCH_INGRESS)");

        uint parent = Parent(attachType);
        sequence = RtNetlink.NextSequence();
        var (filterAck, echo) = RtNetlink.Request(
            TcNetlink.EncodeAddBpfFilter(sequence, interfaceIndex, parent, program.Handle.Fd),
            sequence, "RTM_NEWTFILTER", echoType: TcNetlink.RTM_NEWTFILTER);
        if (filterAck.Errno != 0)
            throw AttachError("RTM_NEWTFILTER (cls_bpf)", filterAck.Errno, filterAck.Message, target,
                ENOENT, "the cls_bpf classifier (CONFIG_NET_CLS_BPF)");
        if (echo is null)
            throw new BpfException(
                $"The kernel added the tc filter on {target} but didn't echo it back, so its handle " +
                "is unknown and it can't be deleted later. Remove it with `tc filter del`.", errno: 0);

        if (mechanism == TcAttachMechanism.Auto)
            program.Report(BpfFallbackKind.NetlinkAttach,
                $"{program.Described} is attached to {target} as a netlink cls_bpf filter, not with a TCX bpf_link, which this kernel does not have " +
                "(Linux 6.6): the filter stays on the interface if this process ends without deleting it.");

        return new TcAttachment(interfaceIndex, name, attachType, TcAttachMechanism.Netlink, null,
            TcNetlink.ParseFilter(echo));
    }

    /// <summary>A link is asked what it holds; a netlink filter is looked for on the interface.</summary>
    public override BpfAttachmentState QueryState()
    {
        if (_detached)
            return BpfAttachmentState.Detached;
        if (_link is not null)
            return LinkState(_link);

        InterfaceAttachments there;
        try
        {
            there = InterfaceAttachments.Query(InterfaceIndex);
        }
        catch (ArgumentException)
        {
            return BpfAttachmentState.Detached; // the interface is gone
        }

        var hook = AttachType == TcAttachType.Ingress ? there.Ingress : there.Egress;
        return hook.Filters.Any(f => f.ProgramId == ProgramId && f.Priority == _filter.Priority && f.Handle == _filter.Handle)
            ? BpfAttachmentState.Attached
            : BpfAttachmentState.Detached;
    }

    /// <summary>The direction a tc section names, as libbpf reads them: <c>tc/ingress</c>,
    /// <c>tc/egress</c>, <c>tcx/ingress</c> or <c>tcx/egress</c>. Plain <c>tc</c> and
    /// <c>classifier</c> sections name none.</summary>
    internal static TcAttachType ParseSection(string sectionName) => sectionName switch
    {
        "tc/ingress" or "tcx/ingress" => TcAttachType.Ingress,
        "tc/egress" or "tcx/egress" => TcAttachType.Egress,
        _ => throw new InvalidOperationException(
            $"Section '{sectionName}' doesn't name a tc direction; expected 'tc/ingress', 'tc/egress', " +
            "'tcx/ingress' or 'tcx/egress'. Pass the attach type to AttachTc instead."),
    };

    /// <summary>Replaces the program with <paramref name="program"/> in one step: in the TCX link, or in the cls_bpf filter.</summary>
    public override void Update(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.SchedCls)
            throw new ArgumentException(
                $"Only tc (SchedCls) programs can be attached to an interface's tc hook; this one is {program.Type}.", nameof(program));
        ObjectDisposedException.ThrowIf(_detached, this);
        if (_link is not null)
        {
            base.Update(program);
            return;
        }

        uint sequence = RtNetlink.NextSequence();
        var (ack, _) = RtNetlink.Request(
            TcNetlink.EncodeReplaceBpfFilter(sequence, InterfaceIndex, Parent(AttachType), _filter, program.Handle.Fd),
            sequence, "RTM_NEWTFILTER");
        if (ack.Errno == ENOENT)
            throw new BpfException($"Replacing the tc program on {InterfaceName} failed: nBPF's filter is gone.", ack.Errno);
        if (ack.Errno != 0)
            throw AttachError("RTM_NEWTFILTER (cls_bpf)", ack.Errno, ack.Message, $"{InterfaceName} {AttachType.ToString().ToLowerInvariant()}");
        ProgramId = AttachmentOrigin.IdOf(program);
    }

    /// <summary>Detaches the program: closes the TCX link, or deletes nBPF's filter.
    /// A filter that is already gone (the interface disappeared, or someone deleted it)
    /// is not an error. The filter is found by the handle and priority the kernel gave it
    /// when it was attached, as libbpf's <c>bpf_tc_detach</c> finds one: a filter someone
    /// else has put in that place since is the one deleted. A TCX link has no such place to lose.</summary>
    /// <exception cref="BpfException">The netlink delete failed. The attachment is unchanged;
    /// calling <see cref="Dispose"/> again retries.</exception>
    public override void Dispose()
    {
        if (_detached)
            return;

        if (_link is not null)
        {
            _link.Dispose();
            _detached = true;
            return;
        }

        uint sequence = RtNetlink.NextSequence();
        var (ack, _) = RtNetlink.Request(
            TcNetlink.EncodeDeleteFilter(sequence, InterfaceIndex, Parent(AttachType), _filter),
            sequence, "RTM_DELTFILTER");
        if (ack.Errno != 0 && ack.Errno is not (ENOENT or ENODEV or EINVAL))
            throw new BpfException(
                $"Deleting nBPF's tc filter from {InterfaceName} failed with errno {ack.Errno}" +
                (ack.Message is null ? "." : $": {ack.Message}.") +
                " It is still attached; netlink tc filters outlive the process.",
                ack.Errno);
        _detached = true;
    }

    private static uint Parent(TcAttachType attachType)
        => attachType == TcAttachType.Ingress ? TcNetlink.IngressParent : TcNetlink.EgressParent;

    private static BpfException AttachError(
        string operation, int errno, string? kernelMessage, string target,
        int missingErrno = -1, string? missingFeature = null)
    {
        string kernel = kernelMessage is null ? "" : $" The kernel says: {kernelMessage}.";
        if (errno == missingErrno && missingFeature is not null)
            return new BpfFeatureUnsupportedException($"{missingFeature}, needed for the netlink tc fallback", errno);
        return errno switch
        {
            EPERM => new BpfPermissionException(
                operation, errno, $"Attaching tc programs needs CAP_NET_ADMIN, plus CAP_BPF (5.8+) or CAP_SYS_ADMIN.{kernel}"),
            EOPNOTSUPP => new BpfException(
                $"{operation} failed: {target} doesn't support tc programs.{kernel}", errno),
            ENODEV => new BpfException($"{operation} failed: interface {target} went away.{kernel}", errno),
            _ => new BpfException($"{operation} on {target} failed with errno {errno}.{kernel}", errno),
        };
    }
}
