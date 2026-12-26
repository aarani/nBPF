using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>How a program is attached to a sockmap or to a network namespace's flow dissector.</summary>
public enum TargetAttachMechanism
{
    /// <summary>A bpf_link where the kernel has one for the target, BPF_PROG_ATTACH otherwise.</summary>
    Auto = 0,

    /// <summary>A bpf_link: detached when this process exits unless it is pinned.</summary>
    Link,

    /// <summary>BPF_PROG_ATTACH: the attachment belongs to the target, not the process, until it is detached or the target is gone.</summary>
    ProgAttach,
}

/// <summary>Which part of a sockmap an sk_skb program is, for one whose section does not say.</summary>
public enum SockMapAttachType
{
    /// <summary>Splits a socket's stream into messages (<c>BPF_SK_SKB_STREAM_PARSER</c>).</summary>
    StreamParser = (int)BpfAttachType.SkSkbStreamParser,

    /// <summary>Decides what happens to each message of the stream parser (<c>BPF_SK_SKB_STREAM_VERDICT</c>).</summary>
    StreamVerdict = (int)BpfAttachType.SkSkbStreamVerdict,

    /// <summary>Decides what happens to what a socket receives, with no parser (<c>BPF_SK_SKB_VERDICT</c>, Linux 5.13).</summary>
    Verdict = (int)BpfAttachType.SkSkbVerdict,
}

/// <summary>
/// A program attached to something that is named by a file descriptor: a sockmap or sockhash (sk_msg and sk_skb), a network namespace (flow dissector and
/// sk_lookup), or a lirc device (lirc_mode2). <see cref="Dispose"/> detaches it, unless it is a pinned link.
/// </summary>
/// <remarks>
/// <para>
/// <c>BPF_PROG_ATTACH</c> is not exclusive everywhere. On a sockmap or sockhash it replaces whatever program is in that part, without saying so (a bpf_link
/// holding the part refuses it, EBUSY), and a bpf_link created over a program attached this way replaces that too. A flow dissector attached this way
/// replaces the previous one from Linux 5.8 (before, a second one is refused). A lirc device runs up to 64 programs side by side.
/// </para>
/// <para>
/// <see cref="Dispose"/> detaches this program and no other: one that has taken its place stays, and nothing puts a replaced one back. Except before
/// Linux 5.8 on a sockmap and on a flow dissector, where the kernel ignores which program it is told to detach and removes whatever is in that place.
/// </para>
/// </remarks>
public sealed class TargetAttachment : BpfAttachment
{
    private const int EPERM = 1, E2BIG = 7, EBADF = 9, ENODEV = 19, EBUSY = 16, EEXIST = 17, EINVAL = 22, EOPNOTSUPP = 95;

    private readonly BpfLinkHandle? _link;
    // For BPF_PROG_ATTACH only: detaching needs the target and the program, which are held open for that.
    private readonly IDisposable? _target;
    private readonly int _targetFd;
    private readonly BpfProgHandle? _program;
    private readonly BpfAttachType _attachType;
    private bool _detached;

    /// <summary>What the program is attached to, as it was named.</summary>
    public string Target { get; }

    /// <summary>How the program was attached: never <see cref="TargetAttachMechanism.Auto"/>.</summary>
    public TargetAttachMechanism Mechanism { get; }

    public override bool DetachesOnProcessExit => Mechanism == TargetAttachMechanism.Link && PinnedPath is null;

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        $"This program was attached with BPF_PROG_ATTACH, which is no bpf_link and has nothing to pin: the attachment belongs to {Target} and already " +
        "outlives this process (Dispose removes it).";

    private TargetAttachment(string target, TargetAttachMechanism mechanism, BpfLinkHandle? link, IDisposable? held, int targetFd, BpfProgHandle? program, BpfAttachType attachType)
    {
        Target = target;
        Mechanism = mechanism;
        _link = link;
        _target = held;
        _targetFd = targetFd;
        _program = program;
        _attachType = attachType;
    }

    /// <summary>
    /// Attaches <paramref name="program"/> to the object <paramref name="targetFd"/> names. <paramref name="held"/> keeps that descriptor open and is disposed
    /// with the attachment, or here if there is none. <paramref name="linkSince"/> is null where the kernel has no link for the target, and
    /// <paramref name="progAttach"/> false where it has nothing else. <paramref name="progAttachTargetFd"/> is what BPF_PROG_ATTACH takes as the target, when
    /// it is not <paramref name="targetFd"/>.
    /// </summary>
    internal static TargetAttachment Attach(
        BpfProgram program, int targetFd, IDisposable? held, string target, BpfAttachType attachType,
        TargetAttachMechanism mechanism, string? linkSince, bool progAttach, int? progAttachTargetFd = null)
    {
        bool keep = false;
        try
        {
            // Inside the try, so that what is held for the target is given back when the arguments are refused.
            if (!Enum.IsDefined(mechanism))
                throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not an attach mechanism.");
            if (mechanism == TargetAttachMechanism.ProgAttach && !progAttach)
                throw new ArgumentException($"A {program.Type} program attaches only through a bpf_link.", nameof(mechanism));
            if (mechanism == TargetAttachMechanism.Link && linkSince is null)
                throw new ArgumentException($"A {program.Type} program has no bpf_link to attach with; use TargetAttachMechanism.ProgAttach.", nameof(mechanism));

            if (mechanism != TargetAttachMechanism.ProgAttach && linkSince is not null)
            {
                int result = BpfSyscall.TryCreateLink(program.Handle, (uint)targetFd, attachType, flags: 0);
                if (result >= 0)
                {
                    var link = new BpfLinkHandle();
                    link.SetFd(result);
                    return new TargetAttachment(target, TargetAttachMechanism.Link, link, null, 0, null, attachType);
                }

                int errno = -result;
                if (errno != EINVAL)
                    throw Error("BPF_LINK_CREATE", errno, target, attachType);
                // EINVAL is what a kernel without the link says, and also what one with it says of a wrong target.
                if (mechanism == TargetAttachMechanism.Link || !progAttach)
                    throw LinkRefusal(AskWithoutTarget(program.Handle, attachType), target, attachType, linkSince);
                // A kernel with no link for this target: fall back.
            }

            int fd = progAttachTargetFd ?? targetFd;
            int attached = BpfSyscall.TryProgAttach(fd, program.Handle, attachType, flags: 0);
            if (attached < 0)
                throw Error("BPF_PROG_ATTACH", -attached, target, attachType);

            bool added = false;
            program.Handle.DangerousAddRef(ref added);
            keep = true;
            return new TargetAttachment(target, TargetAttachMechanism.ProgAttach, null, held, fd, program.Handle, attachType);
        }
        finally
        {
            // A link holds its target itself.
            if (!keep)
                held?.Dispose();
        }
    }

