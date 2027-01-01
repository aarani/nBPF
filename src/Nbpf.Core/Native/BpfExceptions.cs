using Nbpf.Core.Verifier;

namespace Nbpf.Core.Native;

/// <summary>Base class for all bpf(2) failures. Carries the raw errno.</summary>
public class BpfException : Exception
{
    public int Errno { get; }

    /// <summary>
    /// For an update or delete of many map elements that failed part way (<see cref="Maps.BpfMap{TKey,TValue}.UpdateBatch"/> and the like): how many elements, from
    /// the start, were done before the one that failed. Null for any other error.
    /// </summary>
    public int? ElementsDone { get; internal set; }

    public BpfException(string message, int errno) : base(message) => Errno = errno;
}

/// <summary>EPERM — missing capabilities, or on pre-5.11 kernels an exhausted
/// RLIMIT_MEMLOCK (see <see cref="MemlockLimit"/>), which the message then names.</summary>
public sealed class BpfPermissionException : BpfException
{
    public BpfPermissionException(string operation, int errno)
        : this(operation, errno, detail: null) { }

    public BpfPermissionException(string operation, int errno, string? detail)
        : base(detail is null
                   ? $"{operation} failed with EPERM. The process needs CAP_BPF and CAP_PERFMON " +
                     "(kernel 5.8+) or CAP_SYS_ADMIN. Try: sudo setcap cap_bpf,cap_perfmon,cap_net_admin+ep <binary>"
                   : $"{operation} failed with EPERM. {detail}",
               errno) { }
}

/// <summary>A refusal explained, and how it heads an exception's message: <c>file(line,col): why</c>, as a build reports it.</summary>
internal sealed record ExplainedRefusal(Refusal Refusal, string? ProgramName)
{
    internal string Before(string message)
    {
        var where = Refusal.Location is { } line ? $"{line.File}({line.Line},{line.Column}): "
            : ProgramName is not null ? $"In program '{ProgramName}': "
            : "";
        return $"{where}{Refusal.Message}\n{message}";
    }
}

/// <summary>EACCES on program load — the verifier rejected the program.</summary>
public sealed class BpfVerifierException : BpfException
{
    /// <summary>The verifier's log, whole.</summary>
    public string VerifierLog { get; }

    /// <summary>The program that was refused, when it came from an object (<see cref="ObjectFile.BpfObject"/>).</summary>
    public string? ProgramName { get; internal set; }

    /// <summary>
    /// Where the refused program's instructions came from in the object, so the instruction numbers in
    /// <see cref="VerifierLog"/> can be traced back to a section and, through its line info, to source. Empty when
    /// the program was not loaded from an object.
    /// </summary>
    public IReadOnlyList<ObjectFile.BpfInsnSegment> Segments { get; internal set; } = [];

    public BpfVerifierException(string verifierLog, int errno)
        : base($"The BPF verifier rejected the program.\n--- verifier log ---\n{verifierLog}", errno)
        => VerifierLog = verifierLog;

    private ExplainedRefusal? _refusal;

    /// <summary>
    /// Begins with the source file and line and why the kernel refused the program, when the program was loaded from an object and the refusal could be
    /// explained (<see cref="Explanation"/>); the verifier's log follows, and is also <see cref="VerifierLog"/>.
    /// </summary>
    public override string Message => _refusal is { } refusal ? refusal.Before(base.Message) : base.Message;

    /// <summary>
    /// Why the kernel refused the program and what to change, with the kernel's own words: what <c>nbpf-compiler verify</c> reports for the same refusal.
    /// Null when the program was not loaded from an object, or there was no log to explain.
    /// </summary>
    public string? Explanation => _refusal?.Refusal.Message;

    /// <summary>
    /// The source file of the line the refusal points to, as the object's line info names it (the C# file the compiler read, or clang's C file). Null when
    /// the object has no line info for it.
    /// </summary>
    public string? SourceFile => _refusal?.Refusal.Location?.File;

    /// <summary>The line in <see cref="SourceFile"/>, counted from 1.</summary>
    public int? SourceLine => _refusal?.Refusal.Location?.Line;

    /// <summary>The column in <see cref="SourceLine"/>, counted from 1.</summary>
    public int? SourceColumn => _refusal?.Refusal.Location?.Column;

    internal void Explain(Refusal? refusal) => _refusal = refusal is null ? null : new(refusal, ProgramName);
}

/// <summary>E2BIG — program exceeds the instruction limit.</summary>
public sealed class BpfProgramTooLargeException : BpfException
{
    /// <summary>The verifier's log, when the kernel gave one: for E2BIG it says whether the program is long or merely too much work to verify.</summary>
    public string VerifierLog { get; }

    /// <summary>The program that was refused, when it came from an object.</summary>
    public string? ProgramName { get; internal set; }

    /// <summary>Where the refused program's instructions came from in the object; see <see cref="BpfVerifierException.Segments"/>.</summary>
    public IReadOnlyList<ObjectFile.BpfInsnSegment> Segments { get; internal set; } = [];

    public BpfProgramTooLargeException(int instructionCount, int errno, string verifierLog = "")
        : base(Describe(instructionCount, verifierLog), errno)
        => VerifierLog = verifierLog;

    private ExplainedRefusal? _refusal;

