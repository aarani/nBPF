using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>How a tracepoint program is attached (DESIGN §4.6). Either way it rides on
/// a perf event opened on the tracepoint; what differs is what holds the program there.</summary>
public enum TracepointAttachMechanism
{
    /// <summary>A bpf_link where the kernel has perf-event links (5.15+), the ioctl otherwise.</summary>
    Auto = 0,

    /// <summary>A bpf_link on the perf event (BPF_LINK_CREATE with BPF_PERF_EVENT, 5.15+).</summary>
    Link,

    /// <summary>PERF_EVENT_IOC_SET_BPF and PERF_EVENT_IOC_ENABLE on the perf event, the
    /// only way before 5.15.</summary>
    PerfEventIoctl,
}

/// <summary>
/// A tracepoint program attached to a kernel tracepoint. <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// Both mechanisms are owned by file descriptors (the perf event's, and the link's when
/// there is one), so the program is detached when this process exits, even by crashing.
/// Keep a reference for as long as the program should stay attached: an attachment that
/// becomes unreachable is detached when the garbage collector finalizes its handles.
/// </remarks>
public sealed class TracepointAttachment : IDisposable
{
    private const int EPERM = 1, EACCES = 13, EEXIST = 17, EINVAL = 22;

    private readonly PerfEventHandle _perfEvent;
    private readonly BpfLinkHandle? _link;

    /// <summary>The tracepoint's category, e.g. "syscalls" or "sched".</summary>
    public string Category { get; }

    /// <summary>The tracepoint's name within its category, e.g. "sys_enter_execve".</summary>
    public string Name { get; }

    /// <summary>How the program was attached: never <see cref="TracepointAttachMechanism.Auto"/>.</summary>
    public TracepointAttachMechanism Mechanism { get; }

    private TracepointAttachment(
        string category, string name, TracepointAttachMechanism mechanism,
        PerfEventHandle perfEvent, BpfLinkHandle? link)
    {
        Category = category;
        Name = name;
        Mechanism = mechanism;
        _perfEvent = perfEvent;
        _link = link;
    }

    internal static TracepointAttachment Attach(
        BpfProgram program, string category, string name, TracepointAttachMechanism mechanism)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Tracepoint)
            throw new ArgumentException(
                $"Only tracepoint programs can be attached to a tracepoint; this one is {program.Type}.",
                nameof(program));
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a tracepoint attach mechanism.");

        uint id = Tracefs.TracepointId(category, name);

        int fd = PerfEvent.TryOpenTracepoint(id);
        if (fd < 0)
            throw OpenError(-fd, category, name);
        var perfEvent = new PerfEventHandle();
        perfEvent.SetFd(fd);

        try
        {
            if (mechanism != TracepointAttachMechanism.PerfEventIoctl)
            {
                int result = BpfSyscall.TryCreateLink(
                    program.Handle, (uint)perfEvent.Fd, BpfAttachType.PerfEvent, flags: 0);
                if (result >= 0)
                {
                    var link = new BpfLinkHandle();
                    link.SetFd(result);
                    return new TracepointAttachment(category, name, TracepointAttachMechanism.Link, perfEvent, link);
                }

                int errno = -result;
                if (errno == EINVAL && mechanism == TracepointAttachMechanism.Link)
                    throw new BpfFeatureUnsupportedException(
                        "perf-event bpf_link (BPF_LINK_CREATE with BPF_PERF_EVENT)", "5.15", errno);
                if (errno != EINVAL)
                    throw BpfSyscall.TranslateError(errno, $"BPF_LINK_CREATE (tracepoint {category}/{name})");
                // Before 5.15 (and before 5.7, with no BPF_LINK_CREATE at all) the
                // kernel answers EINVAL. The ioctl below works everywhere.
            }

            int set = PerfEvent.TryIoctl(perfEvent, PerfEvent.PERF_EVENT_IOC_SET_BPF, program.Handle.Fd);
            if (set < 0)
                throw IoctlError(-set, "PERF_EVENT_IOC_SET_BPF", category, name);
            int enable = PerfEvent.TryIoctl(perfEvent, PerfEvent.PERF_EVENT_IOC_ENABLE, 0);
            if (enable < 0)
                throw IoctlError(-enable, "PERF_EVENT_IOC_ENABLE", category, name);

            return new TracepointAttachment(category, name, TracepointAttachMechanism.PerfEventIoctl, perfEvent, link: null);
        }
        catch
        {
            perfEvent.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The category and name in a tracepoint section name, as libbpf reads them:
    /// <c>tracepoint/&lt;category&gt;/&lt;name&gt;</c> or <c>tp/&lt;category&gt;/&lt;name&gt;</c>.
    /// </summary>
    internal static (string Category, string Name) ParseSection(string sectionName)
    {
        ArgumentNullException.ThrowIfNull(sectionName);
        string? rest =
            sectionName.StartsWith("tracepoint/", StringComparison.Ordinal) ? sectionName["tracepoint/".Length..] :
            sectionName.StartsWith("tp/", StringComparison.Ordinal) ? sectionName["tp/".Length..] :
            null;

        var parts = rest?.Split('/');
        if (parts is not [{ Length: > 0 } category, { Length: > 0 } name])
            throw new InvalidOperationException(
                $"Section '{sectionName}' doesn't name a tracepoint; expected " +
                "'tracepoint/<category>/<name>' or 'tp/<category>/<name>'. " +
                "Pass the category and name to AttachTracepoint instead.");
        return (category, name);
    }

    /// <summary>Detaches the program: closes the link (if any), then the perf event.</summary>
    public void Dispose()
    {
        _link?.Dispose();
        _perfEvent.Dispose();
    }

    private static BpfException OpenError(int errno, string category, string name) => errno switch
    {
        EPERM or EACCES => new BpfPermissionException(
            $"perf_event_open (tracepoint {category}/{name})", errno,
            "Opening a tracepoint event needs CAP_PERFMON (5.8+) or CAP_SYS_ADMIN, " +
            "or a kernel.perf_event_paranoid setting that allows it."),
        _ => new BpfException(
            $"perf_event_open on tracepoint {category}/{name} failed with errno {errno}.", errno),
    };

    private static BpfException IoctlError(int errno, string request, string category, string name) => errno switch
    {
        EPERM or EACCES => new BpfPermissionException(
            $"{request} (tracepoint {category}/{name})", errno,
            "Attaching a tracepoint program needs CAP_PERFMON and CAP_BPF (5.8+) or CAP_SYS_ADMIN."),
        EEXIST => new BpfException(
            $"{request} failed: this perf event already carries a program.", errno),
        _ => new BpfException(
            $"{request} on tracepoint {category}/{name} failed with errno {errno}.", errno),
    };
}