    /// <summary>
    /// BPF_LINK_CREATE once more, for the same program and attach type but no target (-1 is no descriptor): a kernel with a link for it gets as far as
    /// looking the target up and says EBADF, one without refuses the request with EINVAL. The kernel is asked, not its release number: a distribution's
    /// kernel may have a link that upstream's of that number does not.
    /// </summary>
    private static int AskWithoutTarget(BpfProgHandle program, BpfAttachType attachType)
    {
        int result = BpfSyscall.TryCreateLink(program, uint.MaxValue, attachType, flags: 0);
        if (result >= 0)
            BpfFdHandle.CloseFd(result);
        return result;
    }

    /// <summary>
    /// What an EINVAL of BPF_LINK_CREATE on <paramref name="target"/> means, given what the kernel answered to <see cref="AskWithoutTarget"/>: that it has
    /// no such link (which <paramref name="linkSince"/> added upstream), or that the target is wrong.
    /// </summary>
    internal static BpfException LinkRefusal(int withoutTarget, string target, BpfAttachType attachType, string linkSince)
    {
        const string operation = "BPF_LINK_CREATE";
        // EPERM and the like say nothing about the link.
        KernelFeatures.RequireAnswer(withoutTarget, operation);
        return withoutTarget == -EINVAL
            ? new BpfFeatureUnsupportedException($"a bpf_link for {attachType} on {target}", linkSince, EINVAL)
            : Error(operation, EINVAL, target, attachType);
    }

    /// <summary>What an errno of attaching means for this kind of target (sock_map.c, net_namespace.c, bpf-lirc.c).</summary>
    private static BpfException Error(string operation, int errno, string target, BpfAttachType attachType)
    {
        if (errno == EPERM)
            return new BpfPermissionException(operation, errno, $"Attaching to {target} needs CAP_NET_ADMIN and CAP_BPF, or CAP_SYS_ADMIN.");

        var reason = attachType switch
        {
            BpfAttachType.SkMsgVerdict or BpfAttachType.SkSkbStreamParser or BpfAttachType.SkSkbStreamVerdict or BpfAttachType.SkSkbVerdict => errno switch
            {
                EBUSY => $"something on {target} excludes this program: a bpf_link holds this part (only that link replaces its program), or, for a verdict " +
                    "program, there is one of the other kind (sk_skb/stream_verdict and sk_skb/verdict exclude each other).",
                EBADF or EINVAL or EOPNOTSUPP => $"{target} is not a sockmap or sockhash, or this kernel's sockmaps have no such part (sk_skb/verdict is from Linux 5.13).",
                _ => null,
            },
            BpfAttachType.FlowDissector => errno switch
            {
                E2BIG => $"a bpf_link has a flow dissector on {target} already, and it takes one.",
                EEXIST => $"{target} has a flow dissector that this one does not replace (one attached the other way, by BPF_PROG_ATTACH or a bpf_link; before " +
                    "Linux 5.8, any), or the initial network namespace has one, which rules out one in any other.",
                EINVAL when operation == "BPF_PROG_ATTACH" => $"this program is the flow dissector of {target} already.",
                EBADF or EINVAL => $"{target} is not a network namespace.",
                _ => null,
            },
            BpfAttachType.SkLookup => errno switch
            {
                E2BIG => $"{target} has 64 sk_lookup links, as many as a network namespace takes.",
                EBADF or EINVAL => $"{target} is not a network namespace.",
                _ => null,
            },
            BpfAttachType.LircMode2 => errno switch
            {
                E2BIG => $"{target} has 64 programs, as many as a lirc device takes.",
                EEXIST => $"this program is attached to {target} already.",
                EBADF or EINVAL or ENODEV => $"{target} is not a lirc device that gives raw samples.",
                _ => null,
            },
            _ => null,
        };
        return reason is null ? BpfSyscall.TranslateError(errno, operation) : new BpfException($"{operation} failed with errno {errno}: {reason}", errno);
    }

    /// <summary>Detaches the program (a pinned link stays). See the class's remarks for what is detached when another program has taken its place.</summary>
    public override void Dispose()
    {
        if (_detached)
            return;
        _detached = true;
        _link?.Dispose();
        if (_program is not null)
        {
            // ENOENT and the like: what it was attached to is gone, or another program has its place.
            BpfSyscall.TryProgDetach(_targetFd, _program, _attachType);
            _program.DangerousRelease();
        }

        _target?.Dispose();
    }
}
