using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// The cgroup hook a program runs at (enum bpf_attach_type). Each one takes one program
/// type: <see cref="CgroupAttachment.ProgramTypeFor"/> says which. Only hooks that Linux
/// 5.4 already has are listed.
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
}

/// <summary>How a program is attached to a cgroup (DESIGN §4.6).</summary>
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
    private readonly BpfProgHandle? _program;
    private bool _detached;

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
        var required = ProgramTypeFor(attachType);
        if (program.Type != required)
            throw new ArgumentException(
                $"The {attachType} cgroup hook takes {required} programs; this one is {program.Type}.",
                nameof(program));
        // cgroup_sock and cgroup_sock_addr programs are verified for the one hook they
        // were loaded for, and the kernel attaches them nowhere else (EINVAL).
        if (program.CgroupAttachType is { } loadedFor && loadedFor != attachType &&
            required is BpfProgType.CgroupSock or BpfProgType.CgroupSockAddr)
            throw new ArgumentException(
                $"This program was loaded for the {loadedFor} hook; the kernel attaches " +
                $"{required} programs only at the hook they were loaded for, not {attachType}.",
                nameof(program));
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
                    return new CgroupAttachment(cgroupPath, attachType, CgroupAttachMechanism.Link, link, null, null);
                }

                int errno = -result;
                if (errno == EINVAL && mechanism == CgroupAttachMechanism.Link)
                    throw new BpfFeatureUnsupportedException(
                        "cgroup bpf_link (BPF_LINK_CREATE on a cgroup)", "5.7", errno);
                if (errno != EINVAL)
                    throw AttachError("BPF_LINK_CREATE", errno, target, cgroupPath);
                // 5.4–5.6: no cgroup links (BPF_LINK_CREATE itself is 5.7). Fall back.
            }

            int attached = BpfSyscall.TryProgAttach(cgroup.Fd, program.Handle, kernelType, BPF_F_ALLOW_MULTI);
            if (attached < 0)
                throw AttachError("BPF_PROG_ATTACH", -attached, target, cgroupPath);

            bool added = false;
            program.Handle.DangerousAddRef(ref added);
            return new CgroupAttachment(
                cgroupPath, attachType, CgroupAttachMechanism.ProgAttach, null, cgroup, program.Handle);
        }
        catch
        {
            cgroup.Dispose();
            throw;
        }
    }

    /// <summary>The program type each hook takes.</summary>
    public static BpfProgType ProgramTypeFor(CgroupAttachType attachType) => attachType switch
    {
        CgroupAttachType.InetIngress or CgroupAttachType.InetEgress => BpfProgType.CgroupSkb,
        CgroupAttachType.InetSockCreate or CgroupAttachType.Inet4PostBind or CgroupAttachType.Inet6PostBind
            => BpfProgType.CgroupSock,
        CgroupAttachType.Device => BpfProgType.CgroupDevice,
        CgroupAttachType.Sysctl => BpfProgType.CgroupSysctl,
        CgroupAttachType.Inet4Bind or CgroupAttachType.Inet6Bind or
        CgroupAttachType.Inet4Connect or CgroupAttachType.Inet6Connect or
        CgroupAttachType.Udp4Sendmsg or CgroupAttachType.Udp6Sendmsg or
        CgroupAttachType.Udp4Recvmsg or CgroupAttachType.Udp6Recvmsg => BpfProgType.CgroupSockAddr,
        _ => throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not a cgroup attach type."),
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
        ("cgroup/sysctl", CgroupAttachType.Sysctl),
        ("cgroup/bind4", CgroupAttachType.Inet4Bind),
        ("cgroup/bind6", CgroupAttachType.Inet6Bind),
        ("cgroup/connect4", CgroupAttachType.Inet4Connect),
        ("cgroup/connect6", CgroupAttachType.Inet6Connect),
        ("cgroup/sendmsg4", CgroupAttachType.Udp4Sendmsg),
        ("cgroup/sendmsg6", CgroupAttachType.Udp6Sendmsg),
        ("cgroup/recvmsg4", CgroupAttachType.Udp4Recvmsg),
        ("cgroup/recvmsg6", CgroupAttachType.Udp6Recvmsg),
    ];

    /// <summary>The hook a cgroup section names, or null if it names none.</summary>
    internal static CgroupAttachType? ParseSection(string sectionName)
    {
        foreach (var (section, attachType) in Sections)
            if (section == sectionName)
                return attachType;
        return null;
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

    private static CgroupDirHandle OpenCgroup(string cgroupPath)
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
