using System.Globalization;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A kprobe-type program attached to a user-space function: a uprobe on an instruction
/// in an executable or shared library, or a uretprobe on a function's return.
/// <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// The probe is created through the uprobe perf PMU (4.17+), on the binary's file, so it
/// fires in every process that maps that file (or only in <see cref="ProcessId"/>), and it
/// exists only as long as its perf event: when this process exits, even by crashing, the
/// probe and the program go away. Keep a reference for as long as it should stay
/// attached; an unreachable attachment is detached when the garbage collector finalizes
/// its handles.
/// </remarks>
public sealed class UprobeAttachment : BpfAttachment
{
    private const int ENOENT = 2, EINVAL = 22, ESRCH = 3;

    private readonly PerfEventHandle _perfEvent;
    private readonly BpfLinkHandle? _link;

    /// <summary>The probed binary, as an absolute path.</summary>
    public string BinaryPath { get; }

    /// <summary>The probed function, when the probe was placed by name.</summary>
    public string? Function { get; }

    /// <summary>The file offset in <see cref="BinaryPath"/> the probe sits at.</summary>
    public ulong FileOffset { get; }

    /// <summary>True for a uretprobe, which fires when the function returns.</summary>
    public bool IsReturnProbe { get; }

    /// <summary>The one process the probe fires in, or null for every process.</summary>
    public int? ProcessId { get; }

