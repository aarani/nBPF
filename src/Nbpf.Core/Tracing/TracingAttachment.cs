using Nbpf.Btf;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What kind of BTF-typed program it is, and so where it runs.</summary>
public enum TracingAttachType
{
    /// <summary>fentry: on entry to a kernel function, with its arguments (BPF_TRACE_FENTRY, 5.5).</summary>
    Fentry,

    /// <summary>fexit: on its return, with the arguments and the return value (BPF_TRACE_FEXIT, 5.5).</summary>
    Fexit,

    /// <summary>fmod_ret: before a function that may be made to fail; a non-zero return value becomes its own and the function is not run (BPF_MODIFY_RETURN, 5.7).</summary>
    ModifyReturn,

    /// <summary>tp_btf: on a tracepoint, with its arguments typed (BPF_TRACE_RAW_TP, 5.5).</summary>
    BtfTracepoint,

    /// <summary>lsm: on a security hook, for the whole system (BPF_LSM_MAC, 5.7).</summary>
    Lsm,

    /// <summary>lsm_cgroup: on a security hook, for the processes of a cgroup (BPF_LSM_CGROUP, 6.0).</summary>
    LsmCgroup,

    /// <summary>iter: run for each of the kernel's objects of one kind, when the iterator is read (BPF_TRACE_ITER, 5.8).</summary>
    Iterator,
}

/// <summary>
/// What a BTF-typed program was loaded for. <paramref name="Function"/> is the name its section gives: a kernel function (fentry, fexit, fmod_ret), a
/// tracepoint (tp_btf), a security hook (lsm, lsm_cgroup) or an iterator (iter). Unlike other program types, this is fixed when the program is loaded.
/// </summary>
public sealed record TracingTarget(TracingAttachType AttachType, string Function, bool Sleepable = false)
{
    /// <summary>
    /// The kernel module the section names, as libbpf's <c>module:function</c> (<c>fentry/nf_conntrack:nf_conntrack_in</c>), or null where it names none:
    /// the function is then looked for in the kernel itself and after it in the loaded modules. <c>vmlinux:function</c> is the kernel's only.
    /// </summary>
    public string? Module { get; init; }

    /// <summary>As the section writes it.</summary>
    internal string Name => Module is null ? Function : $"{Module}:{Function}";

    /// <summary>The target of a name as sections and <c>LoadTracing</c> give it, <c>function</c> or <c>module:function</c>.</summary>
    internal static TracingTarget Of(TracingAttachType type, string name, bool sleepable = false)
    {
        var colon = name.IndexOf(':', StringComparison.Ordinal);
        return colon < 0
            ? new(type, name, sleepable)
            : colon > 0 && colon < name.Length - 1
            ? new(type, name[(colon + 1)..], sleepable) { Module = name[..colon] }
            : throw new InvalidOperationException($"'{name}' is not a function or module:function.");
    }
}

