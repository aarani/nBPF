using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A kprobe program attached to many kernel functions at once, on their entry or (a kretprobe) their return. <see cref="Dispose"/> detaches it
/// from all of them.
/// </summary>
/// <remarks>
/// Either one kprobe_multi link (Linux 5.18 with CONFIG_FPROBE, for a program loaded from a <c>kprobe.multi</c> section), which can be pinned,
/// or a kprobe of its own for each function, where the kernel has no such link or the program was not loaded for one. Like a kprobe, it goes
/// when this process exits unless it is pinned.
/// </remarks>
public sealed class KprobeMultiAttachment : BpfAttachment
{
    private const int ENOENT = 2, ESRCH = 3, EINVAL = 22, EPERM = 1, EOPNOTSUPP = 95;

    private readonly BpfLinkHandle? _link;
    private readonly IReadOnlyList<KprobeAttachment> _probes;

    /// <summary>The functions the program is on.</summary>
    public IReadOnlyList<string> Functions { get; }

    /// <summary>True for kretprobes, which fire when a function returns.</summary>
    public bool IsReturnProbe { get; }

    /// <summary>How the program was attached: never <see cref="MultiProbeMechanism.Auto"/>.</summary>
    public MultiProbeMechanism Mechanism { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        "This program is on each function with a kprobe of its own, so there is no one link to pin. A program loaded from a kprobe.multi section " +
        "on Linux 5.18 or newer (CONFIG_FPROBE) is attached with one link, which pins.";

    private KprobeMultiAttachment(
        IReadOnlyList<string> functions, bool returnProbe, MultiProbeMechanism mechanism, BpfLinkHandle? link, IReadOnlyList<KprobeAttachment> probes)
    {
        Functions = functions;
        IsReturnProbe = returnProbe;
        Mechanism = mechanism;
        _link = link;
        _probes = probes;
    }

    /// <summary>
    /// Attaches to the traceable functions that match <paramref name="pattern"/>. A link is given their addresses, as libbpf gives it: not
    /// every name that ftrace lists is one the kernel finds again by name.
    /// </summary>
    internal static KprobeMultiAttachment Attach(BpfProgram program, string pattern, bool returnProbe, MultiProbeMechanism mechanism)
    {
        ArgumentException.ThrowIfNullOrEmpty(pattern);
        if (!ProbePatterns.IsPattern(pattern))
            return Attach(program, [pattern], cookies: null, returnProbe, mechanism);
        var matched = ProbePatterns.KernelFunctions(pattern);
        return Attach(program, matched.Names, cookies: null, returnProbe, mechanism, matched.Addresses);
    }

    /// <summary>
    /// Attaches to <paramref name="functions"/>. <paramref name="addresses"/> are where a pattern's functions are, which a link is then created on
    /// instead of on their names; null for functions the caller named.
    /// </summary>
    internal static KprobeMultiAttachment Attach(
        BpfProgram program, IReadOnlyList<string> functions, IReadOnlyList<ulong>? cookies, bool returnProbe, MultiProbeMechanism mechanism,
        IReadOnlyList<ulong>? addresses = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(functions);
        if (program.Type != BpfProgType.Kprobe)
            throw new ArgumentException($"Only kprobe programs can be attached to kernel functions; this one is {program.Type}.", nameof(program));
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a multi-probe mechanism.");
        if (functions.Count == 0)
            throw new ArgumentException("Name at least one function.", nameof(functions));
        foreach (var function in functions)
        {
            ArgumentException.ThrowIfNullOrEmpty(function, nameof(functions));
            if (ProbePatterns.IsPattern(function))
                throw new ArgumentException($"'{function}' is a pattern: give it to the overload that takes one, not in a list of functions.", nameof(functions));
        }

        if (cookies is not null && cookies.Count != functions.Count)
            throw new ArgumentException($"There are {cookies.Count} cookies for {functions.Count} functions: give one for each.", nameof(cookies));
        var names = functions.ToArray();

        var loadedFor = program.FindSessionAttach();
        var session = loadedFor == BpfAttachType.TraceKprobeSession;
        if (loadedFor == BpfAttachType.TraceUprobeSession)
            throw new ArgumentException("A uprobe session program attaches to user-space code: use AttachUprobeMulti.", nameof(program));
        if (session && (returnProbe || mechanism == MultiProbeMechanism.PerProbe))
            throw new ArgumentException(
                returnProbe
                    ? "A session program runs on entry and on return: attach it with AttachKprobeMulti, not AttachKretprobeMulti."
                    : "A session program has one bpf_link and no probe for each function.",
                nameof(program));

        if (mechanism == MultiProbeMechanism.Link && program.LoadedForMulti == false)
            throw KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.KprobeMulti)
                ? new InvalidOperationException("This program was not loaded for a kprobe_multi link: load it from a kprobe.multi section (or BpfProgram.LoadKprobeMulti).")
                : KernelFeatureCatalog.Unsupported(BpfAttachFeature.KprobeMulti, EINVAL);

        if (mechanism != MultiProbeMechanism.PerProbe && program.LoadedForMulti != false)
        {
            var attachType = session ? BpfAttachType.TraceKprobeSession : BpfAttachType.TraceKprobeMulti;
            int result = addresses is null
                ? BpfSyscall.TryCreateKprobeMultiLink(program.Handle, names, cookies?.ToArray(), returnProbe, attachType)
                : BpfSyscall.TryCreateKprobeMultiLinkAt(program.Handle, addresses.ToArray(), returnProbe, attachType);
            if (result >= 0)
            {
                var link = new BpfLinkHandle();
                link.SetFd(result);
                return new KprobeMultiAttachment(names, returnProbe, MultiProbeMechanism.Link, link, []);
            }

            // For a program from a pin, EINVAL is also "not loaded for this link": a probe each then does.
            int errno = -result;
            if (!(errno == EINVAL && program.LoadedForMulti is null && !session && mechanism == MultiProbeMechanism.Auto))
                throw LinkError(errno, names.Length, session, byAddress: addresses is not null && program.LoadedForMulti == true);
        }
        else if (program.LoadedForMulti == true)
        {
            throw new InvalidOperationException("The kernel attaches a program loaded for a kprobe_multi link with nothing else.");
        }

        var probes = new List<KprobeAttachment>(names.Length);
        try
        {
            for (var i = 0; i < names.Length; i++)
                probes.Add(KprobeAttachment.Attach(program, names[i], offset: 0, returnProbe, PerfEventAttachMechanism.Auto, cookies?[i], report: false)
                    .Of(program));
        }
        catch
        {
            foreach (var probe in probes)
                probe.Dispose();
            throw;
        }

        if (mechanism == MultiProbeMechanism.Auto)
            program.Report(BpfFallbackKind.ProbePerFunction,
                $"{program.Described} is attached with a kprobe for each of {names.Length} functions, not with one kprobe_multi link (Linux 5.18, CONFIG_FPROBE).");

        return new KprobeMultiAttachment(names, returnProbe, MultiProbeMechanism.PerProbe, link: null, probes);
    }

