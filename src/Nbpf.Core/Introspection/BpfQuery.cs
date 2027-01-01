using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// Asks the kernel what is attached (<c>BPF_PROG_QUERY</c>, CAP_NET_ADMIN): every hook the command serves, whoever attached it. What is attached to a
/// network interface, netlink's filters and XDP included, is <see cref="InterfaceAttachments"/>.
/// </summary>
public static class BpfQuery
{
    private const int EPERM = 1, EBADF = 9, ENXIO = 6, EACCES = 13, ENODEV = 19, EINVAL = 22, ENOSPC = 28, EOPNOTSUPP = 95;

    /// <summary>
    /// The programs attached to the cgroup at <paramref name="cgroupPath"/> for one hook (Linux 4.15), or, with <paramref name="effective"/>, every
    /// program that runs for its processes at that hook, the ones attached to its parents included.
    /// </summary>
    public static BpfProgramQueryResult Cgroup(string cgroupPath, CgroupAttachType attachType, bool effective = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(cgroupPath);
        if (!Enum.IsDefined(attachType))
            throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not a cgroup attach type.");
        using var cgroup = CgroupAttachment.OpenCgroup(cgroupPath);
        var type = (BpfAttachType)(uint)attachType;
        return Query(
            (uint)cgroup.Fd, type, $"cgroup {cgroupPath}", effective ? 1u : 0u,
            // The LSM hooks of a cgroup are listed together, each program with its own flags, which the kernel only gives with their ids.
            programFlags: attachType == CgroupAttachType.LsmCgroup && !effective,
            links: false,
            unsupported: CgroupAttachment.HookSince(attachType) is { } since ? ($"the {attachType} cgroup hook", since) : null);
    }

    /// <summary>The flow dissector of a network namespace (Linux 5.0): this process's unless <paramref name="networkNamespacePath"/> names another.</summary>
    public static BpfProgramQueryResult FlowDissector(string? networkNamespacePath = null) =>
        NetworkNamespace(networkNamespacePath, BpfAttachType.FlowDissector, null);

    /// <summary>The sk_lookup programs of a network namespace (Linux 5.9): this process's unless <paramref name="networkNamespacePath"/> names another.</summary>
    public static BpfProgramQueryResult SkLookup(string? networkNamespacePath = null) =>
        NetworkNamespace(networkNamespacePath, BpfAttachType.SkLookup, ("querying sk_lookup programs", "5.9"));

    /// <summary>The <c>sk_msg</c> program of a sockmap or sockhash (Linux 5.18).</summary>
    public static BpfProgramQueryResult SkMsg(BpfMapHandle sockMap) => SockMap(sockMap, BpfAttachType.SkMsgVerdict);

    /// <summary>The <c>sk_skb</c> program of one part of a sockmap or sockhash (Linux 5.18).</summary>
    public static BpfProgramQueryResult SkSkb(BpfMapHandle sockMap, SockMapAttachType part)
    {
        if (!Enum.IsDefined(part))
            throw new ArgumentOutOfRangeException(nameof(part), part, "Not a part of a sockmap an sk_skb program can be.");
        return SockMap(sockMap, (BpfAttachType)part);
    }

    private static BpfProgramQueryResult SockMap(BpfMapHandle sockMap, BpfAttachType type)
    {
        ArgumentNullException.ThrowIfNull(sockMap);
        bool added = false;
        sockMap.DangerousAddRef(ref added);
        try
        {
            return Query((uint)sockMap.Fd, type, "the sockmap", 0, programFlags: false, links: false, ("querying a sockmap's programs", "5.18"));
        }
        finally
        {
            sockMap.DangerousRelease();
        }
    }

    /// <summary>The decoders of a lirc device (<c>/dev/lirc0</c>, Linux 4.18).</summary>
    public static BpfProgramQueryResult Lirc(string devicePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(devicePath);
        using var device = File.OpenHandle(devicePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Query((uint)device.DangerousGetHandle(), BpfAttachType.LircMode2, devicePath, 0, programFlags: false, links: false, null);
    }

    /// <summary>The TCX programs of an interface's ingress or egress (Linux 6.6). Its netlink filters are not among them: see <see cref="InterfaceAttachments"/>.</summary>
    public static BpfProgramQueryResult Tcx(int interfaceIndex, TcAttachType direction)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not a tc attach type.");
        string name = NetworkInterfaces.NameOf(interfaceIndex);
        return Query(
            (uint)interfaceIndex, direction == TcAttachType.Ingress ? BpfAttachType.TcxIngress : BpfAttachType.TcxEgress, name, 0,
            programFlags: false, links: true, unsupported: null, feature: BpfAttachFeature.Tcx);
    }

    /// <summary>The TCX programs of the named interface; see <see cref="Tcx(int, TcAttachType)"/>.</summary>
    public static BpfProgramQueryResult Tcx(string interfaceName, TcAttachType direction) => Tcx(NetworkInterfaces.IndexOf(interfaceName), direction);

    /// <summary>
    /// The programs of one end of a netkit pair (Linux 6.7). The kernel is asked through the primary device, whose index <paramref name="interfaceIndex"/>
    /// is, for either end.
    /// </summary>
    /// <exception cref="BpfException">The interface is no netkit device, or is the peer of its pair.</exception>
    public static BpfProgramQueryResult Netkit(int interfaceIndex, NetkitAttachType end)
    {
        if (!Enum.IsDefined(end))
            throw new ArgumentOutOfRangeException(nameof(end), end, "Not an end of a netkit pair.");
        string name = NetworkInterfaces.NameOf(interfaceIndex);
        return Query(
            (uint)interfaceIndex, end == NetkitAttachType.Primary ? BpfAttachType.NetkitPrimary : BpfAttachType.NetkitPeer, name, 0,
            programFlags: false, links: true, unsupported: ("netkit (BPF_PROG_QUERY with BPF_NETKIT_PRIMARY/PEER, CONFIG_NETKIT)", "6.7"));
    }

