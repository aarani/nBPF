using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>The protocol family of a netfilter hook (NFPROTO_*).</summary>
public enum NetfilterFamily : uint
{
    IPv4 = 2,
    IPv6 = 10,
}

/// <summary>A netfilter hook of the IP stack (NF_INET_*).</summary>
public enum NetfilterHook : uint
{
    PreRouting = 0,
    LocalIn = 1,
    Forward = 2,
    LocalOut = 3,
    PostRouting = 4,
}

/// <summary>A netfilter program on a hook of the current network namespace (a bpf_link, Linux 6.4). <see cref="Dispose"/> detaches it.</summary>
public sealed class NetfilterAttachment : BpfAttachment
{
    private const uint BPF_F_NETFILTER_IP_DEFRAG = 1;
    private const int EPERM = 1, EBUSY = 16, EINVAL = 22, EOPNOTSUPP = 95;

    private readonly BpfLinkHandle _link;

    public NetfilterFamily Family { get; }

    public NetfilterHook Hook { get; }

    /// <summary>Lower runs first, among the netfilter programs and the netfilter modules of the hook.</summary>
    public int Priority { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable => "";

    private NetfilterAttachment(BpfLinkHandle link, NetfilterFamily family, NetfilterHook hook, int priority)
    {
        _link = link;
        Family = family;
        Hook = hook;
        Priority = priority;
    }

    internal static NetfilterAttachment Attach(BpfProgram program, NetfilterFamily family, NetfilterHook hook, int priority, bool defragment)
    {
        if (!Enum.IsDefined(family))
            throw new ArgumentOutOfRangeException(nameof(family), family, "Not a netfilter family a BPF program can hook.");
        if (!Enum.IsDefined(hook))
            throw new ArgumentOutOfRangeException(nameof(hook), hook, "Not a netfilter hook.");

        int result = BpfSyscall.TryCreateNetfilterLink(program.Handle, (uint)family, (uint)hook, priority, defragment ? BPF_F_NETFILTER_IP_DEFRAG : 0);
        if (result >= 0)
        {
            var link = new BpfLinkHandle();
            link.SetFd(result);
            return new NetfilterAttachment(link, family, hook, priority);
        }

        int errno = -result;
        throw errno switch
        {
            EPERM => new BpfPermissionException("BPF_LINK_CREATE", errno, "Attaching a netfilter program needs CAP_NET_ADMIN."),
            EBUSY => new BpfException($"BPF_LINK_CREATE failed: the {family} {hook} hook has a BPF program at priority {priority} already.", errno),
            EOPNOTSUPP when defragment => new BpfFeatureUnsupportedException("IP defragmentation for netfilter programs", "6.6", errno),
            EINVAL => new BpfException(
                $"BPF_LINK_CREATE failed with EINVAL for the {family} {hook} hook at priority {priority}: netfilter links are from Linux 6.4; the priority may not be " +
                "the lowest or highest an int has, and defragmentation is for priorities above -400.", errno),
            _ => BpfSyscall.TranslateError(errno, "BPF_LINK_CREATE"),
        };
    }

    public override void Dispose() => _link.Dispose();
}
