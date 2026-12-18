using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Where on a cgroup's traffic a cgroup_skb program runs (enum bpf_attach_type).</summary>
public enum CgroupAttachType : uint
{
    /// <summary>BPF_CGROUP_INET_INGRESS: packets the cgroup's sockets receive.</summary>
    InetIngress = 0,

    /// <summary>BPF_CGROUP_INET_EGRESS: packets the cgroup's sockets send.</summary>
    InetEgress = 1,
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
/// A cgroup program attached to a cgroup v2 directory: it runs on traffic of every
/// socket created by a process in that cgroup or below it. <see cref="Dispose"/> detaches it.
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
public sealed class CgroupAttachment : IDisposable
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

    /// <summary>Which of the cgroup's traffic the program sees.</summary>
    public CgroupAttachType AttachType { get; }

    /// <summary>How the program was attached: never <see cref="CgroupAttachMechanism.Auto"/>.</summary>
    public CgroupAttachMechanism Mechanism { get; }

    /// <summary>True for a bpf_link, which the kernel detaches when this process exits;
    /// false for BPF_PROG_ATTACH, which outlives it.</summary>
    public bool DetachesOnProcessExit => Mechanism == CgroupAttachMechanism.Link;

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
        if (program.Type != BpfProgType.CgroupSkb)
            throw new ArgumentException(
                $"Only cgroup_skb programs can be attached to a cgroup's traffic; this one is {program.Type}.",
                nameof(program));
        if (!Enum.IsDefined(attachType))
            throw new ArgumentOutOfRangeException(nameof(attachType), attachType, "Not a cgroup attach type.");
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

    /// <summary>The attach type a cgroup_skb section names: <c>cgroup_skb/ingress</c> or
    /// <c>cgroup_skb/egress</c>, as libbpf reads them.</summary>
    internal static CgroupAttachType ParseSection(string sectionName) => sectionName switch
    {
        "cgroup_skb/ingress" => CgroupAttachType.InetIngress,
        "cgroup_skb/egress" => CgroupAttachType.InetEgress,
        _ => throw new InvalidOperationException(
            $"Section '{sectionName}' doesn't name a cgroup attach type; expected " +
            "'cgroup_skb/ingress' or 'cgroup_skb/egress'. Pass the attach type to AttachCgroup instead."),
    };

    /// <summary>Detaches the program: closes the link, or issues BPF_PROG_DETACH. A
    /// program the kernel no longer has attached (e.g. its cgroup was removed) is not
    /// an error.</summary>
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

        try
        {
            int result = BpfSyscall.TryProgDetach(_cgroup!.Fd, _program!, (BpfAttachType)(uint)AttachType);
            if (result < 0 && -result != ENOENT)
                throw new BpfException(
                    $"BPF_PROG_DETACH from cgroup {CgroupPath} ({AttachType}) failed with errno {-result}. " +
                    "The program is still attached; BPF_PROG_ATTACH attachments outlive the process.",
                    -result);
        }
        finally
        {
            _program!.DangerousRelease();
            _cgroup!.Dispose();
        }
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
