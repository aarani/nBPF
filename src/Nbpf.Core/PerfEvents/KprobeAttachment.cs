using System.Globalization;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A kprobe program attached to a kernel function's entry (a kprobe, optionally at an
/// offset into it) or to its return (a kretprobe). <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// The probe is created through the kprobe perf PMU (4.17+), not by writing to tracefs,
/// so it exists only as long as its perf event: when this process exits, even by
/// crashing, the probe and the program go away. Keep a reference for as long as the
/// program should stay attached; an unreachable attachment is detached when the
/// garbage collector finalizes its handles.
/// </remarks>
public sealed class KprobeAttachment : BpfAttachment
{
    private const int ENOENT = 2, EINVAL = 22;

    /// <summary>KSYM_NAME_LEN on current kernels; longer names can't be symbols.</summary>
    private const int MaxFunctionNameLength = 512;

    private readonly PerfEventHandle _perfEvent;
    private readonly BpfLinkHandle? _link;

    /// <summary>The probed kernel function, e.g. "do_sys_openat2".</summary>
    public string Function { get; }

    /// <summary>The byte offset into <see cref="Function"/> the kprobe sits at; 0 for
    /// its entry, and always 0 for a return probe.</summary>
    public ulong Offset { get; }

    /// <summary>True for a kretprobe, which fires when the function returns.</summary>
    public bool IsReturnProbe { get; }

    /// <summary>How the program was attached: never <see cref="PerfEventAttachMechanism.Auto"/>.</summary>
    public PerfEventAttachMechanism Mechanism { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    /// <summary>A link is asked what it holds; a program put on the perf event with an ioctl is there while the event is, which only this object holds.</summary>
    public override BpfAttachmentState QueryState() =>
        _link is not null ? LinkState(_link) : _perfEvent.IsClosed ? BpfAttachmentState.Detached : BpfAttachmentState.Attached;

    private protected override string WhyNotPinnable => PerfEventAttach.NotPinnable;

    private KprobeAttachment(
        string function, ulong offset, bool isReturnProbe, PerfEventAttachMechanism mechanism,
        PerfEventHandle perfEvent, BpfLinkHandle? link)
    {
        Function = function;
        Offset = offset;
        IsReturnProbe = isReturnProbe;
        Mechanism = mechanism;
        _perfEvent = perfEvent;
        _link = link;
    }

    internal static KprobeAttachment Attach(
        BpfProgram program, string function, ulong offset, bool isReturnProbe, PerfEventAttachMechanism mechanism, ulong? cookie = null,
        bool report = true)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Kprobe)
            throw new ArgumentException(
                $"Only kprobe programs can be attached to a kernel function; this one is {program.Type}.",
                nameof(program));
        ValidateFunction(function);
        if (isReturnProbe && offset != 0)
            throw new ArgumentException("A kretprobe fires on return, so it takes no offset.", nameof(offset));
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a perf-event attach mechanism.");

        var (pmuType, retprobeBit) = PerfEvent.ProbePmu("kprobe");
        ulong config = isReturnProbe ? 1UL << retprobeBit : 0;
        string target = isReturnProbe ? $"kretprobe {function}"
            : offset == 0 ? $"kprobe {function}"
            : $"kprobe {function}+0x{offset:x}";

        int fd = PerfEvent.TryOpenProbe(pmuType, config, function, offset);
        if (fd < 0)
            throw PerfEventAttach.OpenError(-fd, target, -fd is ENOENT or EINVAL
                ? $"Check that '{function}' is a kernel function that isn't inlined, static " +
                  "and optimized away, or on the kprobe blacklist; tracefs's " +
                  "available_filter_functions lists the probe-able ones."
                : null);
        var perfEvent = new PerfEventHandle();
        perfEvent.SetFd(fd);

        try
        {
            var (used, link) = PerfEventAttach.Attach(program, perfEvent, mechanism, target, cookie, report);
            return new KprobeAttachment(function, offset, isReturnProbe, used, perfEvent, link);
        }
        catch
        {
            perfEvent.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The probe a kprobe section names, as libbpf reads them:
    /// <c>kprobe/&lt;function&gt;</c>, <c>kprobe/&lt;function&gt;+&lt;offset&gt;</c> (decimal or
    /// 0x-prefixed hex), or <c>kretprobe/&lt;function&gt;</c>.
    /// </summary>
    internal static (string Function, ulong Offset, bool IsReturnProbe) ParseSection(string sectionName)
    {
        ArgumentNullException.ThrowIfNull(sectionName);

        bool isReturnProbe;
        string spec;
        if (sectionName.StartsWith("kprobe/", StringComparison.Ordinal))
            (isReturnProbe, spec) = (false, sectionName["kprobe/".Length..]);
        else if (sectionName.StartsWith("kretprobe/", StringComparison.Ordinal))
            (isReturnProbe, spec) = (true, sectionName["kretprobe/".Length..]);
        else
            throw Invalid(sectionName, "it is not a kprobe or kretprobe section");

        string function = spec;
        ulong offset = 0;
        int plus = spec.IndexOf('+');
        if (plus >= 0)
        {
            if (isReturnProbe)
                throw Invalid(sectionName, "a kretprobe takes no offset");
            function = spec[..plus];
            string text = spec[(plus + 1)..];
            bool parsed = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? ulong.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out offset)
                : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out offset);
            if (!parsed)
                throw Invalid(sectionName, $"'{text}' is not an offset");
        }

        if (function.Length == 0 || function.Contains('/'))
            throw Invalid(sectionName, "it names no function");
        return (function, offset, isReturnProbe);
    }

    /// <summary>Detaches the program: closes the link (if any), then the perf event,
    /// which also removes the probe.</summary>
    public override void Dispose()
    {
        _link?.Dispose();
        _perfEvent.Dispose();
    }

    private static void ValidateFunction(string function)
    {
        ArgumentException.ThrowIfNullOrEmpty(function);
        if (function.Length > MaxFunctionNameLength || function.Contains('\0') || function.Any(char.IsWhiteSpace))
            throw new ArgumentException($"'{function}' is not a kernel function name.", nameof(function));
    }

    private static InvalidOperationException Invalid(string sectionName, string why) => new(
        $"Section '{sectionName}' doesn't name a kprobe ({why}); expected 'kprobe/<function>', " +
        "'kprobe/<function>+<offset>' or 'kretprobe/<function>'. " +
        "Pass the function to AttachKprobe or AttachKretprobe instead.");
}
