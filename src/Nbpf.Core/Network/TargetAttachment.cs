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

/// <summary>
/// A program attached to something that is named by a file descriptor: a sockmap or sockhash (sk_msg and sk_skb), a network namespace (flow dissector and
/// sk_lookup), or a lirc device (lirc_mode2). <see cref="Dispose"/> detaches it, unless it is a pinned link.
/// </summary>
public sealed class TargetAttachment : BpfAttachment
{
    private const int EPERM = 1, E2BIG = 7, EBADF = 9, EBUSY = 16, EEXIST = 17, EINVAL = 22, EOPNOTSUPP = 95;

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
    /// with the attachment. <paramref name="linkSince"/> is null where the kernel has no link for the target, and <paramref name="progAttach"/> false where it has
    /// nothing else. <paramref name="progAttachTargetFd"/> is what BPF_PROG_ATTACH takes as the target, when it is not <paramref name="targetFd"/>.
    /// </summary>
    internal static TargetAttachment Attach(
        BpfProgram program, int targetFd, IDisposable? held, string target, BpfAttachType attachType,
        TargetAttachMechanism mechanism, string? linkSince, bool progAttach, int? progAttachTargetFd = null)
    {
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not an attach mechanism.");
        if (mechanism == TargetAttachMechanism.ProgAttach && !progAttach)
            throw new ArgumentException($"A {program.Type} program attaches only through a bpf_link.", nameof(mechanism));
        if (mechanism == TargetAttachMechanism.Link && linkSince is null)
            throw new ArgumentException($"A {program.Type} program has no bpf_link to attach with; use TargetAttachMechanism.ProgAttach.", nameof(mechanism));

        bool keep = false;
        try
        {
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
                if (errno == EINVAL && (mechanism == TargetAttachMechanism.Link || !progAttach))
                    throw new BpfFeatureUnsupportedException($"a bpf_link for {attachType} on {target}", linkSince, errno);
                if (errno != EINVAL)
                    throw Error("BPF_LINK_CREATE", errno, target);
                // A kernel with no link for this target: fall back.
            }

            int fd = progAttachTargetFd ?? targetFd;
            int attached = BpfSyscall.TryProgAttach(fd, program.Handle, attachType, flags: 0);
            if (attached < 0)
                throw Error("BPF_PROG_ATTACH", -attached, target);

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

    private static BpfException Error(string operation, int errno, string target) => errno switch
    {
        EPERM => new BpfPermissionException(operation, errno, $"Attaching to {target} needs CAP_NET_ADMIN and CAP_BPF, or CAP_SYS_ADMIN."),
        EEXIST or EBUSY or E2BIG => new BpfException($"{operation} failed: a program is attached to {target} already, and it takes no other.", errno),
        EBADF or EINVAL or EOPNOTSUPP => new BpfException($"{operation} failed with errno {errno}: {target} is not something this program can be attached to on this kernel.", errno),
        _ => BpfSyscall.TranslateError(errno, operation),
    };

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
