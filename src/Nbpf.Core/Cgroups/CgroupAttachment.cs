using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// The cgroup hook a program runs at (enum bpf_attach_type). Each one takes one program
/// type: <see cref="CgroupAttachment.ProgramTypeFor"/> says which. A hook newer than Linux 5.4 says the release that added it,
/// and loading a program for it on an older kernel says so too.
/// </summary>
public enum CgroupAttachType : uint
{
    /// <summary>BPF_CGROUP_INET_INGRESS (cgroup_skb): packets the cgroup's sockets receive.</summary>
    InetIngress = 0,

    /// <summary>BPF_CGROUP_INET_EGRESS (cgroup_skb): packets the cgroup's sockets send.</summary>
    InetEgress = 1,

    /// <summary>BPF_CGROUP_INET_SOCK_CREATE (cgroup_sock): an IPv4 or IPv6 socket being
    /// created. Returning 0 fails socket(2) with EPERM.</summary>
    InetSockCreate = 2,

    /// <summary>BPF_CGROUP_SOCK_OPS (sock_ops): the events of the TCP connections of the cgroup's sockets.</summary>
    SockOps = 3,

    /// <summary>BPF_CGROUP_DEVICE (cgroup_device): a device node being opened or created
    /// (mknod). Returning 0 denies it with EPERM.</summary>
    Device = 6,

    /// <summary>BPF_CGROUP_INET4_BIND (cgroup_sock_addr): bind(2) of an IPv4 socket, before
    /// the kernel binds it. The program may rewrite the address or deny with EPERM.</summary>
    Inet4Bind = 8,

    /// <summary>BPF_CGROUP_INET6_BIND (cgroup_sock_addr): bind(2) of an IPv6 socket.</summary>
    Inet6Bind = 9,

    /// <summary>BPF_CGROUP_INET4_CONNECT (cgroup_sock_addr): connect(2) of an IPv4 socket. The
    /// program may rewrite the destination or deny with EPERM.</summary>
    Inet4Connect = 10,

    /// <summary>BPF_CGROUP_INET6_CONNECT (cgroup_sock_addr): connect(2) of an IPv6 socket.</summary>
    Inet6Connect = 11,

    /// <summary>BPF_CGROUP_INET4_POST_BIND (cgroup_sock): an IPv4 socket that has just been
    /// bound. Returning 0 fails bind(2) with EPERM.</summary>
    Inet4PostBind = 12,

    /// <summary>BPF_CGROUP_INET6_POST_BIND (cgroup_sock): an IPv6 socket that has just been bound.</summary>
    Inet6PostBind = 13,

    /// <summary>BPF_CGROUP_UDP4_SENDMSG (cgroup_sock_addr): sendmsg(2) on an unconnected IPv4
    /// UDP socket. The program may rewrite the destination or deny with EPERM.</summary>
    Udp4Sendmsg = 14,

    /// <summary>BPF_CGROUP_UDP6_SENDMSG (cgroup_sock_addr): sendmsg(2) on an unconnected IPv6 UDP socket.</summary>
    Udp6Sendmsg = 15,

    /// <summary>BPF_CGROUP_SYSCTL (cgroup_sysctl): a read or write of a file under
    /// /proc/sys. Returning 0 fails it with EPERM.</summary>
    Sysctl = 18,

    /// <summary>BPF_CGROUP_UDP4_RECVMSG (cgroup_sock_addr): recvmsg(2) on an IPv4 UDP socket.
    /// The program may rewrite the source address the caller sees, and must allow.</summary>
    Udp4Recvmsg = 19,

    /// <summary>BPF_CGROUP_UDP6_RECVMSG (cgroup_sock_addr): recvmsg(2) on an IPv6 UDP socket.</summary>
    Udp6Recvmsg = 20,

    /// <summary>BPF_CGROUP_GETSOCKOPT (cgroup_sockopt, 5.3): getsockopt(2). The program may change what the caller gets, or deny with EPERM.</summary>
    Getsockopt = 21,