    /// <summary>The programs of one end of the pair whose primary is the named interface; see <see cref="Netkit(int, NetkitAttachType)"/>.</summary>
    public static BpfProgramQueryResult Netkit(string interfaceName, NetkitAttachType end) => Netkit(NetworkInterfaces.IndexOf(interfaceName), end);

    /// <summary>
    /// The ids of the programs at a hook of what <paramref name="target"/> names, or null where the kernel cannot be asked about the hook (a sockmap's,
    /// before 5.18).
    /// </summary>
    internal static IReadOnlyList<uint>? TryProgramIds(uint target, BpfAttachType type)
    {
        try
        {
            return Query(target, type, "the attachment's target", 0, programFlags: false, links: false, unsupported: ("querying this hook", "5.18"))
                .Programs.Select(p => p.ProgramId).ToArray();
        }
        catch (BpfFeatureUnsupportedException)
        {
            return null;
        }
    }

    private static BpfProgramQueryResult NetworkNamespace(string? path, BpfAttachType type, (string, string)? unsupported)
    {
        var target = path ?? "/proc/self/ns/net";
        using var handle = File.OpenHandle(target);
        return Query((uint)handle.DangerousGetHandle(), type, $"the network namespace {target}", 0, programFlags: false, links: false, unsupported);
    }

    /// <summary>
    /// The query, asked first for how many there are and then for that many, again if more came meanwhile. <paramref name="target"/> is a
    /// descriptor or an interface index, by the hook.
    /// </summary>
    private static unsafe BpfProgramQueryResult Query(
        uint target, BpfAttachType type, string what, uint queryFlags, bool programFlags, bool links,
        (string Feature, string Since)? unsupported, BpfAttachFeature? feature = null)
    {
        var attr = new KernelProgQueryAttr { TargetFd = target, AttachType = (uint)type, QueryFlags = queryFlags };
        int result = BpfSyscall.TryProgQuery(ref attr);
        if (result < 0)
            throw Error(-result, type, what, unsupported, feature);

        while (attr.ProgCnt > 0)
        {
            // Room for a few more than there were, for a program attached between the two requests.
            var ids = new uint[attr.ProgCnt + 4];
            var linkIds = links ? new uint[ids.Length] : [];
            var flags = programFlags ? new uint[ids.Length] : [];
            fixed (uint* idsInto = ids)
            fixed (uint* linksInto = linkIds)
            fixed (uint* flagsInto = flags)
            {
                attr = new KernelProgQueryAttr
                {
                    TargetFd = target, AttachType = (uint)type, QueryFlags = queryFlags, ProgCnt = (uint)ids.Length,
                    ProgIds = (ulong)idsInto, LinkIds = (ulong)linksInto, ProgAttachFlags = (ulong)flagsInto,
                };
                result = BpfSyscall.TryProgQuery(ref attr);
            }

            if (result == -ENOSPC)
                continue;
            if (result < 0)
                throw Error(-result, type, what, unsupported, feature);

            var programs = new BpfAttachedProgram[Math.Min(attr.ProgCnt, (uint)ids.Length)];
            for (int i = 0; i < programs.Length; i++)
                programs[i] = new BpfAttachedProgram(ids[i], links ? linkIds[i] : 0, programFlags ? flags[i] : 0);
            return new BpfProgramQueryResult(type, programs, attr.AttachFlags, attr.Revision);
        }

        return new BpfProgramQueryResult(type, [], attr.AttachFlags, attr.Revision);
    }

    private static BpfException Error(int errno, BpfAttachType type, string what, (string Feature, string Since)? unsupported, BpfAttachFeature? feature)
    {
        var operation = $"BPF_PROG_QUERY ({type}, {what})";
        if (errno == EPERM)
            return new BpfPermissionException(operation, errno, "Asking what is attached needs CAP_NET_ADMIN.");
        // EINVAL is what a kernel says of a hook it cannot be asked about, one it does not have yet included.
        if (errno == EINVAL && feature is { } probed && !KernelFeatures.Running.HasAttachFeature(probed))
            return KernelFeatureCatalog.Unsupported(probed, errno);
        if (errno == EINVAL && unsupported is { } missing)
            return new BpfFeatureUnsupportedException(missing.Feature, missing.Since, errno);
        var reason = type switch
        {
            BpfAttachType.NetkitPrimary or BpfAttachType.NetkitPeer when errno == ENXIO => $"{what} is not a netkit device.",
            BpfAttachType.NetkitPrimary or BpfAttachType.NetkitPeer when errno == EACCES =>
                $"{what} is the peer of a netkit pair: ask through the primary device, in the network namespace it is in.",
            BpfAttachType.NetkitPrimary or BpfAttachType.NetkitPeer or BpfAttachType.TcxIngress or BpfAttachType.TcxEgress when errno == ENODEV =>
                $"interface {what} went away.",
            BpfAttachType.SkMsgVerdict or BpfAttachType.SkSkbStreamParser or BpfAttachType.SkSkbStreamVerdict or BpfAttachType.SkSkbVerdict
                when errno is EBADF or EOPNOTSUPP => $"{what} is not a sockmap or sockhash.",
            _ => null,
        };
        return reason is null
            ? BpfSyscall.TranslateError(errno, operation)
            : new BpfException($"{operation} failed with errno {errno}: {reason}", errno);
    }
}