/// <summary>
/// An fentry, fexit, fmod_ret, tp_btf or lsm program attached to what it was loaded for.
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
    private const int EINVAL = 22, EOPNOTSUPP = 95;

    /// <summary>The LSMs the kernel runs, comma separated; in securityfs.</summary>
    private const string ActiveLsms = "/sys/kernel/security/lsm";

    private readonly BpfLinkHandle _link;

    /// <summary>The traced kernel function, tracepoint or security hook.</summary>
    public string Function { get; }

    /// <summary>Which of them, and where on it.</summary>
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
        if (program.Type is not (BpfProgType.Tracing or BpfProgType.Lsm) || program.TracingTarget is not { } target)
            throw new ArgumentException(
                program.Type is BpfProgType.Tracing or BpfProgType.Lsm
                    ? "This program has no target, so it can't be attached: give BpfProgram.Open the section name it was loaded from."
                    : $"Only fentry, fexit, fmod_ret, tp_btf and lsm programs attach this way; this one is {program.Type}.",
                nameof(program));
        if (target.AttachType == TracingAttachType.Iterator)
            throw new ArgumentException("An iterator program is attached with AttachIterator, which says what to iterate.", nameof(program));
        if (target.AttachType == TracingAttachType.LsmCgroup)
            throw new ArgumentException("An lsm_cgroup program is attached to a cgroup, with AttachCgroup.", nameof(program));
        if (target.AttachType == TracingAttachType.Lsm)
            RequireActiveBpfLsm();

        // The target was fixed at load time; BPF_RAW_TRACEPOINT_OPEN with no name attaches
        // the program there. It exists wherever fentry does (5.5+), which is why libbpf
        // uses it too; BPF_LINK_CREATE would only add cookies.
        int result = BpfSyscall.TryRawTracepointOpen(program.Handle);

        // A program on a BPF program's function has no target to be attached to again once it has been: the kernel keeps only the kernel's.
        if (result < 0 && program.ProgramTarget is not null && program.TracingAttachedBefore)
            throw new BpfException(
                $"BPF_RAW_TRACEPOINT_OPEN ({ToSectionPrefix(target.AttachType)}/{target.Name}) failed with errno {-result}: a program on a BPF program's function " +
                "attaches once. Load it again to attach it again.", -result);

        // Before 5.13 the first attach clears the program's saved target, so a second attach of the
        // same program finds nothing to attach to and the kernel answers ENOENT (5.10 does, 5.12 does
        // too; 5.13 added an explicit re-attach path). Say that, not a bare errno 2; load the program
        // again to attach it twice on such a kernel.
        if (result == -2 && program.TracingAttachedBefore)
            throw new BpfFeatureUnsupportedException("attaching a tracing program a second time", "5.13", 2);
        if (result < 0)
            throw BpfSyscall.TranslateError(-result,
                $"BPF_RAW_TRACEPOINT_OPEN ({ToSectionPrefix(target.AttachType)}/{target.Name})");

        var link = new BpfLinkHandle();
        link.SetFd(result);
        program.TracingAttachedBefore = true;
        return new TracingAttachment(target, link);
    }

    /// <summary>Detaches the program.</summary>
    public override void Dispose() => _link.Dispose();

    /// <summary>
    /// A kernel built with BPF LSM runs its programs only when "bpf" is one of the active LSMs; otherwise a program attaches and is never run. Says so
    /// instead, when securityfs is there to be asked.
    /// </summary>
    internal static void RequireActiveBpfLsm()
    {
        if (IsBpfLsmActive() == false)
            throw new BpfFeatureUnsupportedException(
                $"LSM programs while the bpf LSM is not active (it is not in {ActiveLsms}: add bpf to the lsm= boot parameter or to CONFIG_LSM)", EOPNOTSUPP);
    }

    /// <summary>Whether "bpf" is among the active LSMs; null when that cannot be read.</summary>
    internal static bool? IsBpfLsmActive()
    {
        try
        {
            return File.ReadAllText(ActiveLsms).Trim().Split(',').Contains("bpf");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static readonly (string Prefix, TracingAttachType Type, bool Sleepable)[] Sections =
    [
        ("fentry/", TracingAttachType.Fentry, false),
        ("fentry.s/", TracingAttachType.Fentry, true),
        ("fexit/", TracingAttachType.Fexit, false),
        ("fexit.s/", TracingAttachType.Fexit, true),
        ("fmod_ret/", TracingAttachType.ModifyReturn, false),
        ("fmod_ret.s/", TracingAttachType.ModifyReturn, true),
        ("tp_btf/", TracingAttachType.BtfTracepoint, false),
        ("lsm/", TracingAttachType.Lsm, false),
        ("lsm.s/", TracingAttachType.Lsm, true),
        ("lsm_cgroup/", TracingAttachType.LsmCgroup, false),
        ("iter/", TracingAttachType.Iterator, false),
        ("iter.s/", TracingAttachType.Iterator, true),
    ];

    /// <summary>
    /// The target a section of a BTF-typed program names, as libbpf reads them: <c>fentry/&lt;function&gt;</c>, <c>tp_btf/&lt;tracepoint&gt;</c>,
    /// <c>lsm/&lt;hook&gt;</c>, <c>iter/&lt;iterator&gt;</c> and the others; a ".s" after the kind names a program that may sleep. Null for other sections.
    /// </summary>
    internal static TracingTarget? ParseSection(string sectionName)
    {
        foreach (var (prefix, type, sleepable) in Sections)
        {
            if (!sectionName.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            var name = sectionName[prefix.Length..];
            if (name.Length == 0 || name.Contains('/'))
                throw new InvalidOperationException(
                    $"Section '{sectionName}' names nothing to attach to; expected '{prefix}<name>'.");
            return TracingTarget.Of(type, name, sleepable);
        }
        return null;
    }

    /// <summary>The program type a target's programs are.</summary>
    internal static BpfProgType ProgramTypeFor(TracingAttachType type) =>
        type is TracingAttachType.Lsm or TracingAttachType.LsmCgroup ? BpfProgType.Lsm : BpfProgType.Tracing;

    /// <summary>
    /// <see cref="Resolve"/>, but first checks that the kernel has these programs at all.
    /// Without them (before 5.5 for tracing) the target function may well be missing from the kernel's
    /// BTF too, as bpf_fentry_test1 is on 5.4, and "no such function" would hide the real
    /// cause. It also spares parsing kernel BTF where they can't work anyway.
    /// </summary>
    internal static (uint ExpectedAttachType, uint AttachBtfId, int ModuleFd) ResolveForLoad(
        TracingTarget target, KernelTypes kernel, IKernelFeatures features)
    {
        var type = ProgramTypeFor(target.AttachType);
        var present = features.HasProgramType(type);
        // Attach types newer than their program type: what an older kernel says to them is a bare EINVAL. A kernel that lacks the program type too is told the release it needs for both.
        var since = target.AttachType switch
        {
            TracingAttachType.ModifyReturn => "5.7",
            TracingAttachType.Iterator => "5.8",
            TracingAttachType.LsmCgroup => "6.0",
            _ => null,
        };
        if (since is not null && (!present || features is KernelFeatures probes && !probes.HasAttachTarget(type, AttachTypeFor(target.AttachType))))
            throw new BpfFeatureUnsupportedException($"{ToSectionPrefix(target.AttachType)} programs", since, EINVAL);
        if (!present)
            throw KernelFeatureCatalog.Unsupported(type, EINVAL);
        return Resolve(target, kernel);
    }

    /// <summary>
    /// The load-time attach arguments for <paramref name="target"/>: the expected_attach_type,
    /// the type id that stands for what it names, which is how the kernel names attach points,
    /// and, where that id is of a module's BTF, the module's fd (0 for the kernel's). The id must
    /// come from the running kernel, never from a CO-RE target BTF of some other kernel. As
    /// libbpf's <c>find_kernel_btf_id</c>, the kernel's own BTF is searched and then the modules'.
    /// </summary>
    internal static (uint ExpectedAttachType, uint AttachBtfId, int ModuleFd) Resolve(TracingTarget target, KernelTypes kernel)
    {
        // As libbpf names them: a tracepoint by the typedef of its probe's type, a hook and an iterator by the function the kernel declares for them.
        var (symbol, kind) = target.AttachType switch
        {
            TracingAttachType.BtfTracepoint => ("btf_trace_" + target.Function, BtfKind.Typedef),
            TracingAttachType.Lsm or TracingAttachType.LsmCgroup => ("bpf_lsm_" + target.Function, BtfKind.Func),
            TracingAttachType.Iterator => ("bpf_iter_" + target.Function, BtfKind.Func),
            _ => (target.Function, BtfKind.Func),
        };

        var expected = (uint)AttachTypeFor(target.AttachType);
        if (target.Module is null or Vmlinux && kernel.Vmlinux.Find(symbol, kind) is { } found)
            return (expected, (uint)found.Id, 0);

        if (target.Module != Vmlinux)
        {
            foreach (var module in kernel.Modules)
            {
                if (target.Module is null || module.Name == target.Module)
                {
                    if (module.Btf.FindOwn(symbol, kind) is { } own)
                        return (expected, (uint)own.Id, module.Fd);
                }
            }
        }

        throw NotFound(target, kernel);
    }

    private const string Vmlinux = "vmlinux";

    private static Exception NotFound(TracingTarget target, KernelTypes kernel)
    {
        var what = target.AttachType switch
        {
            TracingAttachType.BtfTracepoint => $"tracepoint '{target.Function}'",
            TracingAttachType.Lsm or TracingAttachType.LsmCgroup => $"security hook '{target.Function}'",
            TracingAttachType.Iterator => $"iterator '{target.Function}'",
            _ => $"function '{target.Function}'",
        };
        if (target.Module is { } module && module != Vmlinux)
        {
            if (kernel.ModulesNeedNewerKernel)
                return new BpfFeatureUnsupportedException(
                    $"{ToSectionPrefix(target.AttachType)} programs on a function of the kernel module '{module}'", KernelTypes.ModulesSince, EINVAL);
            return kernel.Modules.Any(m => m.Name == module)
                ? new InvalidOperationException($"The kernel module '{module}' has no {what} in its BTF.")
                : new InvalidOperationException($"The kernel module '{module}' is not loaded, or has no BTF. {kernel.ModulesSearched}");
        }

        var more = target.AttachType switch
        {
            TracingAttachType.Iterator => " Newer kernels add iterators.",
            TracingAttachType.Fentry or TracingAttachType.Fexit or TracingAttachType.ModifyReturn =>
                $" It may not exist on this kernel, or be inlined (only functions with a body of their own can be traced).",
            _ => "",
        };
        var article = target.AttachType is TracingAttachType.Fentry or TracingAttachType.Fexit or TracingAttachType.ModifyReturn
            ? $" to attach {ToSectionPrefix(target.AttachType)} to" : "";
        return new InvalidOperationException(
            $"The running kernel's BTF has no {what}{article}.{more}" + (target.Module == Vmlinux ? "" : $" {kernel.ModulesSearched}"));
    }
    internal static BpfAttachType AttachTypeFor(TracingAttachType type) => type switch
    {
        TracingAttachType.Fentry => BpfAttachType.TraceFentry,
        TracingAttachType.Fexit => BpfAttachType.TraceFexit,
        TracingAttachType.ModifyReturn => BpfAttachType.ModifyReturn,
        TracingAttachType.BtfTracepoint => BpfAttachType.TraceRawTp,
        TracingAttachType.Lsm => BpfAttachType.LsmMac,
        TracingAttachType.LsmCgroup => BpfAttachType.LsmCgroup,
        TracingAttachType.Iterator => BpfAttachType.TraceIter,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a tracing attach type."),
    };

    /// <summary>The running kernel's BTF, which BTF-typed programs are loaded against.</summary>
    internal static IBtfTypeGraph LoadKernelBtf()
    {
        if (!KernelBtf.TryLoadVmlinux(out var btf))
            throw new BpfFeatureUnsupportedException(
                $"kernel BTF ({KernelBtf.VmlinuxPath}, CONFIG_DEBUG_INFO_BTF), which fentry, lsm, iterator, tp_btf and struct_ops programs are loaded against",
                errno: 2);
        return btf;
    }

    private static string ToSectionPrefix(TracingAttachType type) => type switch
    {
        TracingAttachType.Fentry => "fentry",
        TracingAttachType.Fexit => "fexit",
        TracingAttachType.ModifyReturn => "fmod_ret",
        TracingAttachType.BtfTracepoint => "tp_btf",
        TracingAttachType.Lsm => "lsm",
        TracingAttachType.LsmCgroup => "lsm_cgroup",
        _ => "iter",
    };
}