    /// <summary>BPF_CGROUP_SETSOCKOPT (cgroup_sockopt, 5.3): setsockopt(2). The program may change what the kernel is given, or deny with EPERM.</summary>
    Setsockopt = 22,

    /// <summary>BPF_CGROUP_INET4_GETPEERNAME (cgroup_sock_addr, 5.8): getpeername(2) on an IPv4 socket, whose answer the program may rewrite.</summary>
    Inet4Getpeername = 29,

    /// <summary>BPF_CGROUP_INET6_GETPEERNAME (cgroup_sock_addr, 5.8).</summary>
    Inet6Getpeername = 30,

    /// <summary>BPF_CGROUP_INET4_GETSOCKNAME (cgroup_sock_addr, 5.8): getsockname(2) on an IPv4 socket, whose answer the program may rewrite.</summary>
    Inet4Getsockname = 31,

    /// <summary>BPF_CGROUP_INET6_GETSOCKNAME (cgroup_sock_addr, 5.8).</summary>
    Inet6Getsockname = 32,

    /// <summary>BPF_CGROUP_INET_SOCK_RELEASE (cgroup_sock, 5.9): an IPv4 or IPv6 socket being released.</summary>
    InetSockRelease = 34,

    /// <summary>BPF_CGROUP_UNIX_CONNECT (cgroup_sock_addr, 6.7): connect(2) of a unix socket.</summary>
    UnixConnect = 49,

    /// <summary>BPF_CGROUP_UNIX_SENDMSG (cgroup_sock_addr, 6.7): sendmsg(2) on an unconnected unix datagram socket.</summary>
    UnixSendmsg = 50,

    /// <summary>BPF_CGROUP_UNIX_RECVMSG (cgroup_sock_addr, 6.7).</summary>
    UnixRecvmsg = 51,

    /// <summary>BPF_CGROUP_UNIX_GETPEERNAME (cgroup_sock_addr, 6.7).</summary>
    UnixGetpeername = 52,

    /// <summary>BPF_CGROUP_UNIX_GETSOCKNAME (cgroup_sock_addr, 6.7).</summary>
    UnixGetsockname = 53,
    /// <summary>BPF_LSM_CGROUP (lsm, 6.0): the LSM hook the program was loaded for, for the processes of the cgroup. Returning 0 from a hook that decides something
    /// denies it.</summary>
    LsmCgroup = 43,
}

/// <summary>How a program is attached to a cgroup (docs/attach/cgroup.md).</summary>
public enum CgroupAttachMechanism
{
    /// <summary>A bpf_link where the kernel has cgroup links (5.7+), BPF_PROG_ATTACH otherwise.</summary>
    Auto = 0,

    /// <summary>A bpf_link (BPF_LINK_CREATE on the cgroup, 5.7+). Owned by a file
    /// descriptor: closing it, or the process exiting, detaches the program.</summary>
    Link,

    /// <summary>BPF_PROG_ATTACH with BPF_F_ALLOW_MULTI, the only way before 5.7. The
    /// attachment belongs to the cgroup, not the process: it stays after the process
    /// exits, even if it crashes, until it is detached or the cgroup is removed.</summary>
    ProgAttach,
}

/// <summary>
/// A cgroup program attached to a cgroup v2 directory: it runs for every process in that
/// cgroup or below it (for socket hooks, every socket such a process created).
/// <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// The two mechanisms differ on duplicates: one program can be on a cgroup through two
/// links, but BPF_PROG_ATTACH refuses to attach it a second time (EINVAL).
/// Keep a reference for as long as the program should stay attached. A
/// <see cref="CgroupAttachMechanism.Link"/> attachment that becomes unreachable is
/// detached when the garbage collector finalizes its handle. A
/// <see cref="CgroupAttachMechanism.ProgAttach"/> one is the opposite: if it is never
/// disposed, the program stays on the cgroup.
/// </remarks>
public sealed class CgroupAttachment : BpfAttachment
{
    private const uint BPF_F_ALLOW_MULTI = 2;
    private const int EPERM = 1, ENOENT = 2, E2BIG = 7, EBADF = 9, EACCES = 13, EINVAL = 22;

