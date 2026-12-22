using Nbpf.Btf;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Where on a kernel function a BTF-typed tracing program runs.</summary>
public enum TracingAttachType
{
    /// <summary>fentry: on entry, with the function's arguments (BPF_TRACE_FENTRY).</summary>
    Fentry,

    /// <summary>fexit: on return, with the arguments and the return value (BPF_TRACE_FEXIT).</summary>
    Fexit,
}

/// <summary>The kernel function a tracing program was loaded for, and where on it.
/// Unlike other program types, this is fixed when the program is loaded.</summary>
public sealed record TracingTarget(TracingAttachType AttachType, string Function, bool Sleepable = false);

/// <summary>
/// An fentry/fexit program attached to the kernel function it was loaded for.
/// <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// The attachment is a file descriptor (BPF_RAW_TRACEPOINT_OPEN, a bpf_link since 5.7),
/// so the program is detached when this process exits, even by crashing. Keep a reference
/// for as long as it should stay attached: an unreachable attachment is detached when the
/// garbage collector finalizes its handle.
/// </remarks>
public sealed class TracingAttachment : BpfAttachment
{
    private readonly BpfLinkHandle _link;

    /// <summary>The traced kernel function.</summary>
    public string Function { get; }

    /// <summary>Entry or return.</summary>
    public TracingAttachType AttachType { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable => "";

    private TracingAttachment(TracingTarget target, BpfLinkHandle link)
    {
        Function = target.Function;
        AttachType = target.AttachType;
        _link = link;
    }

    internal static TracingAttachment Attach(BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Type != BpfProgType.Tracing || program.TracingTarget is not { } target)
            throw new ArgumentException(
                program.Type == BpfProgType.Tracing
                    ? "This tracing program has no target, so it can't be attached: give BpfProgram.Open the section name it was loaded from."
                    : $"Only fentry/fexit (Tracing) programs can be attached to a kernel function; this one is {program.Type}.",
                nameof(program));

        // The target was fixed at load time; BPF_RAW_TRACEPOINT_OPEN with no name attaches
        // the program there. It exists wherever fentry does (5.5+), which is why libbpf
        // uses it too; BPF_LINK_CREATE would only add cookies.
        int result = BpfSyscall.TryRawTracepointOpen(program.Handle);

        // Before 5.13 the first attach clears the program's saved target, so a second attach of the
        // same program finds nothing to attach to and the kernel answers ENOENT (5.10 does, 5.12 does
        // too; 5.13 added an explicit re-attach path). Say that, not a bare errno 2; load the program
        // again to attach it twice on such a kernel.
        if (result == -2 && program.TracingAttachedBefore)
            throw new BpfFeatureUnsupportedException("attaching a tracing program a second time", "5.13", 2);
        if (result < 0)
            throw BpfSyscall.TranslateError(-result,
                $"BPF_RAW_TRACEPOINT_OPEN ({ToSectionPrefix(target.AttachType)}/{target.Function})");

        var link = new BpfLinkHandle();
        link.SetFd(result);
        program.TracingAttachedBefore = true;
        return new TracingAttachment(target, link);
    }

    /// <summary>Detaches the program.</summary>
    public override void Dispose() => _link.Dispose();

    /// <summary>
    /// The target a tracing section names, as libbpf reads them: <c>fentry/&lt;function&gt;</c>
    /// or <c>fexit/&lt;function&gt;</c>. Null for other sections.
    /// </summary>
    internal static TracingTarget? ParseSection(string sectionName)
    {
        TracingAttachType type;
        string function;
        // "fentry.s/" and "fexit.s/" name a program that may sleep.
        var sleepable = sectionName.StartsWith("fentry.s/", StringComparison.Ordinal) || sectionName.StartsWith("fexit.s/", StringComparison.Ordinal);
        if (sleepable)
            sectionName = sectionName.Remove(sectionName.IndexOf('.'), 2);

        if (sectionName.StartsWith("fentry/", StringComparison.Ordinal))
            (type, function) = (TracingAttachType.Fentry, sectionName["fentry/".Length..]);
        else if (sectionName.StartsWith("fexit/", StringComparison.Ordinal))
            (type, function) = (TracingAttachType.Fexit, sectionName["fexit/".Length..]);
        else
            return null;

        if (function.Length == 0 || function.Contains('/'))
            throw new InvalidOperationException(
                $"Section '{sectionName}' names no kernel function; expected " +
                "'fentry/<function>' or 'fexit/<function>'.");
        return new TracingTarget(type, function, sleepable);
    }

    /// <summary>
    /// <see cref="Resolve"/>, but first checks that the kernel has tracing programs at all.
    /// Without them (before 5.5) the target function may well be missing from the kernel's
    /// BTF too, as bpf_fentry_test1 is on 5.4, and "no such function" would hide the real
    /// cause. It also spares parsing kernel BTF where fentry can't work anyway.
    /// </summary>
    internal static (uint ExpectedAttachType, uint AttachBtfId) ResolveForLoad(
        TracingTarget target, Func<IBtfTypeGraph> kernelBtf, IKernelFeatures features)
    {
        const int EINVAL = 22; // what such a kernel answers BPF_PROG_LOAD
        if (!features.HasProgramType(BpfProgType.Tracing))
            throw KernelFeatureCatalog.Unsupported(BpfProgType.Tracing, EINVAL);
        return Resolve(target, kernelBtf());
    }

    /// <summary>
    /// The load-time attach arguments for <paramref name="target"/>: BPF_TRACE_FENTRY or
    /// BPF_TRACE_FEXIT, and the function's type id in the running kernel's BTF, which is
    /// how the kernel names attach points. The id must come from the running kernel,
    /// never from a CO-RE target BTF of some other kernel.
    /// </summary>
    internal static (uint ExpectedAttachType, uint AttachBtfId) Resolve(TracingTarget target, IBtfTypeGraph kernelBtf)
    {
        if (kernelBtf.Find(target.Function, BtfKind.Func) is not { } function)
            throw new InvalidOperationException(
                $"The running kernel's BTF has no function '{target.Function}' to attach " +
                $"{ToSectionPrefix(target.AttachType)} to. It may not exist on this kernel, or be " +
                "inlined (only functions with a body of their own can be traced).");

        var attachType = target.AttachType == TracingAttachType.Fentry ? BpfAttachType.TraceFentry : BpfAttachType.TraceFexit;
        return ((uint)attachType, (uint)function.Id);
    }

    /// <summary>The running kernel's BTF, which fentry/fexit programs are loaded against.</summary>
    internal static IBtfTypeGraph LoadKernelBtf()
    {
        if (!KernelBtf.TryLoadVmlinux(out var btf))
            throw new BpfFeatureUnsupportedException(
                $"kernel BTF ({KernelBtf.VmlinuxPath}, CONFIG_DEBUG_INFO_BTF), which fentry/fexit programs are loaded against",
                errno: 2);
        return btf;
    }

    private static string ToSectionPrefix(TracingAttachType type) => type == TracingAttachType.Fentry ? "fentry" : "fexit";
}