    /// <summary>How the program was attached: never <see cref="PerfEventAttachMechanism.Auto"/>.</summary>
    public PerfEventAttachMechanism Mechanism { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    /// <summary>A link is asked what it holds; a program put on the perf event with an ioctl is there while the event is, which only this object holds.</summary>
    public override BpfAttachmentState QueryState() =>
        _link is not null ? LinkState(_link) : _perfEvent.IsClosed ? BpfAttachmentState.Detached : BpfAttachmentState.Attached;

    private protected override string WhyNotPinnable => PerfEventAttach.NotPinnable;

    private UprobeAttachment(
        string binaryPath, string? function, ulong fileOffset, bool isReturnProbe, int? processId,
        PerfEventAttachMechanism mechanism, PerfEventHandle perfEvent, BpfLinkHandle? link)
    {
        BinaryPath = binaryPath;
        Function = function;
        FileOffset = fileOffset;
        IsReturnProbe = isReturnProbe;
        ProcessId = processId;
        Mechanism = mechanism;
        _perfEvent = perfEvent;
        _link = link;
    }

    /// <summary>
    /// Attaches at <paramref name="function"/> + <paramref name="offset"/> (the function
    /// looked up in the binary's symbol tables), or, with no function, at file offset
    /// <paramref name="offset"/>.
    /// </summary>
    internal static UprobeAttachment Attach(
        BpfProgram program, string binaryPath, string? function, ulong offset, bool isReturnProbe,
        int? processId, PerfEventAttachMechanism mechanism, ulong? cookie = null, ulong refCounterOffset = 0, bool report = true)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentException.ThrowIfNullOrEmpty(binaryPath);
        if (program.Type != BpfProgType.Kprobe)
            throw new ArgumentException(
                $"Only kprobe-type programs can be attached as uprobes; this one is {program.Type}.", nameof(program));
        if (isReturnProbe && function is not null && offset != 0)
            throw new ArgumentException("A uretprobe fires on return, so it takes no offset into the function.", nameof(offset));
        if (processId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(processId), processId, "A process id is positive; pass null for every process.");
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a perf-event attach mechanism.");

        string path = ProbeBinary.Resolve(binaryPath);
        ulong fileOffset = function is null ? offset : ElfSymbols.FileOffsetOf(path, function) + offset;

        var (pmuType, retprobeBit) = PerfEvent.ProbePmu("uprobe");
        ulong config = isReturnProbe ? 1UL << retprobeBit : 0;
        if (refCounterOffset != 0)
        {
            // A USDT semaphore: the kernel counts the probes on in it, at this offset of the file (4.20+).
            if (!File.Exists("/sys/bus/event_source/devices/uprobe/format/ref_ctr_offset"))
                throw new BpfFeatureUnsupportedException("uprobes with a reference counter (a USDT semaphore)", "4.20", ENOENT);
            config |= refCounterOffset << 32; // PERF_UPROBE_REF_CTR_OFFSET_SHIFT
        }
        string target = (isReturnProbe ? "uretprobe " : "uprobe ") +
            (function is null ? $"{path}:0x{fileOffset:x}" : offset == 0 ? $"{path}:{function}" : $"{path}:{function}+0x{offset:x}");

        int fd = PerfEvent.TryOpenProbe(pmuType, config, path, fileOffset, processId ?? -1);
        if (fd < 0)
            throw PerfEventAttach.OpenError(-fd, target, -fd switch
            {
                ESRCH => $"There is no process {processId}.",
                ENOENT or EINVAL => "Check that the file exists and that the offset is an instruction inside it.",
                _ => null,
            });
        var perfEvent = new PerfEventHandle();
        perfEvent.SetFd(fd);

        try
        {
            var (used, link) = PerfEventAttach.Attach(program, perfEvent, mechanism, target, cookie, report);
            return new UprobeAttachment(path, function, fileOffset, isReturnProbe, processId, used, perfEvent, link);
        }
        catch
        {
            perfEvent.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The probe a uprobe section names, as libbpf reads them:
    /// <c>uprobe/&lt;path&gt;:&lt;function&gt;</c>, <c>uprobe/&lt;path&gt;:&lt;function&gt;+&lt;offset&gt;</c>,
    /// or <c>uretprobe/&lt;path&gt;:&lt;function&gt;</c>. Plain <c>uprobe</c> and
    /// <c>uretprobe</c> sections name none, for programs attached by hand.
    /// </summary>
    internal static (string Path, string Function, ulong Offset, bool IsReturnProbe) ParseSection(string sectionName)
    {
        ArgumentNullException.ThrowIfNull(sectionName);

        bool isReturnProbe;
        string spec;
        if (sectionName.StartsWith("uprobe/", StringComparison.Ordinal))
            (isReturnProbe, spec) = (false, sectionName["uprobe/".Length..]);
        else if (sectionName.StartsWith("uretprobe/", StringComparison.Ordinal))
            (isReturnProbe, spec) = (true, sectionName["uretprobe/".Length..]);
        else
            throw Invalid(sectionName, "it names no binary and function");

        // Paths have slashes, so the function is after the last colon.
        int colon = spec.LastIndexOf(':');
        if (colon <= 0 || colon == spec.Length - 1)
            throw Invalid(sectionName, "expected <path>:<function>");
        string path = spec[..colon];
        string function = spec[(colon + 1)..];

        ulong offset = 0;
        int plus = function.IndexOf('+');
        if (plus >= 0)
        {
            if (isReturnProbe)
                throw Invalid(sectionName, "a uretprobe takes no offset");
            string text = function[(plus + 1)..];
            function = function[..plus];
            bool parsed = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? ulong.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out offset)
                : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out offset);
            if (!parsed || function.Length == 0)
                throw Invalid(sectionName, $"'{text}' is not an offset into a function");
        }
        return (path, function, offset, isReturnProbe);
    }

    /// <summary>Detaches the program: closes the link (if any), then the perf event,
    /// which also removes the probe.</summary>
    public override void Dispose()
    {
        _link?.Dispose();
        _perfEvent.Dispose();
    }

    private static InvalidOperationException Invalid(string sectionName, string why) => new(
        $"Section '{sectionName}' doesn't name a uprobe ({why}); expected 'uprobe/<path>:<function>', " +
        "'uprobe/<path>:<function>+<offset>' or 'uretprobe/<path>:<function>'. " +
        "Pass the binary and function to AttachUprobe or AttachUretprobe instead.");
}