    private readonly BpfLinkHandle? _link;

    // For BPF_PROG_ATTACH only: detaching needs the cgroup and, because the program was
    // attached with BPF_F_ALLOW_MULTI, the program itself. Its handle is kept open by a
    // reference, so disposing the BpfProgram first doesn't strand the attachment.
    private readonly CgroupDirHandle? _cgroup;
    private BpfProgHandle? _program;
    private bool _detached;

    // The security hook of an lsm_cgroup program, which is the hook the attachment stays at.
    private string? _securityHook;

    /// <summary>The cgroup directory, as given, e.g. "/sys/fs/cgroup/my.slice".</summary>
    public string CgroupPath { get; }

    /// <summary>The hook the program runs at.</summary>
    public CgroupAttachType AttachType { get; }

    /// <summary>How the program was attached: never <see cref="CgroupAttachMechanism.Auto"/>.</summary>
    public CgroupAttachMechanism Mechanism { get; }

    /// <summary>True for a bpf_link, which the kernel detaches when this process exits;
    /// false for BPF_PROG_ATTACH, which outlives it.</summary>
    public override bool DetachesOnProcessExit => Mechanism == CgroupAttachMechanism.Link && PinnedPath is null;

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        $"This program was attached with BPF_PROG_ATTACH, which is no bpf_link and has nothing to pin: the attachment belongs to the cgroup {CgroupPath} " +
        "and already outlives this process (Dispose removes it, and so does removing the cgroup). CgroupAttachMechanism.Link (Linux 5.7) gives a link to pin.";

    private CgroupAttachment(
        string cgroupPath, CgroupAttachType attachType, CgroupAttachMechanism mechanism,
        BpfLinkHandle? link, CgroupDirHandle? cgroup, BpfProgHandle? program)
    {
        CgroupPath = cgroupPath;
        AttachType = attachType;
        Mechanism = mechanism;
        _link = link;
        _cgroup = cgroup;
        _program = program;
    }

    internal static CgroupAttachment Attach(
        BpfProgram program, string cgroupPath, CgroupAttachType attachType, CgroupAttachMechanism mechanism)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentException.ThrowIfNullOrEmpty(cgroupPath);
        if (!Enum.IsDefined(attachType))
            throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not a cgroup attach type.");
        Check(program, attachType);
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a cgroup attach mechanism.");
        if (!File.Exists(Path.Combine(cgroupPath, "cgroup.procs")))
            throw new ArgumentException(
                $"'{cgroupPath}' is not a cgroup directory (it has no cgroup.procs). cgroup v2 is " +
                "usually mounted at /sys/fs/cgroup.", nameof(cgroupPath));

        var cgroup = OpenCgroup(cgroupPath);
        var kernelType = (BpfAttachType)(uint)attachType;
        string target = $"cgroup {cgroupPath} ({attachType})";
        try
        {
            if (mechanism != CgroupAttachMechanism.ProgAttach)
            {
                int result = BpfSyscall.TryCreateLink(program.Handle, (uint)cgroup.Fd, kernelType, flags: 0);
                if (result >= 0)
                {
                    var link = new BpfLinkHandle();
                    link.SetFd(result);
                    cgroup.Dispose(); // the link holds the cgroup itself
                    return new CgroupAttachment(cgroupPath, attachType, CgroupAttachMechanism.Link, link, null, null) { _securityHook = program.TracingTarget?.Function };
                }

                int errno = -result;
                if (errno == EINVAL && mechanism == CgroupAttachMechanism.Link && !KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.BpfLink))
                    throw KernelFeatureCatalog.Unsupported(BpfAttachFeature.BpfLink, errno);
                if (errno != EINVAL || mechanism == CgroupAttachMechanism.Link)
                    throw AttachError("BPF_LINK_CREATE", errno, target, cgroupPath);
                // 5.4–5.6: no cgroup links (BPF_LINK_CREATE itself is 5.7). Fall back.
            }

