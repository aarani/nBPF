using System.Collections.Concurrent;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// The running kernel's features, found by trying a tiny version of each thing and
/// checking the result, like libbpf's <c>libbpf_probe_*</c>. Each answer is cached
/// for the life of the process.
///
/// <para>A probe can't answer without the privileges a real load needs: EPERM is
/// thrown as <see cref="BpfPermissionException"/>, never read as "unsupported". Nor is a
/// request the kernel gave no answer to (a load that signals interrupted every time it was
/// tried, ENOMEM) read as anything: the probe throws a <see cref="BpfException"/>, and the
/// next one asks again.</para>
/// </summary>
public sealed class KernelFeatures : IKernelFeatures
{
    public static KernelFeatures Running { get; } = new();

    private const int EPERM = 1;

    private readonly ConcurrentDictionary<BpfMapType, bool> _maps = new();
    private readonly ConcurrentDictionary<BpfProgType, bool> _programs = new();
    private readonly ConcurrentDictionary<(BpfProgType, uint, int), bool> _helpers = new();
    private readonly ConcurrentDictionary<(BpfProgType, CgroupAttachType), bool> _hooks = new();

    private readonly ConcurrentDictionary<BpfBtfFeature, bool> _btf = new();
    private readonly ConcurrentDictionary<(BpfMapType, int), bool> _valueSizes = new();

    internal KernelFeatures() { } // Running, and tests that need caches of their own

    private readonly Lazy<bool> _perCpuData = new(ProbePerCpuData, LazyThreadSafetyMode.PublicationOnly);

    public bool HasPerCpuData => _perCpuData.Value;

    /// <summary>libbpf's probe: a load that reads through a pointer into a per-CPU array's value, which only a kernel with per-CPU data takes.</summary>
    private static bool ProbePerCpuData()
    {
        RequireLinux();
        using var map = BpfSyscall.CreateMap(BpfMapType.PerCpuArray, keySize: 4, valueSize: 8, maxEntries: 1, flags: 0, name: null);
        var (load, high) = Asm.LoadMapFd(Reg.R1, map.Fd);
        BpfInsn[] insns = [load.WithSrcImm(Asm.PseudoMapValue, map.Fd), high, Asm.LoadDword(Reg.R0, Reg.R1, 0), Asm.Exit()];
        return Succeeded(BpfSyscall.TryLoadProgram(BpfProgType.SocketFilter, insns, "GPL", name: null, out _, withLog: false), "probing per-CPU global data");
    }

    private readonly Lazy<bool> _indirectCalls = new(ProbeIndirectCalls, LazyThreadSafetyMode.PublicationOnly);

    /// <summary>Whether the verifier knows <c>callx</c>, a call of the function a register points to (7.4).</summary>
    internal bool HasIndirectCalls => _indirectCalls.Value;

