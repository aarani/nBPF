using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Core.Insns;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Native;

/// <summary>
/// Direct bpf(2) syscall interface. No libbpf, no native dependencies.
/// </summary>
internal static unsafe partial class BpfSyscall
{
    /// <summary>BPF_F_SLEEPABLE: the program may sleep, so that it may read user memory that is not resident.</summary>
    internal const uint SleepableFlag = 1u << 4;

    private const int EPERM = 1, E2BIG = 7, EACCES = 13, EFAULT = 14, ENOENT = 2, EEXIST = 17,
                      EINVAL = 22, ENOSPC = 28, EOPNOTSUPP = 95, ENOTSUPP = 524;

    internal const int EAGAIN = 11;

    /// <summary>How many times BPF_PROG_LOAD is issued while it answers EAGAIN, which the verifier does when a signal is pending on the loading thread
    /// (and a .NET process gets signals from its own runtime). libbpf's PROG_LOAD_ATTEMPTS. It retries no other command, and nor does this.</summary>
    internal const int ProgLoadAttempts = 5;

    /// <summary>For tests: stands in for BPF_PROG_LOAD on the current thread. It is given the log buffer and the syscall, and answers for one attempt.</summary>
    [ThreadStatic]
    internal static Func<byte[], Func<int>, int>? ProgLoadHook;

    /// <summary>Makes <paramref name="attempt"/> until it answers something other than -EAGAIN, at most <see cref="ProgLoadAttempts"/> times; the last answer.</summary>
    internal static int RetryWhileInterrupted(Func<int> attempt)
    {
        int result, left = ProgLoadAttempts;
        do
            result = attempt();
        while (result == -EAGAIN && --left > 0);
        return result;
    }

    /// <summary>For a load that was still EAGAIN after every attempt: the kernel said nothing about the program.</summary>
    internal static BpfException Interrupted(string operation) =>
        new($"{operation} failed with EAGAIN: signals interrupted all {ProgLoadAttempts} attempts to load the program.", EAGAIN);