            int attached = BpfSyscall.TryProgAttach(cgroup.Fd, program.Handle, kernelType, BPF_F_ALLOW_MULTI);
            if (attached < 0)
                throw AttachError("BPF_PROG_ATTACH", -attached, target, cgroupPath);

            bool added = false;
            program.Handle.DangerousAddRef(ref added);
            if (mechanism == CgroupAttachMechanism.Auto)
                program.Report(BpfFallbackKind.ProgAttach,
                    $"{program.Described} is attached to {target} with BPF_PROG_ATTACH, not with a bpf_link, which this kernel does not have for cgroups " +
                    "(Linux 5.7): the attachment stays on the cgroup if this process ends without detaching it.");
            return new CgroupAttachment(
                cgroupPath, attachType, CgroupAttachMechanism.ProgAttach, null, cgroup, program.Handle) { _securityHook = program.TracingTarget?.Function };
        }
        catch
        {
            cgroup.Dispose();
            throw;
        }
    }

    private static void Check(BpfProgram program, CgroupAttachType attachType)
    {
        var required = ProgramTypeFor(attachType);
        if (program.Type != required)
            throw new ArgumentException(
                $"The {attachType} cgroup hook takes {required} programs; this one is {program.Type}.",
                nameof(program));
        // An LSM program without the cgroup in its section is one for the whole system.
        if (attachType == CgroupAttachType.LsmCgroup && program.CgroupAttachType != CgroupAttachType.LsmCgroup)
            throw new ArgumentException(
                "This LSM program was not loaded for a cgroup (section lsm_cgroup/<hook>); AttachTracing attaches it to the whole system.", nameof(program));
        if (attachType == CgroupAttachType.LsmCgroup)
            TracingAttachment.RequireActiveBpfLsm();
        // cgroup_sock, cgroup_sock_addr and cgroup_sockopt programs are verified for the one hook they
        // were loaded for, and the kernel attaches them nowhere else (EINVAL).
        if (program.CgroupAttachType is { } loadedFor && loadedFor != attachType &&
            BoundToItsHook(required))
            throw new ArgumentException(
                $"This program was loaded for the {loadedFor} hook; the kernel attaches " +
                $"{required} programs only at the hook they were loaded for, not {attachType}.",
                nameof(program));
    }

    /// <summary>The program type each hook takes.</summary>
    public static BpfProgType ProgramTypeFor(CgroupAttachType attachType) => attachType switch
    {
        CgroupAttachType.InetIngress or CgroupAttachType.InetEgress => BpfProgType.CgroupSkb,
        CgroupAttachType.InetSockCreate or CgroupAttachType.InetSockRelease or
        CgroupAttachType.Inet4PostBind or CgroupAttachType.Inet6PostBind => BpfProgType.CgroupSock,
        CgroupAttachType.SockOps => BpfProgType.SockOps,
        CgroupAttachType.Device => BpfProgType.CgroupDevice,
        CgroupAttachType.Sysctl => BpfProgType.CgroupSysctl,
        CgroupAttachType.Getsockopt or CgroupAttachType.Setsockopt => BpfProgType.CgroupSockopt,
        CgroupAttachType.Inet4Bind or CgroupAttachType.Inet6Bind or
        CgroupAttachType.Inet4Connect or CgroupAttachType.Inet6Connect or CgroupAttachType.UnixConnect or
        CgroupAttachType.Udp4Sendmsg or CgroupAttachType.Udp6Sendmsg or CgroupAttachType.UnixSendmsg or
        CgroupAttachType.Udp4Recvmsg or CgroupAttachType.Udp6Recvmsg or CgroupAttachType.UnixRecvmsg or
        CgroupAttachType.Inet4Getpeername or CgroupAttachType.Inet6Getpeername or CgroupAttachType.UnixGetpeername or
        CgroupAttachType.Inet4Getsockname or CgroupAttachType.Inet6Getsockname or CgroupAttachType.UnixGetsockname => BpfProgType.CgroupSockAddr,
        CgroupAttachType.LsmCgroup => BpfProgType.Lsm,
        _ => throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not a cgroup attach type."),
    };

    /// <summary>True for a program type whose programs are verified for, and attach only at, the one hook they were loaded for.</summary>
    private static bool BoundToItsHook(BpfProgType type) => type is BpfProgType.CgroupSock or BpfProgType.CgroupSockAddr or BpfProgType.CgroupSockopt;

    /// <summary>
    /// Why a program for <paramref name="attachType"/> did not load, when it is that this kernel lacks the hook: a program that only allows is
    /// refused for it too. Null otherwise.
    /// </summary>
    internal static BpfFeatureUnsupportedException? MissingHook(BpfProgType type, uint attachType, int errno)
    {
        if (type is not (BpfProgType.CgroupSock or BpfProgType.CgroupSockAddr) || HookSince((CgroupAttachType)attachType) is not { } since)
            return null;

        ReadOnlySpan<Insns.BpfInsn> allow = [Insns.Asm.MovImm(Insns.Reg.R0, 1), Insns.Asm.Exit()];
        int result = BpfSyscall.TryLoadProgram(type, allow, "GPL", name: null, out _, withLog: false, attachType);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return null;
        }

        KernelFeatures.RequireAnswer(result, $"probing the {(CgroupAttachType)attachType} hook");
        return new BpfFeatureUnsupportedException($"the {(CgroupAttachType)attachType} cgroup hook", since, errno);
    }

    /// <summary>The release that added a hook Linux 5.4 does not have (cgroup_sockopt's two are older), or null.</summary>
    internal static string? HookSince(CgroupAttachType attachType) => attachType switch
    {
        CgroupAttachType.Inet4Getpeername or CgroupAttachType.Inet6Getpeername or
        CgroupAttachType.Inet4Getsockname or CgroupAttachType.Inet6Getsockname => "5.8",
        CgroupAttachType.InetSockRelease => "5.9",
        CgroupAttachType.LsmCgroup => "6.0",
        CgroupAttachType.UnixConnect or CgroupAttachType.UnixSendmsg or CgroupAttachType.UnixRecvmsg or
        CgroupAttachType.UnixGetpeername or CgroupAttachType.UnixGetsockname => "6.7",
        _ => null,
    };

    /// <summary>The cgroup section names, as libbpf spells them, and the hook each names.
    /// "cgroup/sock" is libbpf's older spelling of "cgroup/sock_create".</summary>
    internal static readonly (string Section, CgroupAttachType AttachType)[] Sections =
    [
        ("cgroup_skb/ingress", CgroupAttachType.InetIngress),
        ("cgroup_skb/egress", CgroupAttachType.InetEgress),
        ("cgroup/sock_create", CgroupAttachType.InetSockCreate),
        ("cgroup/sock", CgroupAttachType.InetSockCreate),
        ("cgroup/post_bind4", CgroupAttachType.Inet4PostBind),
        ("cgroup/post_bind6", CgroupAttachType.Inet6PostBind),
        ("cgroup/dev", CgroupAttachType.Device),
        ("sockops", CgroupAttachType.SockOps),
        ("cgroup/sysctl", CgroupAttachType.Sysctl),
        ("cgroup/bind4", CgroupAttachType.Inet4Bind),
        ("cgroup/bind6", CgroupAttachType.Inet6Bind),
        ("cgroup/connect4", CgroupAttachType.Inet4Connect),
        ("cgroup/connect6", CgroupAttachType.Inet6Connect),
        ("cgroup/sendmsg4", CgroupAttachType.Udp4Sendmsg),
        ("cgroup/sendmsg6", CgroupAttachType.Udp6Sendmsg),
        ("cgroup/recvmsg4", CgroupAttachType.Udp4Recvmsg),
        ("cgroup/recvmsg6", CgroupAttachType.Udp6Recvmsg),
        ("cgroup/sock_release", CgroupAttachType.InetSockRelease),
        ("cgroup/getpeername4", CgroupAttachType.Inet4Getpeername),
        ("cgroup/getpeername6", CgroupAttachType.Inet6Getpeername),
        ("cgroup/getsockname4", CgroupAttachType.Inet4Getsockname),
        ("cgroup/getsockname6", CgroupAttachType.Inet6Getsockname),
        ("cgroup/connect_unix", CgroupAttachType.UnixConnect),
        ("cgroup/sendmsg_unix", CgroupAttachType.UnixSendmsg),
        ("cgroup/recvmsg_unix", CgroupAttachType.UnixRecvmsg),
        ("cgroup/getpeername_unix", CgroupAttachType.UnixGetpeername),
        ("cgroup/getsockname_unix", CgroupAttachType.UnixGetsockname),
        ("cgroup/getsockopt", CgroupAttachType.Getsockopt),
        ("cgroup/setsockopt", CgroupAttachType.Setsockopt),
    ];

    /// <summary>The hook a cgroup section names, or null if it names none.</summary>
    internal static CgroupAttachType? ParseSection(string sectionName)
    {
        foreach (var (section, attachType) in Sections)
            if (section == sectionName)
                return attachType;
        // Unlike the others, an LSM section names the hook it is for, not a cgroup hook of its own.
        if (sectionName.StartsWith("lsm_cgroup/", StringComparison.Ordinal))
            return CgroupAttachType.LsmCgroup;
        return null;
    }

    /// <summary>
    /// Replaces the program at the hook with <paramref name="program"/>: in the link, or with BPF_F_REPLACE (Linux 5.6), in one step. Before 5.6
    /// an attachment that is no link has the new program attached before the old one is detached, so both run for a moment.
    /// </summary>
    /// <exception cref="BpfException">
    /// The kernel refused. The attachment is then as it was, the old program attached; where even that could not be restored the message says so.
    /// </exception>
    public override void Update(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        Check(program, AttachType);
        ObjectDisposedException.ThrowIf(_detached, this);
        if (_securityHook is not null && program.TracingTarget?.Function != _securityHook)
            throw new ArgumentException(
                $"The attachment is at the security hook '{_securityHook}', and the program was loaded for '{program.TracingTarget?.Function}'.", nameof(program));
        if (_link is not null)
        {
            base.Update(program);
            return;
        }

        if (program.Handle == _program)
            return;
        var kernelType = (BpfAttachType)(uint)AttachType;
        string target = $"cgroup {CgroupPath} ({AttachType})";
        int result = BpfSyscall.TryProgReplace(_cgroup!.Fd, program.Handle, _program!, kernelType, BPF_F_ALLOW_MULTI);
        if (result == -EINVAL) // no BPF_F_REPLACE
        {
            Report(BpfFallbackKind.UncheckedReplace, program.Name,
                $"{program.Described} replaces the program on {target} without BPF_F_REPLACE (Linux 5.6): it is attached and then the old one detached, so " +
                "both run for a moment.");
            result = BpfSyscall.TryProgAttach(_cgroup.Fd, program.Handle, kernelType, BPF_F_ALLOW_MULTI);
            if (result >= 0)
            {
                // The old program must go, or it would run at the hook for good with nothing left that detaches it. One the kernel no longer has
                // there (ENOENT) is gone already.
                int detached = BpfSyscall.TryProgDetach(_cgroup.Fd, _program!, kernelType);
                if (detached < 0 && detached != -ENOENT)
                {
                    // Back to what was: the new program off again, and this attachment still the old one's.
                    int undone = BpfSyscall.TryProgDetach(_cgroup.Fd, program.Handle, kernelType);
                    throw new BpfException(
                        $"Replacing the program on {target} failed: the new program was attached, but BPF_PROG_DETACH of the old one failed with " +
                        $"errno {-detached}. " + (undone >= 0 || undone == -ENOENT
                            ? "The new program was detached again, so the old one is still the one attached."
                            : $"Detaching the new program again failed too (errno {-undone}), so both are attached; this attachment still " +
                              "detaches the old one only."),
                        -detached);
                }
            }
        }

        if (result < 0)
            throw AttachError("BPF_PROG_ATTACH", -result, target, CgroupPath);
        var added = false;
        program.Handle.DangerousAddRef(ref added);
        _program!.DangerousRelease();
        _program = program.Handle;
        ProgramId = AttachmentOrigin.IdOf(program);
    }

    /// <summary>
    /// A link is asked what it holds; a <c>BPF_PROG_ATTACH</c> attachment is looked for among the programs of the cgroup's hook. Either is detached when
    /// the cgroup's directory is gone.
    /// </summary>
    public override BpfAttachmentState QueryState()
    {
        if (_detached || !Directory.Exists(CgroupPath))
            return BpfAttachmentState.Detached;
        if (_link is not null)
            return LinkState(_link);
        return BpfQuery.Cgroup(CgroupPath, AttachType).Programs.Any(p => p.ProgramId == ProgramId)
            ? BpfAttachmentState.Attached
            : BpfAttachmentState.Detached;
    }

    /// <summary>Detaches the program: closes the link, or issues BPF_PROG_DETACH. A
    /// program the kernel no longer has attached (e.g. its cgroup was removed) is not
    /// an error.</summary>
    /// <exception cref="BpfException">BPF_PROG_DETACH failed. The attachment is unchanged;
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
            int result = BpfSyscall.TryProgDetach(_cgroup!.Fd, _program!, (BpfAttachType)(uint)AttachType);
            if (result < 0 && -result != ENOENT)
                throw new BpfException(
                    $"BPF_PROG_DETACH from cgroup {CgroupPath} ({AttachType}) failed with errno {-result}. " +
                    "The program is still attached; BPF_PROG_ATTACH attachments outlive the process.",
                    -result);
            _program!.DangerousRelease();
            _cgroup!.Dispose();
        }
        _detached = true;
    }

    internal static CgroupDirHandle OpenCgroup(string cgroupPath)
    {
        int fd = Libc.open(cgroupPath, Libc.O_RDONLY | Libc.O_CLOEXEC);
        if (fd < 0)
        {
            int errno = Marshal.GetLastPInvokeError();
            throw errno is EACCES or EPERM
                ? new BpfPermissionException($"Opening cgroup {cgroupPath}", errno)
                : new BpfException($"Opening cgroup {cgroupPath} failed with errno {errno}.", errno);
        }
        var handle = new CgroupDirHandle();
        handle.SetFd(fd);
        return handle;
    }

    private static BpfException AttachError(string operation, int errno, string target, string cgroupPath) => errno switch
    {
        EPERM or EACCES => new BpfPermissionException(
            $"{operation} ({target})", errno,
            "Attaching to a cgroup needs CAP_NET_ADMIN, plus CAP_BPF (5.8+) or CAP_SYS_ADMIN."),
        EBADF => new BpfException(
            $"{operation} failed: '{cgroupPath}' is not a cgroup v2 directory. cgroup v1 hierarchies " +
            "can't carry BPF programs.", errno),
        EINVAL when operation == "BPF_PROG_ATTACH" => new BpfException(
            $"{operation} failed with EINVAL: the program is probably already attached to " +
            $"{target}, which BPF_PROG_ATTACH refuses (two links may carry the same program; " +
            "two BPF_PROG_ATTACHes may not), or its type doesn't suit the attach type.", errno),
        E2BIG => new BpfException(
            $"{operation} failed: {target} already has the most programs a cgroup can carry (64).", errno),
        _ => new BpfException($"{operation} on {target} failed with errno {errno}.", errno),
    };
}
