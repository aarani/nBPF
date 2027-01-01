using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A kprobe-type program attached to many functions of one executable or shared library at once, as uprobes or (on their return) uretprobes.
/// <see cref="Dispose"/> detaches it from all of them.
/// </summary>
/// <remarks>
/// Either one uprobe_multi link (Linux 6.6, for a program loaded from a <c>uprobe.multi</c> section), which can be pinned, or a uprobe of its
/// own for each function, where the kernel has no such link or the program was not loaded for one. It fires in every process that maps the file,
/// or only in <see cref="ProcessId"/>, and like a uprobe goes when this process exits unless it is pinned.
/// </remarks>
public sealed class UprobeMultiAttachment : BpfAttachment
{
    private const int ENOENT = 2, ESRCH = 3, EPERM = 1;

    private readonly BpfLinkHandle? _link;
    private readonly IReadOnlyList<UprobeAttachment> _probes;

    /// <summary>The probed binary, as an absolute path.</summary>
    public string BinaryPath { get; }

    /// <summary>The functions the program is on; one for each place probed.</summary>
    public IReadOnlyList<string> Functions { get; }

    /// <summary>The file offsets of <see cref="Functions"/> in <see cref="BinaryPath"/>.</summary>
    public IReadOnlyList<ulong> FileOffsets { get; }

    /// <summary>True for uretprobes, which fire when a function returns.</summary>
    public bool IsReturnProbe { get; }

    /// <summary>The one process the probes fire in, or null for every process.</summary>
    public int? ProcessId { get; }

    /// <summary>How the program was attached: never <see cref="MultiProbeMechanism.Auto"/>.</summary>
    public MultiProbeMechanism Mechanism { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        "This program is on each function with a uprobe of its own, so there is no one link to pin. A program loaded from a uprobe.multi section " +
        "on Linux 6.6 or newer is attached with one link, which pins.";

    private UprobeMultiAttachment(
        string binaryPath, IReadOnlyList<string> functions, IReadOnlyList<ulong> offsets, bool returnProbe, int? processId,
        MultiProbeMechanism mechanism, BpfLinkHandle? link, IReadOnlyList<UprobeAttachment> probes)
    {
        BinaryPath = binaryPath;
        Functions = functions;
        FileOffsets = offsets;
        IsReturnProbe = returnProbe;
        ProcessId = processId;
        Mechanism = mechanism;
        _link = link;
        _probes = probes;
    }

    /// <summary>Attaches to the functions that match <paramref name="pattern"/>, in the binary's symbol tables.</summary>
    internal static UprobeMultiAttachment Attach(
        BpfProgram program, string binaryPath, string pattern, bool returnProbe, int? processId, MultiProbeMechanism mechanism)
    {
        ArgumentException.ThrowIfNullOrEmpty(binaryPath);
        ArgumentException.ThrowIfNullOrEmpty(pattern);
        var path = ProbeBinary.Resolve(binaryPath);
        if (!ProbePatterns.IsPattern(pattern))
            return Attach(program, path, [pattern], cookies: null, returnProbe, processId, mechanism);

        var matched = ElfSymbols.Functions(path, name => ProbePatterns.Matches(pattern, name));
        if (matched.Count == 0)
            throw new ArgumentException($"'{path}' has no function that matches '{pattern}' in its symbol tables.", nameof(pattern));
        return AttachAt(program, path, matched.Select(m => m.Name).ToArray(), matched.Select(m => m.FileOffset).ToArray(), null, returnProbe, processId, mechanism);
    }

    /// <summary>Attaches to the named functions.</summary>
    internal static UprobeMultiAttachment Attach(
        BpfProgram program, string binaryPath, IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies, bool returnProbe, int? processId,
        MultiProbeMechanism mechanism)
    {
        ArgumentException.ThrowIfNullOrEmpty(binaryPath);
        ArgumentNullException.ThrowIfNull(functions);
        if (functions.Count == 0)
            throw new ArgumentException("Name at least one function.", nameof(functions));
        var path = ProbeBinary.Resolve(binaryPath);
        foreach (var function in functions)
        {
            ArgumentException.ThrowIfNullOrEmpty(function, nameof(functions));
            if (ProbePatterns.IsPattern(function))
                throw new ArgumentException($"'{function}' is a pattern: give it to the overload that takes one, not in a list of functions.", nameof(functions));
        }

        var offsets = functions.Select(f => ElfSymbols.FileOffsetOf(path, f)).ToArray();
        return AttachAt(program, path, functions.ToArray(), offsets, cookies, returnProbe, processId, mechanism);
    }

    private static UprobeMultiAttachment AttachAt(
        BpfProgram program, string path, string[] functions, ulong[] offsets, IReadOnlyList<ulong>? cookies, bool returnProbe, int? processId,
        MultiProbeMechanism mechanism)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Kprobe)
            throw new ArgumentException($"Only kprobe-type programs can be attached as uprobes; this one is {program.Type}.", nameof(program));
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a multi-probe mechanism.");
        if (processId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(processId), processId, "A process id is positive; pass null for every process.");
        if (cookies is not null && cookies.Count != functions.Length)
            throw new ArgumentException($"There are {cookies.Count} cookies for {functions.Length} functions: give one for each.", nameof(cookies));

