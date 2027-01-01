using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// How a program is put on a perf event: what tracepoint and kprobe attachments share
/// (docs/attach/tracepoints-kprobes-uprobes.md). Either way the event is opened first; what differs is what holds the
/// program on it.
/// </summary>
public enum PerfEventAttachMechanism
{
    /// <summary>A bpf_link where the kernel has perf-event links (5.15+), the ioctl otherwise.</summary>
    Auto = 0,

    /// <summary>A bpf_link on the perf event (BPF_LINK_CREATE with BPF_PERF_EVENT, 5.15+).</summary>
    Link,

    /// <summary>PERF_EVENT_IOC_SET_BPF and PERF_EVENT_IOC_ENABLE on the perf event, the
    /// only way before 5.15.</summary>
    Ioctl,
}

/// <summary>Puts a program on an already-open perf event, by link or by ioctl.</summary>
internal static class PerfEventAttach
{
    private const int EPERM = 1, EACCES = 13, EEXIST = 17, EINVAL = 22;

    /// <summary>Why an ioctl attachment has nothing to pin.</summary>
    internal const string NotPinnable =
        "This program was put on its perf event with PERF_EVENT_IOC_SET_BPF, which is no bpf_link and has nothing to pin: it lasts as long as this " +
        "process's perf event. PerfEventAttachMechanism.Link (Linux 5.15) gives a link to pin.";

    /// <summary>
    /// Attaches <paramref name="program"/> to <paramref name="perfEvent"/>. Returns the
    /// mechanism used and, for a link, its handle. The caller owns the perf event and
    /// closes it on failure. <paramref name="target"/> names the event in errors, e.g.
    /// "tracepoint syscalls/sys_enter_execve". With a <paramref name="cookie"/> (what
    /// bpf_get_attach_cookie gives the program), only a link will do.
    /// </summary>
    internal static (PerfEventAttachMechanism Mechanism, BpfLinkHandle? Link) Attach(
        BpfProgram program, PerfEventHandle perfEvent, PerfEventAttachMechanism mechanism, string target, ulong? cookie = null, bool report = true)
    {
        // The kernel refuses such a program a perf link, and the ioctl would run it with the wrong kind of context for its helpers.
        if (program.LoadedForMulti == true || program.SessionAttach is not null)
            throw new InvalidOperationException(
                "This program was loaded for a multi-probe link (from a .multi, .session or usdt section); attach it with AttachKprobeMulti, " +
                "AttachUprobeMulti or AttachUsdt.");
        if (cookie is not null && mechanism == PerfEventAttachMechanism.Ioctl)
            throw new ArgumentException("A cookie needs a bpf_link: PERF_EVENT_IOC_SET_BPF carries none.", nameof(mechanism));

        if (mechanism != PerfEventAttachMechanism.Ioctl)
        {
            int result = cookie is { } value
                ? BpfSyscall.TryCreatePerfLink(program.Handle, perfEvent.Fd, value)
                : BpfSyscall.TryCreateLink(program.Handle, (uint)perfEvent.Fd, BpfAttachType.PerfEvent, flags: 0);
            if (result >= 0)
            {
                var link = new BpfLinkHandle();
                link.SetFd(result);
                return (PerfEventAttachMechanism.Link, link);
            }

            int errno = -result;
            if (errno == EINVAL && cookie is not null)
                throw KernelFeatureCatalog.Unsupported(BpfAttachFeature.PerfLinkCookie, errno);
            if (errno == EINVAL && mechanism == PerfEventAttachMechanism.Link)
                throw new BpfFeatureUnsupportedException(
                    "perf-event bpf_link (BPF_LINK_CREATE with BPF_PERF_EVENT)", "5.15", errno);
            if (errno != EINVAL)
                throw BpfSyscall.TranslateError(errno, $"BPF_LINK_CREATE ({target})");
            // A program opened from a pin may have been loaded for a multi-probe link, which is another reason to say EINVAL.
            if (program.LoadedForMulti is null && program.Type == BpfProgType.Kprobe && KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.PerfLinkCookie))
                throw new BpfException(
                    $"BPF_LINK_CREATE ({target}) failed with EINVAL: a program loaded for a multi-probe link attaches with AttachKprobeMulti or AttachUprobeMulti.",
                    errno);
            // Before 5.15 (and before 5.7, with no BPF_LINK_CREATE at all) the kernel
            // answers EINVAL. The ioctl below works everywhere.
        }

        int set = PerfEvent.TryIoctl(perfEvent, PerfEvent.PERF_EVENT_IOC_SET_BPF, program.Handle.Fd);
        if (set < 0)
            throw IoctlError(-set, "PERF_EVENT_IOC_SET_BPF", target);
        int enable = PerfEvent.TryIoctl(perfEvent, PerfEvent.PERF_EVENT_IOC_ENABLE, 0);
        if (enable < 0)
            throw IoctlError(-enable, "PERF_EVENT_IOC_ENABLE", target);

        if (report && mechanism == PerfEventAttachMechanism.Auto)
            program.Report(BpfFallbackKind.PerfEventIoctl,
                $"{program.Described} is on {target} with PERF_EVENT_IOC_SET_BPF, not with a bpf_link, which this kernel does not have for perf events (Linux 5.15).");

        return (PerfEventAttachMechanism.Ioctl, null);
    }

    /// <summary>The error for a failed perf_event_open on <paramref name="target"/>.</summary>
    internal static BpfException OpenError(int errno, string target, string? hint = null) => errno switch
    {
        EPERM or EACCES => new BpfPermissionException(
            $"perf_event_open ({target})", errno,
            "Opening a perf event for BPF needs CAP_PERFMON (5.8+) or CAP_SYS_ADMIN, " +
            "or a kernel.perf_event_paranoid setting that allows it."),
        _ => new BpfException(
            $"perf_event_open on {target} failed with errno {errno}." + (hint is null ? "" : $" {hint}"),
            errno),
    };

    private static BpfException IoctlError(int errno, string request, string target) => errno switch
    {
        EPERM or EACCES => new BpfPermissionException(
            $"{request} ({target})", errno,
            "Attaching to a perf event needs CAP_PERFMON and CAP_BPF (5.8+) or CAP_SYS_ADMIN."),
        EEXIST => new BpfException(
            $"{request} failed: this perf event already carries a program.", errno),
        _ => new BpfException($"{request} on {target} failed with errno {errno}.", errno),
    };
}