    /// <summary>
    /// Begins with the source file and line and why the kernel refused the program, when the program was loaded from an object and the refusal could be
    /// explained (<see cref="Explanation"/>); then what the message says of any program the kernel found too large.
    /// </summary>
    public override string Message => _refusal is { } refusal ? refusal.Before(base.Message) : base.Message;

    /// <summary>
    /// Why the kernel refused the program and what to change, with the kernel's own words: what <c>nbpf-compiler verify</c> reports for the same refusal.
    /// Null when the program was not loaded from an object, or there was no log to explain.
    /// </summary>
    public string? Explanation => _refusal?.Refusal.Message;

    /// <summary>
    /// The source file of the line the refusal points to, as the object's line info names it (the C# file the compiler read, or clang's C file). Null when
    /// the object has no line info for it.
    /// </summary>
    public string? SourceFile => _refusal?.Refusal.Location?.File;

    /// <summary>The line in <see cref="SourceFile"/>, counted from 1.</summary>
    public int? SourceLine => _refusal?.Refusal.Location?.Line;

    /// <summary>The column in <see cref="SourceLine"/>, counted from 1.</summary>
    public int? SourceColumn => _refusal?.Refusal.Location?.Column;

    internal void Explain(Refusal? refusal) => _refusal = refusal is null ? null : new(refusal, ProgramName);

    // E2BIG is both "too many instructions" (4096 before 5.2, a million after) and "the verifier gave up" (it walked a
    // million instructions' worth of paths, which a loop with no short bound makes easy): the log tells which.
    private static string Describe(int instructionCount, string log)
    {
        // The end of the log, where the kernel says why. (It may be cut off: a verifier that walks a million instructions
        // writes far more than a log buffer holds.)
        var tail = string.Join(" | ", log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).TakeLast(6));
        var ends = tail.Length > 0 ? $" Verifier log ends: {(tail.Length > 600 ? tail[^600..] : tail)}" : " The kernel gave no log.";
        return instructionCount > 4096
            ? $"The kernel refused a program of {instructionCount} instructions as too big (limit is 4096 before Linux 5.2, 1M after, and the verifier's own walk has a budget too).{ends}"
            : $"The verifier gave up on a program of only {instructionCount} instructions: it would have to walk more than its budget (1M instructions, or a long run of jumps), " +
              $"usually because of a loop with no short bound.{ends}";
    }
}

/// <summary>
/// The kernel doesn't support a requested feature: ENOTSUPP/EOPNOTSUPP, or an EINVAL
/// that a feature probe traced to a missing map type, program type or helper
/// (docs/loader/kernel-feature-probes.md), in which case <see cref="MinimumKernel"/> says where it arrived.
/// </summary>
public sealed class BpfFeatureUnsupportedException : BpfException
{
    /// <summary>What is missing, e.g. "BPF_MAP_TYPE_RINGBUF".</summary>
    public string Feature { get; }

    /// <summary>The upstream release that introduced the feature ("5.8"), when known.
    /// A newer kernel can still lack it if its config leaves the feature out.</summary>
    public string? MinimumKernel { get; }

    /// <summary>The verifier's log, when the missing feature is a helper the verifier refused (empty otherwise).</summary>
    public string VerifierLog { get; internal set; } = "";

    /// <summary>The program that was refused, when it came from an object.</summary>
    public string? ProgramName { get; internal set; }

    /// <summary>Where the refused program's instructions came from in the object; see <see cref="BpfVerifierException.Segments"/>.</summary>
    public IReadOnlyList<ObjectFile.BpfInsnSegment> Segments { get; internal set; } = [];

    public BpfFeatureUnsupportedException(string feature, int errno)
        : this(feature, minimumKernel: null, errno) { }

    public BpfFeatureUnsupportedException(string feature, string? minimumKernel, int errno)
        : base(minimumKernel is null
                   ? $"The running kernel does not support {feature}."
                   : $"The running kernel does not support {feature} (introduced in Linux " +
                     $"{minimumKernel}; older kernels, and kernels built without the option " +
                     "providing it, lack it).",
               errno)
    {
        Feature = feature;
        MinimumKernel = minimumKernel;
    }

    private ExplainedRefusal? _refusal;

    /// <summary>
    /// Begins with the source file and line and why the kernel refused the program, when the program was loaded from an object and the refusal could be
    /// explained (<see cref="Explanation"/>); then which feature the kernel lacks.
    /// </summary>
    public override string Message => _refusal is { } refusal ? refusal.Before(base.Message) : base.Message;

    /// <summary>
    /// Why the kernel refused the program and what to change, with the kernel's own words: what <c>nbpf-compiler verify</c> reports for the same refusal.
    /// Null when the program was not loaded from an object, or there was no log to explain.
    /// </summary>
    public string? Explanation => _refusal?.Refusal.Message;

    /// <summary>
    /// The source file of the line the refusal points to, as the object's line info names it (the C# file the compiler read, or clang's C file). Null when
    /// the object has no line info for it.
    /// </summary>
    public string? SourceFile => _refusal?.Refusal.Location?.File;

    /// <summary>The line in <see cref="SourceFile"/>, counted from 1.</summary>
    public int? SourceLine => _refusal?.Refusal.Location?.Line;

    /// <summary>The column in <see cref="SourceLine"/>, counted from 1.</summary>
    public int? SourceColumn => _refusal?.Refusal.Location?.Column;

    internal void Explain(Refusal? refusal) => _refusal = refusal is null ? null : new(refusal, ProgramName);
}