    internal static BpfException LinkError(int errno, int count, bool session, bool byAddress = false)
    {
        var link = session ? "kprobe session" : "kprobe_multi";
        return errno switch
        {
            // A pattern's functions are given by address, and without tracefs's available_filter_functions_addrs (Linux 6.5) the addresses are
            // those of every symbol with a name ftrace lists: one of them may be a second function of that name, which ftrace does not trace.
            EINVAL or ENOENT or ESRCH when byAddress => new BpfException(
                $"BPF_LINK_CREATE ({link} on the {count} functions the pattern matched) failed with errno {errno}: the kernel refused one of " +
                "their addresses. Before Linux 6.5 nothing says which of two functions of one name ftrace can trace; a narrower pattern, or the " +
                "functions by name, leaves that one out.", errno),
            ENOENT or ESRCH => new BpfException(
                $"BPF_LINK_CREATE ({link} on {count} functions) failed: one of them is no function ftrace can trace. " +
                "tracefs's available_filter_functions lists those that are.", errno),
            EOPNOTSUPP => new BpfFeatureUnsupportedException($"{link} links (CONFIG_FPROBE)", session ? "6.12" : "5.18", errno),
            EPERM => new BpfPermissionException($"BPF_LINK_CREATE ({link})", errno, "Attaching needs CAP_PERFMON and CAP_BPF (5.8+) or CAP_SYS_ADMIN."),
            _ => BpfSyscall.TranslateError(errno, $"BPF_LINK_CREATE ({link} on {count} functions)"),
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

    /// <summary>The functions and direction a <c>kprobe.multi/</c>, <c>kretprobe.multi/</c> or <c>kprobe.session/&lt;pattern&gt;</c> section names.</summary>
    internal static (string Pattern, bool IsReturnProbe) ParseSection(string sectionName)
    {
        if (sectionName.StartsWith("kprobe.session/", StringComparison.Ordinal) && sectionName.Length > "kprobe.session/".Length)
            return (sectionName["kprobe.session/".Length..], false);
        if (sectionName.StartsWith("kprobe.multi/", StringComparison.Ordinal) && sectionName.Length > "kprobe.multi/".Length)
            return (sectionName["kprobe.multi/".Length..], false);
        if (sectionName.StartsWith("kretprobe.multi/", StringComparison.Ordinal) && sectionName.Length > "kretprobe.multi/".Length)
            return (sectionName["kretprobe.multi/".Length..], true);
        throw new InvalidOperationException(
            $"Section '{sectionName}' doesn't name functions; expected 'kprobe.multi/<pattern>', 'kretprobe.multi/<pattern>' or, for a session " +
            "program, 'kprobe.session/<pattern>'. Pass the functions to AttachKprobeMulti or (not a session program) AttachKretprobeMulti instead.");
    }
}