        var loadedFor = program.FindSessionAttach();
        var session = loadedFor == BpfAttachType.TraceUprobeSession;
        if (loadedFor == BpfAttachType.TraceKprobeSession)
            throw new ArgumentException("A kprobe session program attaches to kernel functions: use AttachKprobeMulti.", nameof(program));
        if (session && (returnProbe || mechanism == MultiProbeMechanism.PerProbe))
            throw new ArgumentException(
                returnProbe
                    ? "A session program runs on entry and on return: attach it with AttachUprobeMulti, not AttachUretprobeMulti."
                    : "A session program has one bpf_link and no probe for each function.",
                nameof(program));

        if (mechanism == MultiProbeMechanism.Link && program.LoadedForMulti == false)
            throw KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.UprobeMulti)
                ? new InvalidOperationException("This program was not loaded for a uprobe_multi link: load it from a uprobe.multi section (or BpfProgram.LoadUprobeMulti).")
                : KernelFeatureCatalog.Unsupported(BpfAttachFeature.UprobeMulti, errno: 22);

        if (mechanism != MultiProbeMechanism.PerProbe && program.LoadedForMulti != false)
        {
            int result = BpfSyscall.TryCreateUprobeMultiLink(
                program.Handle, path, offsets, refCounterOffsets: default, cookies?.ToArray(), returnProbe, processId ?? 0,
                session ? BpfAttachType.TraceUprobeSession : BpfAttachType.TraceUprobeMulti);
            if (result >= 0)
            {
                var link = new BpfLinkHandle();
                link.SetFd(result);
                return new UprobeMultiAttachment(path, functions, offsets, returnProbe, processId, MultiProbeMechanism.Link, link, []);
            }

            // For a program from a pin, EINVAL is also "not loaded for this link": a probe each then does.
            int errno = -result;
            if (!(errno == 22 && program.LoadedForMulti is null && !session && mechanism == MultiProbeMechanism.Auto))
                throw LinkError(errno, path, processId, session);
        }
        else if (program.LoadedForMulti == true)
        {
            throw new InvalidOperationException("The kernel attaches a program loaded for a uprobe_multi link with nothing else.");
        }

        var probes = new List<UprobeAttachment>(offsets.Length);
        try
        {
            for (var i = 0; i < offsets.Length; i++)
                probes.Add(UprobeAttachment.Attach(
                    program, path, function: null, offsets[i], returnProbe, processId, PerfEventAttachMechanism.Auto, cookies?[i], report: false).Of(program));
        }
        catch
        {
            foreach (var probe in probes)
                probe.Dispose();
            throw;
        }

        if (mechanism == MultiProbeMechanism.Auto)
            program.Report(BpfFallbackKind.ProbePerFunction,
                $"{program.Described} is attached with a uprobe for each of {offsets.Length} places in {path}, not with one uprobe_multi link (Linux 6.6).");

        return new UprobeMultiAttachment(path, functions, offsets, returnProbe, processId, MultiProbeMechanism.PerProbe, link: null, probes);
    }

    internal static BpfException LinkError(int errno, string path, int? processId, bool session = false)
    {
        var link = session ? "uprobe session" : "uprobe_multi";
        return errno switch
        {
            ENOENT => new BpfException($"BPF_LINK_CREATE ({link}): there is no file '{path}' to probe.", errno),
            ESRCH => new BpfException($"BPF_LINK_CREATE ({link}): there is no process {processId}.", errno),
            EPERM => new BpfPermissionException($"BPF_LINK_CREATE ({link})", errno, "Attaching needs CAP_PERFMON and CAP_BPF (5.8+) or CAP_SYS_ADMIN."),
            _ => BpfSyscall.TranslateError(errno, $"BPF_LINK_CREATE ({link} on {path})"),
        };
    }

    /// <summary>What the kernel says of the one link, or of every probe.</summary>
    public override BpfAttachmentState QueryState() => _link is not null ? LinkState(_link) : StateOfAll(_probes);

    /// <summary>Detaches the program from every function.</summary>
    public override void Dispose()
    {
        _link?.Dispose();
        foreach (var probe in _probes)
            probe.Dispose();
    }

    /// <summary>The binary, pattern and direction a <c>uprobe.multi/&lt;path&gt;:&lt;pattern&gt;</c>, <c>uretprobe.multi/…</c> or <c>uprobe.session/…</c> section names.</summary>
    internal static (string Path, string Pattern, bool IsReturnProbe) ParseSection(string sectionName)
    {
        bool returnProbe = sectionName.StartsWith("uretprobe.multi/", StringComparison.Ordinal);
        if (returnProbe || sectionName.StartsWith("uprobe.multi/", StringComparison.Ordinal) || sectionName.StartsWith("uprobe.session/", StringComparison.Ordinal))
        {
            var spec = sectionName[(sectionName.IndexOf('/', StringComparison.Ordinal) + 1)..];
            // Paths have slashes, so the pattern is after the last colon.
            int colon = spec.LastIndexOf(':');
            if (colon > 0 && colon < spec.Length - 1)
                return (spec[..colon], spec[(colon + 1)..], returnProbe);
        }

        throw new InvalidOperationException(
            $"Section '{sectionName}' doesn't name a binary and functions; expected 'uprobe.multi/<path>:<pattern>', " +
            "'uretprobe.multi/<path>:<pattern>' or, for a session program, 'uprobe.session/<path>:<pattern>'. Pass them to AttachUprobeMulti or " +
            "(not a session program) AttachUretprobeMulti instead.");
    }
}