    /// <summary>A call through a number is refused by every kernel: one that knows the instruction does not call it an unknown opcode.</summary>
    private static bool ProbeIndirectCalls()
    {
        RequireLinux();
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), new(Asm.CallXOpCode, Reg.R0, 0, 0, 0), Asm.Exit()];
        var loaded = BpfSyscall.TryLoadProgram(BpfProgType.SocketFilter, insns, "GPL", name: null, out var log, withLog: true);
        return Succeeded(loaded, "probing callx") || !log.Contains($"unknown opcode {Asm.CallXOpCode:x2}", StringComparison.Ordinal);
    }

    public bool HasBtfFeature(BpfBtfFeature feature) => _btf.GetOrAdd(feature, ProbeBtfFeature);

    private static bool ProbeBtfFeature(BpfBtfFeature feature)
    {
        RequireLinux();
        return Succeeded(BpfSyscall.TryLoadBtf(BtfProbes.Blob(feature), out _, withLog: false), $"probing BTF {feature}");
    }

    private readonly ConcurrentDictionary<BpfAttachFeature, bool> _attach = new();

    public bool HasAttachFeature(BpfAttachFeature feature) => _attach.GetOrAdd(feature, ProbeAttachFeature);

    /// <summary>
    /// Like libbpf, each is found by asking for it in a way that can only fail: a kernel that has the thing gets far enough to refuse the
    /// argument, and one without it refuses the request.
    /// </summary>
    private static bool ProbeAttachFeature(BpfAttachFeature feature)
    {
        const int EBADF = 9, ESRCH = 3, EINVAL = 22, ENODEV = 19;
        RequireLinux();
        if (feature == BpfAttachFeature.BpfLink)
        {
            // No program is at descriptor -1: a kernel with the command says so, one without it that it knows no such command.
            int answer = BpfSyscall.TryCreateLinkOfFd(-1);
            RequireAnswer(answer, $"probing {feature}");
            return answer == -EBADF;
        }
        if (feature == BpfAttachFeature.ModuleBtf)
            return ProbeModuleBtf();
        if (feature == BpfAttachFeature.ModuleKfunc)
            return ProbeModuleKfunc();
        if (feature == BpfAttachFeature.ModuleStructOps)
            return ProbeModuleStructOps();
        ReadOnlySpan<BpfInsn> insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        if (feature == BpfAttachFeature.XdpFrags)
            return Succeeded(BpfSyscall.TryLoadProgram(BpfProgType.Xdp, insns, "GPL", name: null, out _, withLog: false, progFlags: XdpHasFragsFlag),
                             "probing xdp.frags");

        if (feature is BpfAttachFeature.Tcx or BpfAttachFeature.Netkit)
            return ProbeDeviceLink(feature, insns, feature == BpfAttachFeature.Tcx ? BpfAttachType.TcxIngress : BpfAttachType.NetkitPrimary, ENODEV);

        var expected = feature switch
        {
            BpfAttachFeature.KprobeMulti => BpfAttachType.TraceKprobeMulti,
            BpfAttachFeature.UprobeMulti => BpfAttachType.TraceUprobeMulti,
            BpfAttachFeature.KprobeSession => BpfAttachType.TraceKprobeSession,
            BpfAttachFeature.UprobeSession => BpfAttachType.TraceUprobeSession,
            BpfAttachFeature.PerfLinkCookie => default,
            _ => throw new ArgumentOutOfRangeException(nameof(feature), feature, null),
        };
        int loaded = BpfSyscall.TryLoadProgram(BpfProgType.Kprobe, insns, "GPL", name: null, out _, withLog: false, (uint)expected);
        RequireAnswer(loaded, $"probing {feature}");
        if (loaded < 0)
            return false;

        using var program = new BpfProgHandle();
        program.SetFd(loaded);
        return feature switch
        {
            BpfAttachFeature.KprobeMulti => Refused(BpfSyscall.TryCreateKprobeMultiLink(program, ["nbpf_no_such_function"], default, returnProbe: false), ESRCH),
            BpfAttachFeature.KprobeSession =>
                Refused(BpfSyscall.TryCreateKprobeMultiLink(program, ["nbpf_no_such_function"], default, returnProbe: false, BpfAttachType.TraceKprobeSession), ESRCH),
            BpfAttachFeature.UprobeSession =>
                Refused(BpfSyscall.TryCreateUprobeMultiLink(program, "/", [0], default, default, returnProbe: false, pid: 0, BpfAttachType.TraceUprobeSession), EBADF),
            // "/" is no file to probe; and the first uprobe_multi filtered by thread, not process, which the second request tells apart.
            BpfAttachFeature.UprobeMulti =>
                Refused(BpfSyscall.TryCreateUprobeMultiLink(program, "/", [0], default, default, returnProbe: false, pid: 0), EBADF) &&
                Refused(BpfSyscall.TryCreateUprobeMultiLink(program, "/", [0], default, default, returnProbe: false, pid: -1), EINVAL),
            _ => Refused(BpfSyscall.TryCreatePerfLink(program, -1, cookie: 0), EBADF),
        };

        bool Refused(int result, int errno)
        {
            if (result >= 0)
                BpfFdHandle.CloseFd(result);
            return result == -errno;
        }
    }

    /// <summary>
    /// A TCX or netkit link on an interface that there is none of: a kernel with it looks for the interface (ENODEV), one without it refuses the
    /// attach type (EINVAL), as does one built without it.
    /// </summary>
    private static bool ProbeDeviceLink(BpfAttachFeature feature, ReadOnlySpan<BpfInsn> insns, BpfAttachType attachType, int noSuchDevice)
    {
        int loaded = BpfSyscall.TryLoadProgram(BpfProgType.SchedCls, insns, "GPL", name: null, out _, withLog: false);
        RequireAnswer(loaded, $"probing {feature}");
        if (loaded < 0)
            return false;
        using var program = new BpfProgHandle();
        program.SetFd(loaded);
        int result = BpfSyscall.TryCreateLink(program, int.MaxValue, attachType, flags: 0);
        if (result >= 0)
            BpfFdHandle.CloseFd(result);
        RequireAnswer(result, $"probing {feature}");
        return result == -noSuchDevice;
    }

    /// <summary>
    /// As libbpf's <c>probe_module_btf</c>: whether this kernel's <c>struct bpf_btf_info</c> is long enough to have the name, which came with modules'
    /// BTF. Every error throws, so nothing is cached of a request the kernel did not answer.
    /// </summary>
    private static unsafe bool ProbeModuleBtf()
    {
        var operation = $"probing {BpfAttachFeature.ModuleBtf}";
        int fd = BpfSyscall.TryLoadBtf(BtfProbes.Int(), out _, withLog: false);
        RequireAnswer(fd, operation);
        if (fd < 0)
            return false;

        using var btf = new BpfBtfHandle();
        btf.SetFd(fd);
        var info = new KernelBtfInfo();
        return KernelObjects.ReadInfo(btf, ref info) >= sizeof(KernelBtfInfo);
    }

    /// <summary>
    /// A call of a kfunc of the module at index 1 of an fd array that is not given: a kernel with module kfuncs says the array is missing, and one without
    /// them reads the call as one of its own function of id 1, which is none.
    /// </summary>
    private static bool ProbeModuleKfunc()
    {
        ReadOnlySpan<BpfInsn> insns = [Asm.CallHelper(1).WithSrcImm(Asm.PseudoKfuncCall, 1).WithOffset(1), Asm.Exit()];
        int result = BpfSyscall.TryLoadProgram(BpfProgType.SchedCls, insns, "GPL", name: null, out var log, withLog: true);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return false;
        }
        RequireAnswer(result, $"probing {BpfAttachFeature.ModuleKfunc}");
        return log.Contains("without fd_array", StringComparison.Ordinal);
    }

    /// <summary>
    /// A struct_ops map whose value type is named in a module's BTF, with no such BTF: a kernel with them says the descriptor is bad, and one without them
    /// refuses the flag.
    /// </summary>
    private static bool ProbeModuleStructOps()
    {
        const int EBADF = 9;
        int result = BpfSyscall.TryCreateStructOpsMap(valueSize: 4, btfValueTypeId: 1, flags: 0, name: null, btf: null, moduleFd: -1);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return true;
        }
        RequireAnswer(result, $"probing {BpfAttachFeature.ModuleStructOps}");
        return -result == EBADF;
    }

    /// <summary>BPF_F_XDP_HAS_FRAGS.</summary>
    internal const uint XdpHasFragsFlag = 1u << 5;

    // PublicationOnly: a probe that threw (EPERM) is asked again, not remembered.
    private readonly Lazy<bool> _mapBatch = new(ProbeMapBatch, LazyThreadSafetyMode.PublicationOnly);

    public bool HasMapBatchOperations => _mapBatch.Value;

    private static bool ProbeMapBatch()
    {
        const int EBADF = 9;
        RequireLinux();
        // Asked of no map, so that it needs no privileges and makes nothing: a kernel with the command gets as far as looking for the map.
        var result = BpfSyscall.TryMapBatchOnNoMap();
        if (result == -EPERM)
            throw new BpfPermissionException($"probing {KernelFeatureCatalog.MapBatchOperations.Name}", EPERM);
        return result == -EBADF;
    }

    public bool HasMapType(BpfMapType type) => _maps.GetOrAdd(type, ProbeMapType);

    public bool HasProgramType(BpfProgType type) => _programs.GetOrAdd(type, ProbeProgramType);

    public bool HasHelper(BpfProgType programType, int helperId)
    {
        // The helper probe is a load of that program type, and a tracing program can't be
        // loaded without a real attach target: the load fails before the helper is looked at.
        RequireHelperProbeable(programType);
        var hooks = HelperHooks(programType);
        // Where the hooks of a type may not call the same helpers, the type has a helper that one of its hooks may call.
        return hooks.Count == 0
            ? HasHelper(programType, ProbeExpectedAttachType(programType), helperId)
            : hooks.Any(hook => HasHook(programType, hook) && HasHelper(programType, (uint)hook, helperId));
    }

    /// <summary>Whether a program of <paramref name="programType"/> loaded for <paramref name="expectedAttachType"/> may call the helper.</summary>
    internal bool HasHelper(BpfProgType programType, uint expectedAttachType, int helperId) =>
        _helpers.GetOrAdd((programType, expectedAttachType, helperId), key => ProbeHelper(key.Item1, key.Item2, key.Item3));

    /// <summary>
    /// The hooks of a program type whose helpers differ from hook to hook (only the setsockopt hook may call <c>bpf_setsockopt</c> of cgroup_sockopt,
    /// only connect <c>bpf_bind</c> of cgroup_sock_addr): every hook of the type, the one a probe of the type alone loads with first. Empty for the
    /// other types.
    /// </summary>
    internal static IReadOnlyList<CgroupAttachType> HelperHooks(BpfProgType type) => type is BpfProgType.CgroupSockAddr or BpfProgType.CgroupSockopt
        ? [.. CgroupAttachment.Sections.Select(s => s.AttachType).Where(a => CgroupAttachment.ProgramTypeFor(a) == type)
                                       .OrderBy(a => (uint)a != ProbeExpectedAttachType(type))]
        : [];

    /// <summary>
    /// The name a helper probe file gives what was measured: the program type, and for a hook other than the one the type is probed with, the hook's
    /// section after it (<c>CgroupSockopt/setsockopt</c>). The compiler looks a program's helpers up by the same name.
    /// </summary>
    internal static string HelperProbeName(BpfProgType type, CgroupAttachType hook) =>
        (uint)hook == ProbeExpectedAttachType(type)
            ? type.ToString()
            : $"{type}/{CgroupAttachment.Sections.First(s => s.AttachType == hook).Section["cgroup/".Length..]}";

    /// <summary>Whether the kernel has a hook: a program that only allows loads for it.</summary>
    internal bool HasHook(BpfProgType type, CgroupAttachType hook) => _hooks.GetOrAdd((type, hook), static key =>
    {
        RequireLinux();
        ReadOnlySpan<BpfInsn> allow = [Asm.MovImm(Reg.R0, 1), Asm.Exit()];
        return Succeeded(BpfSyscall.TryLoadProgram(key.Item1, allow, "GPL", name: null, out _, withLog: false, (uint)key.Item2),
                         $"probing the {key.Item2} hook");
    });

    private static void RequireHelperProbeable(BpfProgType type)
    {
        if (!CanProbeHelpers(type))
            throw new NotSupportedException(
                $"Helpers of {KernelFeatureCatalog.Describe(type)} can't be probed generically: " +
                "loading one needs a real attach target (expected_attach_type / attach_btf_id).");
    }

    /// <summary>Program types a bare helper call can be loaded as, so a helper probe can
    /// work. Tracing, LSM, struct_ops and freplace programs need a real attach target to load at all.</summary>
    internal static bool CanProbeHelpers(BpfProgType type) =>
        type is not (BpfProgType.Tracing or BpfProgType.Lsm or BpfProgType.StructOps or BpfProgType.Ext);

    private const int ENOTSUPP = 524;

    private readonly ConcurrentDictionary<(BpfProgType, BpfAttachType), bool> _attachTargets = new();

    /// <summary>
    /// Whether tracing or LSM programs can be loaded with <paramref name="attachType"/>. Like <see cref="ProbeTracing"/>, it aims one at BTF type id 1, which is never
    /// what an attach type wants: a kernel that knows the attach type says what is wrong with the target, and one that does not refuses without a word.
    /// </summary>
    internal bool HasAttachTarget(BpfProgType type, BpfAttachType attachType) =>
        _attachTargets.GetOrAdd((type, attachType), key => ProbeAttachTarget(key.Item1, key.Item2));

    private static bool ProbeAttachTarget(BpfProgType type, BpfAttachType attachType)
    {
        RequireLinux();
        ReadOnlySpan<BpfInsn> insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        int result = BpfSyscall.TryLoadProgram(type, insns, "GPL", name: null, out string log, withLog: true, (uint)attachType, attachBtfId: 1);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return true;
        }
        RequireAnswer(result, $"probing {KernelFeatureCatalog.Describe(type)}");
        return log.Contains("attach_btf_id 1 ", StringComparison.Ordinal);
    }

    /// <summary>A struct_ops map names a kernel type as its value. Like libbpf, this names type id 1, which is no struct_ops: a kernel with the map type says so with
    /// ENOTSUPP, one without it refuses the type with EINVAL.</summary>
    private static bool ProbeStructOpsMap()
    {
        int result = BpfSyscall.TryCreateStructOpsMap(valueSize: 4, btfValueTypeId: 1, flags: 0, name: null, btf: null);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return true;
        }
        RequireAnswer(result, $"probing {KernelFeatureCatalog.Describe(BpfMapType.StructOps)}");
        return -result == ENOTSUPP;
    }

    /// <summary>
    /// Whether a device map, a CPU map or a socket map takes values of <paramref name="valueSize"/> bytes. 4 is what they all started with; 8 lets a device
    /// map (5.8) or a CPU map (5.9) hold a program to run on what is redirected through it, and a socket map (5.8) answer a lookup with a socket's cookie.
    /// </summary>
    public bool HasMapValueSize(BpfMapType type, int valueSize)
    {
        if (type is not (BpfMapType.DevMap or BpfMapType.DevMapHash or BpfMapType.CpuMap or BpfMapType.SockMap or BpfMapType.SockHash))
            throw new ArgumentException($"{KernelFeatureCatalog.Describe(type)} is not one of the maps whose value size says what they can do.", nameof(type));
        return _valueSizes.GetOrAdd((type, valueSize), static key =>
        {
            RequireLinux();
            MemlockLimit.EnsureRaised();
            return Succeeded(BpfSyscall.TryCreateMap(key.Item1, 4, (uint)key.Item2, 1, 0, name: null), $"probing {KernelFeatureCatalog.Describe(key.Item1)}");
        });
    }

    private static bool ProbeMapType(BpfMapType type)
    {
        RequireLinux();
        MemlockLimit.EnsureRaised();
        var page = (uint)Environment.SystemPageSize;
        if (type == BpfMapType.StructOps)
            return ProbeStructOpsMap();
        // Smallest valid shape per type; a wrong shape would read as "unsupported".
        var (key, value, entries, flags) = type switch
        {
            BpfMapType.RingBuf or BpfMapType.UserRingBuf => (0u, 0u, page, 0u),
            BpfMapType.LpmTrie => (8u, 4u, 1u, 1u),   // u32 prefixlen + data; BPF_F_NO_PREALLOC required
            BpfMapType.StackTrace => (4u, 8u, 1u, 0u), // values are u64 instruction pointers
            // struct bpf_cgroup_storage_key (a kernel before 5.9 takes no other key), and no size of its own.
            BpfMapType.CgroupStorage or BpfMapType.PerCpuCgroupStorage => (16u, 4u, 0u, 0u),
            BpfMapType.SkStorage or BpfMapType.InodeStorage or BpfMapType.TaskStorage or BpfMapType.CgrpStorage => (4u, 4u, 0u, (uint)BpfMapCreateFlags.NoPrealloc),
            BpfMapType.BloomFilter or BpfMapType.Queue or BpfMapType.Stack => (0u, 4u, 1u, 0u),
            BpfMapType.Arena => (0u, 0u, 1u, (uint)BpfMapCreateFlags.Mmapable),
            _ => (4u, 4u, 1u, 0u),
        };
        var operation = $"probing {KernelFeatureCatalog.Describe(type)}";

        // A map of maps needs a map to take the shape of its values from.
        if (type is BpfMapType.ArrayOfMaps or BpfMapType.HashOfMaps)
        {
            int template = BpfSyscall.TryCreateMap(BpfMapType.Array, 4, 4, 1, 0, name: null);
            if (template < 0)
                return Succeeded(template, operation);
            try
            {
                return Succeeded(BpfSyscall.TryCreateMap(type, 4, 4, 1, 0, name: null, innerMapFd: (uint)template), operation);
            }
            finally
            {
                BpfFdHandle.CloseFd(template);
            }
        }

        // A storage map needs the BTF type of its keys and values: an int does for both.
        if (BpfSyscall.RequiresBtf(type))
        {
            int btf = BpfSyscall.TryLoadBtf(BtfProbes.Int(), out _, withLog: false);
            if (btf < 0)
                return Succeeded(btf, operation);
            try
            {
                return Succeeded(BpfSyscall.TryCreateMap(type, key, value, entries, flags, name: null, new MapBtf(btf, 1, 1)), operation);
            }
            finally
            {
                BpfFdHandle.CloseFd(btf);
            }
        }

        return Succeeded(BpfSyscall.TryCreateMap(type, key, value, entries, flags, name: null), operation);
    }

    private static bool ProbeProgramType(BpfProgType type)
    {
        RequireLinux();
        ReadOnlySpan<BpfInsn> insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        if (type == BpfProgType.Tracing)
            return ProbeTracing(insns);
        if (type == BpfProgType.Lsm)
            return ProbeAttachTarget(BpfProgType.Lsm, BpfAttachType.LsmMac);
        if (type == BpfProgType.Ext)
            return ProbeExtension(insns);
        if (type == BpfProgType.StructOps)
        {
            // A struct_ops program names the structure and member it implements; a kernel with the type says it has no such one (ENOTSUPP), one without refuses the type.
            int result = BpfSyscall.TryLoadProgram(type, insns, "GPL", name: null, out _, withLog: false);
            if (result >= 0)
            {
                BpfFdHandle.CloseFd(result);
                return true;
            }
            RequireAnswer(result, $"probing {KernelFeatureCatalog.Describe(type)}");
            return -result == ENOTSUPP;
        }
        return Succeeded(BpfSyscall.TryLoadProgram(type, insns, "GPL", name: null, out _, withLog: false,
                                                   ProbeExpectedAttachType(type)),
                         $"probing {KernelFeatureCatalog.Describe(type)}");
    }

    /// <summary>The expected_attach_type a probe of <paramref name="type"/> loads with.
    /// cgroup sock_addr and sockopt programs don't load without one (any of their hooks will
    /// do to tell whether the type is there; for helpers, see <see cref="HelperHooks"/>); every
    /// other probeable type takes 0.</summary>
    internal static uint ProbeExpectedAttachType(BpfProgType type) => type switch
    {
        BpfProgType.CgroupSockAddr => (uint)BpfAttachType.CgroupInet4Connect,
        BpfProgType.CgroupSockopt => (uint)CgroupAttachType.Getsockopt,
        BpfProgType.SkLookup => (uint)BpfAttachType.SkLookup,
        BpfProgType.Netfilter => (uint)BpfAttachType.Netfilter,
        _ => 0,
    };

    /// <summary>
    /// Tracing programs can't load without an attach target, so, like libbpf, this loads
    /// an fentry program aimed at BTF type id 1, which is never a function. A kernel with
    /// tracing programs gets as far as checking the target and says "attach_btf_id 1 is
    /// not a function". One without them (before 5.5) rejects the program type itself, and
    /// one without vmlinux BTF can't check the target, so it can't attach fentry either.
    /// </summary>
    private static bool ProbeTracing(ReadOnlySpan<BpfInsn> insns)
    {
        int result = BpfSyscall.TryLoadProgram(
            BpfProgType.Tracing, insns, "GPL", name: null, out string log, withLog: true,
            expectedAttachType: (uint)BpfAttachType.TraceFentry, attachBtfId: 1);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result); // id 1 is a function after all: supported
            return true;
        }
        RequireAnswer(result, $"probing {KernelFeatureCatalog.Describe(BpfProgType.Tracing)}");
        return log.Contains("is not a function", StringComparison.Ordinal);
    }

    /// <summary>
    /// As libbpf: an freplace program aimed at type 1 of the kernel's BTF, with no target program. A kernel with these programs says it replaces no kernel
    /// function; one without them (before 5.6) rejects the program type itself.
    /// </summary>
    private static bool ProbeExtension(ReadOnlySpan<BpfInsn> insns)
    {
        int result = BpfSyscall.TryLoadProgram(BpfProgType.Ext, insns, "GPL", name: null, out string log, withLog: true, attachBtfId: 1);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return true;
        }
        RequireAnswer(result, $"probing {KernelFeatureCatalog.Describe(BpfProgType.Ext)}");
        return log.Contains("Cannot replace kernel functions", StringComparison.Ordinal);
    }

    /// <summary>
    /// Loads a program that only calls the helper. Its arguments are garbage, so the
    /// load usually fails anyway; what matters is <em>why</em>. The verifier checks the
    /// helper id before the arguments, and a missing helper is "invalid func" /
    /// "unknown func" — any other rejection of the verifier's means the helper is there.
    /// A load it did not judge says nothing, and throws.
    /// </summary>
    private bool ProbeHelper(BpfProgType programType, uint expectedAttachType, int helperId)
    {
        RequireLinux();
        if (!HasProgramType(programType))
            return false;

        ReadOnlySpan<BpfInsn> insns = [Asm.CallHelper(helperId), Asm.Exit()];
        int result = BpfSyscall.TryLoadProgram(programType, insns, "GPL", name: null, out string log, withLog: true,
                                               expectedAttachType);
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return true;
        }
        var operation = $"probing helper #{helperId}";
        RequireAnswer(result, operation);
        if (!IsVerifierRejection(-result, log))
            throw new BpfException($"{operation} failed with errno {-result}: the verifier did not judge the program.", -result);
        return KernelFeatureCatalog.RejectedHelper(log) != helperId;
    }

    /// <summary>Whether a failed load is the verifier's refusal of the program: it says why in its log, and refuses with one of these. Anything else
    /// (no log, ENOMEM, an errno it has no reason to answer a helper call with) is not.</summary>
    private static bool IsVerifierRejection(int errno, string log)
    {
        const int EACCES = 13, EFAULT = 14, EINVAL = 22, EOPNOTSUPP = 95;
        return log.Length > 0 && errno is EACCES or EINVAL or EFAULT or EOPNOTSUPP or ENOTSUPP;
    }

    private static bool Succeeded(int result, string operation)
    {
        if (result >= 0)
        {
            BpfFdHandle.CloseFd(result);
            return true;
        }
        RequireAnswer(result, operation);
        return false;
    }

    /// <summary>Throws where the result of a probe's request says nothing about the kernel: EPERM, a missing privilege; EAGAIN, a load that signals
    /// interrupted every time it was tried; EINTR and ENOMEM, a request the kernel did not get through.</summary>
    internal static void RequireAnswer(int result, string operation)
    {
        const int EINTR = 4, ENOMEM = 12;
        switch (-result)
        {
            case EPERM:
                throw new BpfPermissionException(operation, EPERM);
            case BpfSyscall.EAGAIN:
                throw BpfSyscall.Interrupted(operation);
            case EINTR or ENOMEM:
                throw new BpfException($"{operation} failed with errno {-result}: the kernel gave no answer.", -result);
        }
    }

    private static void RequireLinux()
    {
        // bpf(2) is a Linux syscall number; on other kernels the same number means
        // something else entirely, so never issue it there.
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("Kernel feature probes require Linux.");
    }
}
