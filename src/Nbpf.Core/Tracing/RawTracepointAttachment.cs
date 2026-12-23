using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A raw tracepoint program (4.17) on a tracepoint: it gets the tracepoint's own arguments, without the event being laid out for tracefs.
/// <see cref="Dispose"/> detaches it; so does the process ending.
/// </summary>
public sealed class RawTracepointAttachment : BpfAttachment
{
    private const int ENOENT = 2;

    private readonly BpfLinkHandle _link;

    /// <summary>The tracepoint: <c>sched_process_exec</c>, without its category.</summary>
    public string Name { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable => "";

    private RawTracepointAttachment(string name, BpfLinkHandle link)
    {
        Name = name;
        _link = link;
    }

    internal static RawTracepointAttachment Attach(BpfProgram program, string name)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (program.Type is not (BpfProgType.RawTracepoint or BpfProgType.RawTracepointWritable))
            throw new ArgumentException($"Only raw tracepoint programs attach this way; this one is {program.Type}.", nameof(program));

        int result = BpfSyscall.TryRawTracepointOpen(program.Handle, name);
        if (result == -ENOENT)
            throw new BpfException($"The running kernel has no tracepoint '{name}' (they are named without their category).", ENOENT);
        if (result < 0)
            throw BpfSyscall.TranslateError(-result, $"BPF_RAW_TRACEPOINT_OPEN (raw_tp/{name})");

        var link = new BpfLinkHandle();
        link.SetFd(result);
        return new RawTracepointAttachment(name, link);
    }

    /// <summary>The tracepoint a section names: <c>raw_tp/sched_process_exec</c>. Null when it names none.</summary>
    internal static string? ParseSection(string sectionName)
    {
        var slash = sectionName.IndexOf('/');
        return slash > 0 && sectionName.StartsWith("raw_t", StringComparison.Ordinal) && slash + 1 < sectionName.Length
            ? sectionName[(slash + 1)..]
            : null;
    }

    public override void Dispose() => _link.Dispose();
}