    // __NR_bpf differs per architecture; there is no portable constant.
    private static readonly long BpfNr = RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => 321,
        Architecture.Arm64 => 280,
        Architecture.Arm => 386,
        _ => -1,
    };

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static partial long Syscall(long number, long cmd, void* attr, uint size);

    /// <summary>
    /// Issues one bpf(2) command. Returns the non-negative result (an fd for
    /// create/load commands, 0 otherwise), or the negated errno on failure.
    /// </summary>
    internal static int Invoke<TAttr>(BpfCmd cmd, ref TAttr attr) where TAttr : unmanaged
    {
        if (BpfNr < 0)
            throw new PlatformNotSupportedException(
                $"No __NR_bpf known for {RuntimeInformation.ProcessArchitecture}.");

        fixed (TAttr* p = &attr)
        {
            long result = Syscall(BpfNr, (long)cmd, p, (uint)sizeof(TAttr));
            return result >= 0 ? (int)result : -Marshal.GetLastPInvokeError();
        }
    }

    internal static BpfMapHandle CreateMap(
        BpfMapType type, uint keySize, uint valueSize, uint maxEntries,
        uint flags = 0, string? name = null, MapBtf btf = default, uint innerMapFd = 0, ulong mapExtra = 0)
    {
        MemlockLimit.EnsureRaised();
        int result = TryCreateMap(type, keySize, valueSize, maxEntries, flags, name, btf, innerMapFd, mapExtra);
        if (result < 0)
        {
            int errno = -result;
            // EINVAL is also what a kernel says about a map type it has never heard
            // of; ask the probe so that case gets a "too old" error, not a bare errno.
            if (errno == EINVAL && !KernelFeatures.Running.HasMapType(type))
                throw KernelFeatureCatalog.Unsupported(type, errno);
            throw TranslateError(errno, $"BPF_MAP_CREATE ({type})");
        }

        var handle = new BpfMapHandle();
        handle.SetFd(result);
        return handle;
    }

    /// <summary>BPF_MAP_CREATE without any error interpretation: the new fd, or the
    /// negated errno. The feature probes build on this, so it must never probe.
    /// A map the kernel refuses with <paramref name="btf"/>'s types is asked for again
    /// without them: ring buffers, queues, stacks and others take none, and which do
    /// varies by kernel (libbpf does the same).</summary>
    internal static int TryCreateMap(
        BpfMapType type, uint keySize, uint valueSize, uint maxEntries, uint flags, string? name, MapBtf btf = default,
        uint innerMapFd = 0, ulong mapExtra = 0)
    {
        var attr = new MapCreateAttr
        {
            MapType = (uint)type,
            KeySize = keySize,
            ValueSize = valueSize,
            MaxEntries = maxEntries,
            MapFlags = flags,
            InnerMapFd = innerMapFd,
            MapExtra = mapExtra,
        };
        CopyName(name, attr.MapName);
        if (btf.HasTypes)
        {
            attr.BtfFd = (uint)btf.Fd;
            attr.BtfKeyTypeId = btf.KeyTypeId;
            attr.BtfValueTypeId = btf.ValueTypeId;
            int typed = Invoke(BpfCmd.MapCreate, ref attr);
            // A storage map takes nothing without its types: the first answer is the one that says why.
            if (typed >= 0 || RequiresBtf(type))
                return typed;
            attr.BtfFd = attr.BtfKeyTypeId = attr.BtfValueTypeId = 0;
        }
        return Invoke(BpfCmd.MapCreate, ref attr);
    }

    /// <summary>The map types the kernel only creates with the BTF types of their keys and values.</summary>
    internal static bool RequiresBtf(BpfMapType type) =>
        type is BpfMapType.SkStorage or BpfMapType.InodeStorage or BpfMapType.TaskStorage or BpfMapType.CgrpStorage;

    /// <summary>BPF_BTF_LOAD: the kernel's copy of an object's types, which maps and programs name theirs in.</summary>
    /// <exception cref="BpfException">The kernel refused it; the message ends with what its log said.</exception>
    internal static BpfBtfHandle LoadBtf(ReadOnlySpan<byte> btf)
    {
        MemlockLimit.EnsureRaised();
        int result = TryLoadBtf(btf, out _, withLog: false);
        if (result < 0)
        {
            int errno = -result;
            if (errno == EPERM)
                throw TranslateError(errno, "BPF_BTF_LOAD");
            // Again with the log, to say why. The errno stays the first one: a log that overflows changes it.
            result = TryLoadBtf(btf, out string log, withLog: true);
            if (result < 0)
            {
                var tail = string.Join(" | ", log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).TakeLast(4));
                throw new BpfException(
                    $"BPF_BTF_LOAD failed with errno {errno}." + (tail.Length > 0 ? $" Kernel log ends: {(tail.Length > 600 ? tail[^600..] : tail)}" : ""),
                    errno);
            }
        }

        var handle = new BpfBtfHandle();
        handle.SetFd(result);
        return handle;
    }

    /// <summary>BPF_BTF_LOAD without any error interpretation: the new fd, or the negated errno. The feature probes build on this.</summary>
    internal static int TryLoadBtf(ReadOnlySpan<byte> btf, out string log, bool withLog)
    {
        var logBuf = withLog ? new byte[1024 * 1024] : [];
        fixed (byte* btfPtr = btf)
        fixed (byte* logPtr = logBuf)
        {
            var attr = new BtfLoadAttr { Btf = (ulong)btfPtr, BtfSize = (uint)btf.Length };
            if (withLog)
            {
                attr.BtfLogLevel = 1;
                attr.BtfLogSize = (uint)logBuf.Length;
                attr.BtfLogBuf = (ulong)logPtr;
            }

            int result = Invoke(BpfCmd.BtfLoad, ref attr);
            int nul = Array.IndexOf<byte>(logBuf, 0);
            log = Encoding.ASCII.GetString(logBuf, 0, nul < 0 ? logBuf.Length : nul);
            return result;
        }
    }

    /// <summary>BPF_OBJ_GET_INFO_BY_FD: fills <paramref name="info"/> with what the kernel says of a map, program or BTF, as far as it is long.</summary>
    internal static void GetInfo(BpfFdHandle handle, Span<byte> info)
    {
        fixed (byte* infoPtr = info)
        {
            var attr = new ObjInfoByFdAttr { BpfFd = (uint)handle.Fd, InfoLen = (uint)info.Length, Info = (ulong)infoPtr };
            int result = Invoke(BpfCmd.ObjGetInfoByFd, ref attr);
            if (result < 0) throw TranslateError(-result, "BPF_OBJ_GET_INFO_BY_FD");
        }
    }

    /// <summary>The id the kernel gave a loaded program (struct bpf_prog_info's second field).</summary>
    internal static uint GetProgramId(BpfProgHandle program)
    {
        Span<byte> info = stackalloc byte[2 * sizeof(uint)];
        GetInfo(program, info);
        return BinaryPrimitives.ReadUInt32LittleEndian(info[sizeof(uint)..]);
    }

    internal static bool LookupElem(BpfMapHandle map, void* key, void* value)
    {
        var attr = new MapElemAttr { MapFd = (uint)map.Fd, Key = (ulong)key, Value = (ulong)value };
        int result = Invoke(BpfCmd.MapLookupElem, ref attr);
        if (result == -ENOENT) return false;
        if (result < 0) throw TranslateMapError(map, -result, "BPF_MAP_LOOKUP_ELEM");
        return true;
    }

    /// <summary>BPF_MAP_LOOKUP_AND_DELETE_ELEM: copies a value out and removes it, which is what taking a value off a queue or a stack is. False when there is none.</summary>
    internal static bool LookupAndDeleteElem(BpfMapHandle map, void* key, void* value)
    {
        var attr = new MapElemAttr { MapFd = (uint)map.Fd, Key = (ulong)key, Value = (ulong)value };
        int result = Invoke(BpfCmd.MapLookupAndDeleteElem, ref attr);
        if (result == -ENOENT) return false;
        if (result < 0) throw TranslateMapError(map, -result, "BPF_MAP_LOOKUP_AND_DELETE_ELEM");
        return true;
    }

    internal static void UpdateElem(BpfMapHandle map, void* key, void* value, MapUpdateFlags flags)
    {
        int result = TryUpdateElem(map, key, value, flags);
        if (result < 0) throw TranslateMapError(map, -result, "BPF_MAP_UPDATE_ELEM");
    }

    /// <summary>UPDATE_ELEM without any error interpretation: 0, or the negated errno.</summary>
    internal static int TryUpdateElem(BpfMapHandle map, void* key, void* value, MapUpdateFlags flags)
    {
        var attr = new MapElemAttr
        {
            MapFd = (uint)map.Fd, Key = (ulong)key, Value = (ulong)value, Flags = (ulong)flags,
        };
        return Invoke(BpfCmd.MapUpdateElem, ref attr);
    }

    /// <summary>
    /// One of the batch commands, without any error interpretation: 0, or the negated errno. <paramref name="count"/> goes in as how many elements there is room for, or
    /// to do, and comes back as how many were done; a kernel that refuses the command before it starts may leave it as it was.
    /// </summary>
    internal static int MapBatch(BpfCmd command, BpfMapHandle map, void* inBatch, void* outBatch, void* keys, void* values, ref uint count)
    {
        var attr = new MapBatchAttr
        {
            MapFd = (uint)map.Fd, InBatch = (ulong)inBatch, OutBatch = (ulong)outBatch, Keys = (ulong)keys, Values = (ulong)values, Count = count,
        };
        int result = Invoke(command, ref attr);
        count = attr.Count;
        return result;
    }

    /// <summary>
    /// LOOKUP_BATCH on no map, without any error interpretation: -EBADF from a kernel with the batch commands, -EINVAL from one that does not know them. The feature
    /// probe builds on this.
    /// </summary>
    internal static int TryMapBatchOnNoMap()
    {
        var attr = new MapBatchAttr { MapFd = uint.MaxValue };
        return Invoke(BpfCmd.MapLookupBatch, ref attr);
    }

    /// <summary>UPDATE_ELEM with caller-supplied raw key/value bytes, for maps whose
    /// key and value sizes are only known at runtime (e.g. global-data array maps).</summary>
    internal static void UpdateElem(
        BpfMapHandle map, ReadOnlySpan<byte> key, ReadOnlySpan<byte> value, MapUpdateFlags flags)
    {
        fixed (byte* k = key)
        fixed (byte* v = value)
        {
            UpdateElem(map, k, v, flags);
        }
    }

    /// <summary>BPF_MAP_FREEZE: no further writes from userspace, ever. Combined with
    /// BPF_F_RDONLY_PROG this makes the contents constants the verifier can fold.</summary>
    internal static void FreezeMap(BpfMapHandle map)
    {
        var attr = new MapFreezeAttr { MapFd = (uint)map.Fd };
        int result = Invoke(BpfCmd.MapFreeze, ref attr);
        if (result < 0) throw TranslateError(-result, "BPF_MAP_FREEZE");
    }

    internal static bool DeleteElem(BpfMapHandle map, void* key)
    {
        int result = TryDeleteElem(map, key);
        if (result == -ENOENT) return false;
        if (result < 0) throw TranslateMapError(map, -result, "BPF_MAP_DELETE_ELEM");
        return true;
    }

    /// <summary>DELETE_ELEM without any error interpretation: 0, or the negated errno.</summary>
    internal static int TryDeleteElem(BpfMapHandle map, void* key)
    {
        var attr = new MapElemAttr { MapFd = (uint)map.Fd, Key = (ulong)key };
        return Invoke(BpfCmd.MapDeleteElem, ref attr);
    }

    /// <summary>GET_NEXT_KEY. Pass null prevKey to get the first key.</summary>
    internal static bool GetNextKey(BpfMapHandle map, void* prevKey, void* nextKey)
    {
        var attr = new MapElemAttr { MapFd = (uint)map.Fd, Key = (ulong)prevKey, Value = (ulong)nextKey };
        int result = Invoke(BpfCmd.MapGetNextKey, ref attr);
        if (result == -ENOENT) return false; // no more keys
        if (result < 0) throw TranslateMapError(map, -result, "BPF_MAP_GET_NEXT_KEY");
        return true;
    }

    /// <summary>Loads a program. <paramref name="expectedAttachType"/> and
    /// <paramref name="attachBtfId"/> are the load-time attach target that fentry/fexit
    /// programs need (zero for every other type); <paramref name="attachProgFd"/> is the
    /// program that id is in the BTF of, where the target is a function of a program and
    /// not of the kernel (0 for the kernel).</summary>
    internal static BpfProgHandle LoadProgram(
        BpfProgType type, ReadOnlySpan<BpfInsn> insns, string license = "GPL", string? name = null,
        uint expectedAttachType = 0, uint attachBtfId = 0, ProgramBtfInfo btf = default, uint progFlags = 0, int attachProgFd = 0, int[]? fdArray = null)
    {
        MemlockLimit.EnsureRaised();
        // The kernel looks for a program's functions in a map of its data for the first load that uses the map, and a second load would complain of
        // not finding them. A program that calls through a register is asked for its log at once, in a buffer large enough to need no second try.
        var callsThroughRegisters = false;
        foreach (var insn in insns)
            callsThroughRegisters |= insn.OpCode == Asm.CallXOpCode;
        string log = "";
        int result = callsThroughRegisters
            ? TryLoadProgram(type, insns, license, name, out log, withLog: true, expectedAttachType, attachBtfId,
                             logBytes: 16 * 1024 * 1024, btf: btf, progFlags: progFlags, attachProgFd: attachProgFd, fdArray: fdArray)
            : TryLoadProgram(type, insns, license, name, out _, withLog: false, expectedAttachType, attachBtfId, btf: btf, progFlags: progFlags, attachProgFd: attachProgFd,
                             fdArray: fdArray);
        if (result < 0 && (-result is EACCES or EINVAL or EFAULT || (callsThroughRegisters && -result == ENOSPC)))
        {
            // Retry with the verifier log enabled so the exception can carry it.
            if (!callsThroughRegisters)
                result = TryLoadProgram(type, insns, license, name, out log, withLog: true, expectedAttachType, attachBtfId, btf: btf, progFlags: progFlags, attachProgFd: attachProgFd,
                                        fdArray: fdArray);
            // Before 6.4 a log that does not fit is cut off at its end, where the reason is, and line info makes logs long: ask for a bigger one.
            if (result == -ENOSPC && !callsThroughRegisters)
                result = TryLoadProgram(type, insns, license, name, out log, withLog: true, expectedAttachType, attachBtfId,
                                        logBytes: 16 * 1024 * 1024, btf: btf, progFlags: progFlags, attachProgFd: attachProgFd, fdArray: fdArray);
            if (result < 0 && result != -EAGAIN && log.Length > 0)
            {
                // What an older kernel says of such a program depends on what it looks at first: ask it whether it knows the instruction.
                if (callsThroughRegisters && !KernelFeatures.Running.HasIndirectCalls)
                    throw new BpfFeatureUnsupportedException("calls through a function pointer (callx)", "7.4", -result) { VerifierLog = log };
                // What the loader poisoned for global data this kernel cannot hold is a feature gap too.
                if (KernelFeatureCatalog.RejectedHelper(log) == BpfLinker.NotCreatedMapLoad)
                    throw new BpfFeatureUnsupportedException(
                        "per-CPU global data (the object's .percpu variables, which the program reads or writes)", "7.3", -result) { VerifierLog = log };

                // A helper this kernel lacks (or doesn't offer this program type) is a
                // feature gap, not a program bug: say which, and since when.
                if (KernelFeatureCatalog.RejectedHelper(log) is { } helper &&
                    helper != CoreRelocator.PoisonCallImm &&
                    KernelFeatures.CanProbeHelpers(type) &&
                    !KernelFeatures.Running.HasHelper(type, helper))
                {
                    var unsupported = KernelFeatureCatalog.Unsupported(type, helper, -result);
                    unsupported.VerifierLog = log;
                    throw unsupported;
                }
                throw new BpfVerifierException(log, -result);
            }
        }
        if (result >= 0)
        {
            var handle = new BpfProgHandle();
            handle.SetFd(result);
            return handle;
        }

        int errno = -result;
        if (errno == EAGAIN)
            throw Interrupted($"BPF_PROG_LOAD ({type})");
        if (errno == E2BIG)
        {
            // The log says whether the program is long or too much work to verify.
            // A verifier that gave up has walked a lot: ask for a log big enough to hold a good part of it.
            var tooBigLog = log;
            if (!callsThroughRegisters)
                TryLoadProgram(type, insns, license, name, out tooBigLog, withLog: true, expectedAttachType, attachBtfId, logBytes: 8 * 1024 * 1024, btf: btf,
                               progFlags: progFlags, attachProgFd: attachProgFd, fdArray: fdArray);
            throw new BpfProgramTooLargeException(insns.Length, errno, tooBigLog);
        }
        // An unknown program type is rejected with EINVAL before the verifier runs,
        // so there is no log; the probe tells it apart from other EINVALs.
        if (errno == EINVAL && !KernelFeatures.Running.HasProgramType(type))
            throw KernelFeatureCatalog.Unsupported(type, errno);
        if (errno == EINVAL && CgroupAttachment.MissingHook(type, expectedAttachType, errno) is { } missingHook)
            throw missingHook;
        if (errno == EINVAL && (progFlags & KernelFeatures.XdpHasFragsFlag) != 0 && !KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.XdpFrags))
            throw KernelFeatureCatalog.Unsupported(BpfAttachFeature.XdpFrags, errno);
        throw TranslateError(errno, $"BPF_PROG_LOAD ({type})");
    }

    /// <summary>The size of bpf_prog_load's license buffer, terminator included.</summary>
    internal const int LicenseSize = 128;

    /// <summary>Writes a license NUL-terminated, cut off where the kernel stops reading: it does not refuse a longer one.</summary>
    internal static void CopyLicense(string license, Span<byte> destination)
    {
        int length = Math.Min(license.Length, destination.Length - 1);
        Encoding.ASCII.GetBytes(license.AsSpan(0, length), destination);
        destination[length] = 0;
    }

    /// <summary>BPF_PROG_LOAD without any error interpretation: the new fd, or the
    /// negated errno, plus the verifier log when <paramref name="withLog"/> is set
    /// (empty otherwise). A load that signals interrupt is made again (<see cref="ProgLoadAttempts"/>).
    /// The feature probes build on this, so it must never probe.</summary>
    internal static int TryLoadProgram(
        BpfProgType type, ReadOnlySpan<BpfInsn> insns, string license, string? name,
        out string log, bool withLog, uint expectedAttachType = 0, uint attachBtfId = 0, int logBytes = 256 * 1024,
        ProgramBtfInfo btf = default, uint progFlags = 0, int attachProgFd = 0, int[]? fdArray = null)
    {
        // The kernel only takes a syscall program as one that may sleep.
        if (type == BpfProgType.Syscall)
            progFlags |= SleepableFlag;

        Span<byte> licenseBytes = stackalloc byte[LicenseSize];
        CopyLicense(license, licenseBytes);

        var logBuf = withLog ? new byte[logBytes] : [];
        fixed (BpfInsn* insnPtr = insns)
        fixed (byte* licensePtr = licenseBytes)
        fixed (byte* logPtr = logBuf)
        fixed (byte* funcInfoPtr = btf.FuncInfo)
        fixed (byte* lineInfoPtr = btf.LineInfo)
        fixed (int* fdArrayPtr = fdArray)
        {
            var attr = new ProgLoadAttr
            {
                ProgType = (uint)type,
                InsnCnt = (uint)insns.Length,
                Insns = (ulong)insnPtr,
                License = (ulong)licensePtr,
                ExpectedAttachType = expectedAttachType,
                AttachBtfId = attachBtfId,
                AttachBtfObjFd = (uint)attachProgFd, // attach_prog_fd and attach_btf_obj_fd are one member
                ProgFlags = progFlags,
                FdArray = (ulong)fdArrayPtr,
            };
            CopyName(name, attr.ProgName);
            if (btf.FuncInfoCount > 0 || btf.LineInfoCount > 0)
            {
                attr.ProgBtfFd = (uint)btf.BtfFd;
                attr.FuncInfoRecSize = ProgramBtfInfo.FuncInfoSize;
                attr.FuncInfo = (ulong)funcInfoPtr;
                attr.FuncInfoCnt = (uint)btf.FuncInfoCount;
                attr.LineInfoRecSize = ProgramBtfInfo.LineInfoSize;
                attr.LineInfo = (ulong)lineInfoPtr;
                attr.LineInfoCnt = (uint)btf.LineInfoCount;
            }
            if (withLog)
            {
                attr.LogLevel = 1;
                attr.LogSize = (uint)logBuf.Length;
                attr.LogBuf = (ulong)logPtr;
            }

            var request = attr; // a lambda cannot capture attr, whose name field has had its address taken
            Func<int> load = () =>
            {
                if (logBuf.Length > 0)
                    logBuf[0] = 0; // the log is this attempt's alone
                return Invoke(BpfCmd.ProgLoad, ref request);
            };
            var hook = ProgLoadHook;
            int result = RetryWhileInterrupted(hook is null ? load : () => hook(logBuf, load));
            int nul = Array.IndexOf<byte>(logBuf, 0);
            log = Encoding.ASCII.GetString(logBuf, 0, nul < 0 ? logBuf.Length : nul);
            return result;
        }
    }

    /// <summary>Runs a program via BPF_PROG_TEST_RUN and returns its return value.</summary>
    internal static uint ProgTestRun(BpfProgHandle prog, ReadOnlySpan<byte> dataIn, uint repeat)
    {
        fixed (byte* dataPtr = dataIn)
        {
            var attr = new ProgTestRunAttr
            {
                ProgFd = (uint)prog.Fd,
                DataSizeIn = (uint)dataIn.Length,
                DataIn = (ulong)dataPtr,
                Repeat = repeat,
            };
            int result = Invoke(BpfCmd.ProgTestRun, ref attr);
            if (result < 0) throw TranslateError(-result, "BPF_PROG_TEST_RUN");
            return attr.Retval;
        }
    }

    /// <summary>BPF_PROG_TEST_RUN with what <paramref name="options"/> says: what it handed back, with the outputs cut to the sizes the kernel reports.</summary>
    internal static BpfTestRunResult ProgTestRun(BpfProgHandle prog, BpfTestRunOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.DataOutSize, nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegative(options.ContextOutSize, nameof(options));
        var dataOut = new byte[options.DataOutSize];
        var contextOut = new byte[options.ContextOutSize];
        using var dataIn = options.Data.Pin();
        using var contextIn = options.Context.Pin();
        fixed (byte* dataOutPtr = dataOut)
        fixed (byte* contextOutPtr = contextOut)
        {
            var attr = new ProgTestRunAttr
            {
                ProgFd = (uint)prog.Fd,
                DataSizeIn = (uint)options.Data.Length,
                DataIn = options.Data.IsEmpty ? 0 : (ulong)dataIn.Pointer,
                DataSizeOut = (uint)dataOut.Length,
                DataOut = dataOut.Length == 0 ? 0 : (ulong)dataOutPtr,
                CtxSizeIn = (uint)options.Context.Length,
                CtxIn = options.Context.IsEmpty ? 0 : (ulong)contextIn.Pointer,
                CtxSizeOut = (uint)contextOut.Length,
                CtxOut = contextOut.Length == 0 ? 0 : (ulong)contextOutPtr,
                Repeat = options.Repeat,
                Flags = (uint)options.Flags,
                Cpu = options.Cpu,
                BatchSize = options.BatchSize,
            };
            int result = Invoke(BpfCmd.ProgTestRun, ref attr);
            if (result < 0)
                throw TranslateError(-result, "BPF_PROG_TEST_RUN");
            // A program type that hands nothing back leaves a size as it was given, so from those the caller asks for none.
            return new BpfTestRunResult(
                attr.Retval,
                dataOut.AsSpan(0, (int)Math.Min(attr.DataSizeOut, (uint)dataOut.Length)).ToArray(),
                contextOut.AsSpan(0, (int)Math.Min(attr.CtxSizeOut, (uint)contextOut.Length)).ToArray(),
                attr.Duration);
        }
    }

    /// <summary>
    /// BPF_LINK_CREATE without any error interpretation: the new link fd, or the
    /// negated errno. Attachment decides what an error means, because the same
    /// EINVAL is how a kernel without the attach type answers (docs/attach/how-attaching-works.md).
    /// </summary>
    internal static int TryCreateLink(
        BpfProgHandle prog, uint targetIfindex, BpfAttachType attachType, uint flags)
    {
        var attr = new LinkCreateAttr
        {
            ProgFd = (uint)prog.Fd,
            TargetIfindex = targetIfindex,
            AttachType = (uint)attachType,
            Flags = flags,
        };
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }

    /// <summary>BPF_PROG_ATTACH without error interpretation: 0, or the negated errno.</summary>
    internal static int TryProgAttach(int targetFd, BpfProgHandle prog, BpfAttachType attachType, uint flags)
    {
        var attr = new ProgAttachAttr
        {
            TargetFd = (uint)targetFd,
            AttachBpfFd = (uint)prog.Fd,
            AttachType = (uint)attachType,
            AttachFlags = flags,
        };
        return Invoke(BpfCmd.ProgAttach, ref attr);
    }

    /// <summary>BPF_PROG_DETACH of one specific program: 0, or the negated errno.</summary>
    internal static int TryProgDetach(int targetFd, BpfProgHandle prog, BpfAttachType attachType)
    {
        var attr = new ProgAttachAttr
        {
            TargetFd = (uint)targetFd,
            AttachBpfFd = (uint)prog.Fd,
            AttachType = (uint)attachType,
        };
        return Invoke(BpfCmd.ProgDetach, ref attr);
    }

    /// <summary>BPF_RAW_TRACEPOINT_OPEN of a BTF-typed tracing program (no tracepoint
    /// name): the new link fd, or the negated errno.</summary>
    internal static int TryRawTracepointOpen(BpfProgHandle prog)
    {
        var attr = new RawTracepointOpenAttr { ProgFd = (uint)prog.Fd };
        return Invoke(BpfCmd.RawTracepointOpen, ref attr);
    }

    /// <summary>An error of a map operation: EPERM on a map opened for less than the operation needs is that, not a missing capability.</summary>
    internal static BpfException TranslateMapError(BpfMapHandle map, int errno, string operation) =>
        errno == EPERM && map.Access != BpfMapAccess.ReadWrite
            ? new BpfPermissionException(operation, errno, $"The map was opened {(map.Access == BpfMapAccess.ReadOnly ? "read" : "write")}-only (BpfMapAccess).")
            : TranslateError(errno, operation);

    internal static BpfException TranslateError(int errno, string operation) => errno switch
    {
        EPERM => new BpfPermissionException(operation, errno, MemlockLimit.EpermHint()),
        ENOTSUPP or EOPNOTSUPP => new BpfFeatureUnsupportedException(operation, errno),
        EEXIST => new BpfException($"{operation} failed with EEXIST (key already exists).", errno),
        _ => new BpfException($"{operation} failed with errno {errno}.", errno),
    };

    /// <summary>Copies an object name into a fixed 16-byte kernel name field (15 chars max, NUL-padded).</summary>
    private static void CopyName(string? name, byte* dest)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (name.Length > 15)
            throw new ArgumentException($"BPF object names are limited to 15 characters: '{name}'.");
        foreach (char c in name)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && c != '.')
                throw new ArgumentException($"Invalid character '{c}' in BPF object name '{name}'.");
        }
        for (int i = 0; i < name.Length; i++) dest[i] = (byte)name[i];
    }
}
