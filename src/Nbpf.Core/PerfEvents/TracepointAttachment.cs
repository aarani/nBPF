using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A tracepoint program attached to a kernel tracepoint. <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// Both mechanisms are owned by file descriptors (the perf event's, and the link's when
/// there is one), so the program is detached when this process exits, even by crashing.
/// Keep a reference for as long as the program should stay attached: an attachment that
/// becomes unreachable is detached when the garbage collector finalizes its handles.
/// </remarks>
public sealed class TracepointAttachment : BpfAttachment
{
    private readonly PerfEventHandle _perfEvent;
    private readonly BpfLinkHandle? _link;

    /// <summary>The tracepoint's category, e.g. "syscalls" or "sched".</summary>
    public string Category { get; }

    /// <summary>The tracepoint's name within its category, e.g. "sys_enter_execve".</summary>
    public string Name { get; }

    /// <summary>How the program was attached: never <see cref="PerfEventAttachMechanism.Auto"/>.</summary>
    public PerfEventAttachMechanism Mechanism { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    /// <summary>A link is asked what it holds; a program put on the perf event with an ioctl is there while the event is, which only this object holds.</summary>
    public override BpfAttachmentState QueryState() =>
        _link is not null ? LinkState(_link) : _perfEvent.IsClosed ? BpfAttachmentState.Detached : BpfAttachmentState.Attached;

    private protected override string WhyNotPinnable => PerfEventAttach.NotPinnable;

    private TracepointAttachment(
        string category, string name, PerfEventAttachMechanism mechanism,
        PerfEventHandle perfEvent, BpfLinkHandle? link)
    {
        Category = category;
        Name = name;
        Mechanism = mechanism;
        _perfEvent = perfEvent;
        _link = link;
    }

    internal static TracepointAttachment Attach(
        BpfProgram program, string category, string name, PerfEventAttachMechanism mechanism)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Tracepoint)
            throw new ArgumentException(
                $"Only tracepoint programs can be attached to a tracepoint; this one is {program.Type}.",
                nameof(program));
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a perf-event attach mechanism.");

        uint id = Tracefs.TracepointId(category, name);
        string target = $"tracepoint {category}/{name}";

        int fd = PerfEvent.TryOpenTracepoint(id);
        if (fd < 0)
            throw PerfEventAttach.OpenError(-fd, target);
        var perfEvent = new PerfEventHandle();
        perfEvent.SetFd(fd);

        try
        {
            var (used, link) = PerfEventAttach.Attach(program, perfEvent, mechanism, target);
            return new TracepointAttachment(category, name, used, perfEvent, link);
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
    public override void Dispose()
    {
        _link?.Dispose();
        _perfEvent.Dispose();
    }
}
