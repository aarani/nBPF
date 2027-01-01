using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// A relocated and loaded compiled BPF object (a clang `.bpf.o`): CO-RE
/// relocations applied against the target kernel's BTF, every map created,
/// every global-data section materialized, every program accepted by the
/// verifier. Owns all the resulting fds. Externs (<c>__ksym</c>, <c>__kconfig</c>,
/// kernel functions) are resolved against the running kernel.
/// Programs are not attached on load; attach them yourself, e.g. with
/// <see cref="BpfProgram.AttachTracepoint(PerfEventAttachMechanism)"/>,
/// <see cref="BpfProgram.AttachKprobe(PerfEventAttachMechanism)"/>,
/// <see cref="BpfProgram.AttachCgroup(string, CgroupAttachMechanism)"/>,
/// <see cref="BpfProgram.AttachTc(string, TcAttachMechanism, BpfAttachOrder)"/>,
/// <see cref="BpfProgram.AttachTracing"/> or
/// <see cref="BpfProgram.AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.
/// </summary>
public sealed class BpfObject : IDisposable
{
    /// <summary>User maps by BTF name ("events", "counts") plus the global-data
    /// array maps by section name (".rodata", ".data", ".bss", and any <c>.rodata.*</c>, <c>.data.*</c>, <c>.bss.*</c>), and the per-CPU array of each
    /// <c>.percpu</c> and <c>.percpu.*</c> section, where the kernel has per-CPU global data (7.3).</summary>
    public IReadOnlyDictionary<string, BpfObjectMap> Maps { get; }

    /// <summary>Loaded programs keyed by C function name ("handle_exec").</summary>
    public IReadOnlyDictionary<string, BpfProgram> Programs { get; }

    /// <summary>The object's struct_ops implementations by variable name (the class's, for a C# program), each registered with <see cref="BpfStructOps.Attach"/>.</summary>
    public IReadOnlyDictionary<string, BpfStructOps> StructOps { get; }

    /// <summary>
    /// The object's BTF as the kernel has it: what its maps, programs and line numbers name their types in. Null when the object has none, or the kernel
    /// refused it, which <see cref="BtfError"/> then says.
    /// </summary>
    public BpfBtfHandle? BtfHandle { get; }

    /// <summary>
    /// Why the kernel refused the object's BTF, or null. The object is loaded all the same, without it: no line numbers in the verifier's log or in
    /// <c>bpftool</c>, and no types on its maps.
    /// </summary>
    public string? BtfError { get; }

    /// <summary>
    /// The paths this load pinned a map or a program at, which were free before it. A map it took from a pin that was there already is not among them.
    /// </summary>
    public IReadOnlyList<string> CreatedPins { get; private init; } = [];

    private readonly Dictionary<string, GlobalVariable> _globals;

    // The variables of .percpu sections, each with its section.
    private Dictionary<string, string> _perCpuGlobals = [];

    /// <summary>The BTF of the modules whose structures the object implements, which their maps are made with.</summary>
    private readonly IReadOnlyList<BpfBtfHandle> _moduleBtfs;

    /// <summary>Where a global variable is: the section it is in, and its place there.</summary>
    internal readonly record struct GlobalVariable(BpfObjectMap Section, int Offset, int Size);

    private BpfObject(
        Dictionary<string, BpfObjectMap> maps, Dictionary<string, BpfProgram> programs, Dictionary<string, BpfStructOps> structOps,
        Dictionary<string, GlobalVariable> globals, BpfBtfHandle? btf, string? btfError, IReadOnlyList<BpfBtfHandle> moduleBtfs)
    {
        _moduleBtfs = moduleBtfs;
        Maps = maps;
        Programs = programs;
        StructOps = structOps;
        _globals = globals;
        BtfHandle = btf;
        BtfError = btfError;
    }

    /// <summary>
    /// A global variable of the program, by name, to read and write while it runs (a <c>static</c> field of a C# program that is not <c>readonly</c>; a <c>static readonly</c> one can be read, and set
    /// before load with <see cref="BpfLoadOptions.Constants"/>). <typeparamref name="T"/> has to be the variable's size.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The object has no global of that name.</exception>
    /// <exception cref="ArgumentException"><typeparamref name="T"/> is not the size of the variable.</exception>
    /// <exception cref="InvalidOperationException">The variable is per-CPU (<c>.percpu</c>): it is read and written through its section's map.</exception>
    public unsafe BpfGlobal<T> Global<T>(string name) where T : unmanaged
    {
        if (_perCpuGlobals.TryGetValue(name, out var perCpu))
            throw new InvalidOperationException(
                $"'{name}' is a per-CPU variable: every CPU has its own copy of section '{perCpu}'. Read and write it with Maps[\"{perCpu}\"].AsPerCpu<int, T>(), " +
                "where T is the whole section.");
        if (!_globals.TryGetValue(name, out var variable))
            throw new KeyNotFoundException($"The object has no global variable named '{name}'.");
        if (sizeof(T) != variable.Size)
            throw new ArgumentException($"'{name}' is {variable.Size} bytes, and {typeof(T).Name} is {sizeof(T)}.");
        return new BpfGlobal<T>(variable.Section.Section!, variable.Offset);
    }

    /// <summary>
    /// Loads the object a C# program was compiled to, found by the program's type: <c>BpfObject.Load(typeof(XdpDrop))</c>, where <c>XdpDrop</c> is a
    /// <c>[BpfObject]</c> class. The object is embedded in a project's assembly when it references the program's project and has Nbpf.Core's build
    /// targets (they come with the Nbpf.Core and Nbpf.Userspace.All packages), so no file is looked for. A type is taken, not a type argument, because a
    /// <c>[BpfObject]</c> class is static. It works in an application published with NativeAOT or as a single file.
    /// </summary>
    /// <remarks>
    /// <para>The loaded assemblies are searched for the object, in this order:</para>
    /// <list type="number">
    /// <item>those of the load context the program's assembly is in: the entry assembly (the application) if it has the object, else the others that do;</item>
    /// <item>when none of those has it, those of the other load contexts, in the same way.</item>
    /// </list>
    /// <para>
    /// So the application's own copy is the one loaded, whoever calls: a library does not get its own where the application's differs. Where the
    /// application has none and several other assemblies do, their copies have to be the same. A generated skeleton class searches nothing: it reads the
    /// object from the assembly it was generated in.
    /// </para>
    /// </remarks>
    /// <exception cref="FileNotFoundException">No loaded assembly has the object; the message says what the build needs.</exception>
    /// <exception cref="InvalidOperationException">Several assemblies, none of them the entry assembly, have copies of the object that differ.</exception>
    public static BpfObject Load(Type program, BpfLoadOptions? options = null) => Load(EmbeddedObjects.Read(program), options);

    public static BpfObject Load(byte[] objectFile, BpfLoadOptions? options = null)
    {
        var features = options?.Features ?? KernelFeatures.Running;
        // Parsed at most once, and only if CO-RE or a BTF-typed program needs it; the modules' only for what the kernel's own has not.
        using var kernel = KernelTypes.Running(features);
        var moduleBtfs = new List<BpfBtfHandle>(); // what a struct_ops map is made with after the load, which the object keeps
        var (elf, rawBtf, btf, extInfo, externs) = Open(objectFile, options, kernel);
        var report = options?.OnFallback;
        void Fallback(BpfFallbackKind kind, string? subject, string message) => report?.Invoke(new BpfFallback(kind, subject, message));

        var maps = new Dictionary<string, BpfObjectMap>();
        var programs = new Dictionary<string, BpfProgram>();
        var pins = new LoadPins(options);
        BpfBtfHandle? btfHandle = null;
        try
        {
            foreach (var taken in externs.Fallbacks)
                report?.Invoke(taken);

            string? btfError = null;
            if (rawBtf is not null)
            {
                var lacked = new List<BpfBtfFeature>();
                (btfHandle, btfError) = LoadBtf(BtfExternFixup.Apply(rawBtf, externs.ConfigLayout), features, lacked);
                if (btfError is not null)
                    Fallback(BpfFallbackKind.BtfNotLoaded, null,
                        $"The object is loaded without its BTF, which the kernel refused: no source lines in the verifier's log, and no types on maps. {btfError}");
                else if (lacked.Count > 0)
                    Fallback(BpfFallbackKind.BtfRewritten, null,
                        $"The object's BTF is rewritten for this kernel, which does not know: {string.Join(", ", lacked)}.");
            }
            var btfStrings = btfHandle is not null && extInfo is not null ? BtfRecords.StringOffsets(rawBtf!) : null;

            var unplaced = new HashSet<string>(options?.Constants?.Keys ?? []);
            var specs = BpfMapPlanner.Plan(elf, btf);
            var config = externs.Config;
            pins.CheckMaps(specs, config is not null);

            // As libbpf: a per-CPU global-data section is not made on a kernel that cannot hold one, and what reaches into it is poisoned.
            var notCreated = new HashSet<string>(StringComparer.Ordinal);
            if (specs.Any(IsPerCpuData) && !features.HasPerCpuData)
            {
                notCreated.UnionWith(specs.Where(IsPerCpuData).Select(s => s.Name));
                specs = specs.Where(s => !IsPerCpuData(s)).ToList();
                foreach (var name in notCreated)
                    Fallback(BpfFallbackKind.PerCpuDataNotCreated, name,
                        $"The per-CPU section '{name}' is not made, as this kernel has no per-CPU global data (Linux 7.3): a program that reads or writes it is refused.");
            }

            // What each read-only section was made with: the copies with pointers to a program's functions start from it.
            var readOnly = new Dictionary<string, BpfMapSpec>(StringComparer.Ordinal);

            foreach (var planned in specs)
            {
                var spec = WithDefaultSize(planned); // what a pinned map is compared with is what would be made
                var pin = pins.PathOf(spec);
                if (pin is not null && pins.TryReuse(spec, pin) is { } reused)
                {
                    maps.Add(spec.Name, reused); // first, so that a failure below closes it
                    AsReused(reused, spec, options, btfHandle);
                    continue;
                }

                var made = spec;
                if (GlobalDataSections.Classify(spec.Name) == GlobalDataKind.ReadOnly)
                    made = readOnly[spec.Name] = WithConstants(spec, btf, options?.Constants, unplaced);
                maps.Add(spec.Name, CreateMap(made, mmap: options?.DisableGlobalDataMmap != true, btfHandle, btfError));
                if (options?.DisableGlobalDataMmap != true && GlobalDataSections.Classify(spec.Name) is GlobalDataKind.Data or GlobalDataKind.Bss
                    && maps[spec.Name].Section is { IsMapped: false })
                    Fallback(BpfFallbackKind.GlobalsNotMapped, spec.Name,
                        $"The globals of '{spec.Name}' are read and written through map syscalls, as this kernel maps no map into a process (Linux 5.5).");
                if (pin is null || pins.TryPin(maps[spec.Name], pin))
                    continue;

                // Another loader pinned its map there since the look above: this one's goes, and theirs is taken.
                maps.Remove(spec.Name, out var lost);
                lost!.Section?.Dispose();
                lost.Handle.Dispose();
                var theirs = pins.ReuseOfAnother(spec, pin);
                maps.Add(spec.Name, theirs);
                AsReused(theirs, spec, options, btfHandle);
            }

            var arena = PlaceArena(specs, maps);
            if (arena is { Offset: 0 } && specs.FirstOrDefault(s => s.ArenaData is not null) is { } arenaSpec && !FullRangeValueOffsets.Value)
                Fallback(BpfFallbackKind.ArenaDataAtStart, arenaSpec.Name,
                    $"The global variables of the arena '{arenaSpec.Name}' are at its start, not at its end, as this kernel takes no offset that far (Linux 7.0).");
            // Maps that are in maps from the start; programs follow once they are loaded.
            FillSlots(specs, maps, programs, ofPrograms: false);

            // The configuration values, in a map the programs read and cannot write.
            if (config is not null)
            {
                var datasec = btf!.Find(".kconfig", BtfKind.Datasec)!;
                maps.Add(".kconfig", CreateMap(
                    new BpfMapSpec(".kconfig", BpfMapType.Array, 4, (uint)config.Length, 1, BpfMapCreateFlags.RdonlyProg, config, true, 0, (uint)datasec.Id),
                    mmap: false, btfHandle, btfError));
            }

            if (unplaced.Count > 0)
                throw new ArgumentException(
                    $"The object has no read-only global named {string.Join(", ", unplaced.Order().Select(n => $"'{n}'"))} (BpfLoadOptions.Constants).");

            var mapFds = maps.ToDictionary(m => m.Key, m => m.Value.Handle.Fd);
            string license = License(elf);
            var linkedPrograms = BpfLinker.Link(elf, mapFds, externs, arena, notCreated);
            pins.CheckPrograms(linkedPrograms);
            foreach (var name in options?.AttachTargets?.Keys ?? [])
                if (linkedPrograms.All(p => p.Name != name))
                    throw new ArgumentException($"The object has no program named '{name}' (BpfLoadOptions.AttachTargets).");
            var usdt = UsdtMaps.Of(maps);
            // A struct_ops program is loaded for the structure and member that name it, which the object's struct_ops variables say.
            var (structOps, slots) = LayOutStructOps(elf, btf, linkedPrograms, kernel, features);
            foreach (var (_, layout) in structOps)
                if (layout.Module is { } module && kernel.Keep(module) is { } kept)
                    moduleBtfs.Add(kept);
            // A struct_ops map is made with the object's BTF, unlike other maps, which only describe themselves with it.
            if (structOps.Count > 0 && btfHandle is null)
                throw new BpfException($"A struct_ops map needs the object's BTF, which the kernel refused: {btfError ?? "the object has none"}", 22);
            foreach (var linked in linkedPrograms)
            {
                var slot = default((uint Member, uint BtfId, int ModuleFd));
                // A struct_ops program no variable names has nothing to implement, and is not loaded (libbpf refuses the object, #157).
                if (linked.Type == BpfProgType.StructOps && !slots.TryGetValue(linked.Name, out slot))
                    continue;

                // Last step before the kernel sees it: swap helpers this kernel lacks
                // for older equivalents (docs/loader/kernel-feature-probes.md).
                HelperFallbacks.Apply(linked.Type, linked.Insns, features, (from, to) => Fallback(BpfFallbackKind.HelperReplaced, linked.Name,
                    $"Program '{linked.Name}' calls {KernelFeatureCatalog.DescribeHelper(to)} where it was compiled to call {KernelFeatureCatalog.DescribeHelper(from)}, " +
                    "which this kernel does not offer it."));
                // BTF-typed programs name what they attach to at load time, by its id in the
                // running kernel's BTF.
                var tracing = linked.Type is BpfProgType.Tracing or BpfProgType.Lsm
                    ? TracingAttachment.ParseSection(linked.SectionName)
                    : null;
                // cgroup programs are verified for the hook their section names, and
                // cgroup_sock_addr ones don't load at all without it.
                var cgroupHook = CgroupAttachment.ParseSection(linked.SectionName);
                // An freplace program, and an fentry or fexit program given a target, are loaded for a function of another program instead.
                var onProgram = ResolveProgramTarget(linked, tracing, options, btf, features);
                if (onProgram is not null && tracing is not null)
                    tracing = tracing with { Function = onProgram.Function, Module = null };
                if (onProgram is null)
                    KernelParameters.Check(linked.Name, btf, () => TryKernelBtf(kernel), Environment.OSVersion.Version);
                // A target in a module is named with the module's BTF.
                var (expectedAttachType, attachBtfId, moduleFd) = onProgram is not null
                    ? (tracing is null ? 0u : (uint)TracingAttachment.AttachTypeFor(tracing.AttachType), onProgram.BtfId, 0)
                    : tracing is not null
                    ? TracingAttachment.ResolveForLoad(tracing, kernel, features)
                    : linked.Type == BpfProgType.StructOps ? (slot.Member, slot.BtfId, slot.ModuleFd)
                    : (cgroupHook is { } hook ? (uint)hook : ProgSections.ExpectedAttachType(linked.SectionName), 0u, 0);
                // A program of a multi-probe section is loaded for the multi link where the kernel has it, and as a plain kprobe where not.
                BpfAttachType? multi = linked.Type != BpfProgType.Kprobe ? null
                    : ProgSections.IsKprobeMulti(linked.SectionName) && features.HasAttachFeature(BpfAttachFeature.KprobeMulti) ? BpfAttachType.TraceKprobeMulti
                    : ProgSections.IsUprobeMulti(linked.SectionName) && features.HasAttachFeature(BpfAttachFeature.UprobeMulti) ? BpfAttachType.TraceUprobeMulti
                    : null;
                // A session program is loaded for its link whatever the kernel has: there is nothing to fall back to.
                if (linked.Type == BpfProgType.Kprobe && ProgSections.SessionAttachType(linked.SectionName) is { } session)
                {
                    var (feature, since) = session == BpfAttachType.TraceKprobeSession
                        ? (BpfAttachFeature.KprobeSession, "6.12")
                        : (BpfAttachFeature.UprobeSession, "6.13");
                    if (!features.HasAttachFeature(feature))
                        throw new BpfFeatureUnsupportedException($"the session program '{linked.Name}' ({linked.SectionName})", since, errno: 22);
                    multi = session;
                }

                if (multi is { } multiType)
                    expectedAttachType = (uint)multiType;
                else if (linked.Type == BpfProgType.Kprobe && (ProgSections.IsKprobeMulti(linked.SectionName) || ProgSections.IsUprobeMulti(linked.SectionName)))
                    Fallback(BpfFallbackKind.PlainKprobeLoad, linked.Name,
                        $"Program '{linked.Name}' ({linked.SectionName}) is loaded as a plain kprobe program, as this kernel has no multi-probe link for it: it is " +
                        "attached with a probe for each function.");
                var flags = (tracing is { Sleepable: true } || linked.SectionName.StartsWith("struct_ops.s", StringComparison.Ordinal) ? BpfSyscall.SleepableFlag : 0)
                    | (ProgSections.IsXdpFrags(linked.SectionName) ? KernelFeatures.XdpHasFragsFlag : 0);

                var programBtf = btfStrings is null
                    ? default
                    : ProgramBtfInfo.For(btfHandle!.Fd, linked.Segments, extInfo!, btfStrings);

                BpfProgHandle handle;
                // The copies of read-only sections with this program's places of its functions: the program holds them once it is loaded.
                var copies = new List<BpfObjectMap>();
                try
                {
                    foreach (var pointers in linked.FunctionPointers)
                    {
                        var copy = CreateMap(WithPointers(readOnly[pointers.Section], pointers.Values), mmap: false, btf: null, btfError);
                        copies.Add(copy);
                        foreach (var load in pointers.Loads)
                            linked.Insns[load] = linked.Insns[load].WithImm(copy.Handle.Fd);
                    }

                    handle = BpfSyscall.LoadProgram(
                        linked.Type, linked.Insns, license, KernelName(linked.Name), expectedAttachType, attachBtfId, programBtf,
                        flags, onProgram?.Program.Handle.Fd ?? moduleFd, externs.FdArray);
                }
                catch (BpfVerifierException refused)
                {
                    // The log counts instructions of the linked program: say which program, and how it was put together.
                    refused.ProgramName = linked.Name;
                    refused.Segments = linked.Segments;
                    throw;
                }
                catch (BpfFeatureUnsupportedException missing)
                {
                    missing.ProgramName = linked.Name;
                    missing.Segments = linked.Segments;
                    throw;
                }
                catch (BpfProgramTooLargeException tooBig)
                {
                    tooBig.ProgramName = linked.Name;
                    tooBig.Segments = linked.Segments;
                    throw;
                }
                finally
                {
                    foreach (var copy in copies)
                        copy.Release();
                }

                programs.Add(linked.Name, new BpfProgram(handle, linked.Type, linked.SectionName, tracing, cgroupHook)
                {
                    LoadedForMulti = multi is not null,
                    Name = linked.Name,
                    OnFallback = report,
                    ProgramTarget = onProgram,
                    Usdt = linked.Type == BpfProgType.Kprobe ? usdt : null,
                });
            }

            FillSlots(specs, maps, programs, ofPrograms: true);
            pins.PinPrograms(programs);
            foreach (var map in maps.Values)
                map.OnFallback = report;

            var implementations = structOps.ToDictionary(o => o.Definition.Name, o => new BpfStructOps(o.Definition, o.Layout, programs, btfHandle!, report));
            return new BpfObject(maps, programs, implementations, GlobalsOf(btf, maps), btfHandle, btfError, moduleBtfs)
            {
                _perCpuGlobals = PerCpuGlobalsOf(elf, btf),
                CreatedPins = [.. pins.Made],
            };
        }
        catch
        {
            pins.Undo();
            foreach (var program in programs.Values) program.Dispose();
            foreach (var map in maps.Values) map.Release();
            btfHandle?.Dispose();
            foreach (var module in moduleBtfs) module.Dispose();
            throw;
        }
    }

    /// <summary>An object read and relocated as far as it can be before there is a map: what <see cref="BpfLinker"/> then links.</summary>
    internal readonly record struct OpenedObject(IElfObject Elf, byte[]? RawBtf, IBtfTypeGraph? Btf, IBtfExtInfo? ExtInfo, Externs Externs);

    /// <summary>Reads an object, applies its CO-RE relocations and resolves its externs. The differential oracle's test starts here too.</summary>
    internal static OpenedObject Open(byte[] objectFile, BpfLoadOptions? options, KernelTypes kernel)
    {
        var elf = ElfReader.Read(objectFile);
        BpfLinker.Check(elf); // refused as a whole, before anything is read out of it or made in the kernel
        // What clang leaves out of its BTF is filled in first: the kernel wants it, and it is where the globals are.
        var rawBtf = elf.FindSection(".BTF") is { } btfSection
            ? BtfHiddenFunctions.Apply(BtfDatasecFixup.Apply(btfSection.Data, elf), elf)
            : null;
        var btf = rawBtf is null ? null : BtfReader.Read(rawBtf);
        var extInfo = ReadBtfExt(elf);

        ApplyCoreRelocations(elf, btf, extInfo, options, kernel);
        // __ksym and __kconfig, against the running kernel.
        return new(elf, rawBtf, btf, extInfo, Externs.Resolve(elf, btf, kernel, options?.Features ?? KernelFeatures.Running));
    }

    /// <summary>The running kernel's BTF, or null where it has none: what needs it to load says so itself.</summary>
    private static IBtfTypeGraph? TryKernelBtf(KernelTypes kernel)
    {
        try
        {
            return kernel.Vmlinux;
        }
        catch (BpfFeatureUnsupportedException)
        {
            return null;
        }
    }

    /// <summary>The function of a loaded program that <paramref name="linked"/> is loaded to be attached to, or null for one that attaches to the kernel.</summary>
    private static ResolvedProgramTarget? ResolveProgramTarget(
        LinkedProgram linked, TracingTarget? tracing, BpfLoadOptions? options, IBtfTypeGraph? btf, IKernelFeatures features)
    {
        const int EINVAL = 22; // what a kernel without the program type answers BPF_PROG_LOAD
        var target = options?.AttachTargets?.GetValueOrDefault(linked.Name);
        if (linked.Type == BpfProgType.Ext)
        {
            if (!features.HasProgramType(BpfProgType.Ext))
                throw KernelFeatureCatalog.Unsupported(BpfProgType.Ext, EINVAL);
            if (target is null)
                throw new InvalidOperationException(
                    $"'{linked.Name}' is an freplace program (section '{linked.SectionName}'): name the loaded program whose function it replaces in BpfLoadOptions.AttachTargets.");
        }
        else
        {
            if (target is null)
                return null;
            if (tracing?.AttachType == TracingAttachType.ModifyReturn)
                throw new ArgumentException(
                    $"'{linked.Name}' is an fmod_ret program, which the kernel lets change only what kernel functions return, never a BPF program's (BpfLoadOptions.AttachTargets).");
            if (tracing?.AttachType is not (TracingAttachType.Fentry or TracingAttachType.Fexit))
                throw new ArgumentException(
                    $"'{linked.Name}' (section '{linked.SectionName}') cannot be attached to a BPF program: only freplace, fentry and fexit programs can (BpfLoadOptions.AttachTargets).");
            if (!features.HasProgramType(BpfProgType.Tracing))
                throw KernelFeatureCatalog.Unsupported(BpfProgType.Tracing, EINVAL);
        }

        return ProgramTargets.Resolve(linked.Name, linked.SectionName, tracing, target, btf);
    }

    /// <summary>The object's struct_ops variables laid out for the running kernel, and for each program they name, the structure and member it is loaded for.</summary>
    private static (List<(StructOpsDefinition Definition, StructOpsLayout Layout)>, Dictionary<string, (uint Member, uint BtfId, int ModuleFd)>) LayOutStructOps(
        IElfObject elf, IBtfTypeGraph? btf, IReadOnlyList<LinkedProgram> programs, KernelTypes kernel, IKernelFeatures features)
    {
        var definitions = new List<(StructOpsDefinition, StructOpsLayout)>();
        var slots = new Dictionary<string, (uint Member, uint BtfId, int ModuleFd)>();
        var read = StructOpsObject.Read(elf, btf);
        if (read.Count == 0)
            return (definitions, slots);

        const int EINVAL = 22; // what a kernel without the program type answers BPF_PROG_LOAD
        if (!features.HasProgramType(BpfProgType.StructOps))
            throw KernelFeatureCatalog.Unsupported(BpfProgType.StructOps, EINVAL);

        foreach (var definition in read)
        {
            var layout = StructOpsObject.Layout(definition, kernel);
            if (layout.Module is { } module && !features.HasAttachFeature(BpfAttachFeature.ModuleStructOps))
                throw new BpfFeatureUnsupportedException(
                    $"implementing 'struct {definition.Structure}' of the kernel module '{module.Name}' with BPF (struct_ops)",
                    KernelFeatureCatalog.Since(BpfAttachFeature.ModuleStructOps), EINVAL);
            definitions.Add((definition, layout));
            foreach (var (_, program, member) in layout.Functions)
            {
                if (!programs.Any(p => p.Name == program && p.Type == BpfProgType.StructOps))
                    throw new InvalidDataException($"'{definition.Name}' names '{program}', which is not a struct_ops program of the object.");
                var slot = ((uint)member, (uint)layout.KernelTypeId, layout.Module?.Fd ?? 0);
                if (slots.TryGetValue(program, out var taken) && taken != slot)
                    throw new InvalidDataException($"The struct_ops program '{program}' is named for two members; a program implements one.");
                slots[program] = slot;
            }
        }

        return (definitions, slots);
    }

    /// <summary>
    /// The object's BTF in the kernel, rewritten for what this kernel lacks (which goes into <paramref name="lacked"/>); or why it would not have it, in
    /// which case the object is loaded without.
    /// </summary>
    private static (BpfBtfHandle? Handle, string? Error) LoadBtf(byte[] btf, IKernelFeatures features, List<BpfBtfFeature> lacked)
    {
        try
        {
            bool Has(BpfBtfFeature feature)
            {
                var has = features.HasBtfFeature(feature);
                if (!has)
                    lacked.Add(feature);
                return has;
            }
            return (BpfSyscall.LoadBtf(BtfSanitizer.Apply(btf, Has)), null);
        }
        catch (BpfException refused)
        {
            return (null, refused.Message);
        }
    }

    /// <summary>The parsed <c>.BTF.ext</c>, or null: CO-RE relocations, and which function and source line each instruction is.</summary>
    private static IBtfExtInfo? ReadBtfExt(IElfObject elf)
    {
        if (elf.FindSection(".BTF.ext") is not { } extSection)
            return null;
        if (elf.FindSection(".BTF") is not { } btfSection)
            throw new InvalidDataException(
                "The object has a .BTF.ext section but no .BTF section to resolve it against.");
        return BtfExtReader.Read(extSection.Data, btfSection.Data);
    }

    /// <summary>The object's global variables, from the datasec of each global-data section.</summary>
    internal static Dictionary<string, GlobalVariable> GlobalsOf(IBtfTypeGraph? btf, Dictionary<string, BpfObjectMap> maps)
    {
        var globals = new Dictionary<string, GlobalVariable>();
        if (btf is null)
            return globals;

        foreach (var (name, map) in maps)
        {
            // A global-data section is a map of its own name; __arena variables are in the arena, whatever it is called.
            var sectionName = map.Type == BpfMapType.Arena ? BpfMapPlanner.ArenaSection : name;
            if (map.Section is null || btf.Find(sectionName, BtfKind.Datasec) is not IBtfDatasec datasec)
                continue;
            foreach (var variable in datasec.Variables)
                globals[variable.Variable.Name] = new GlobalVariable(map, (int)variable.Offset, (int)variable.Size);
        }
        return globals;
    }

    /// <summary>CO-RE, applied before any linking (docs/loader/relocations-and-co-re.md step 4). Kernel BTF is
    /// only loaded when the object actually carries relocations, so non-CO-RE objects
    /// keep loading on kernels without <c>/sys/kernel/btf/vmlinux</c>. A type the kernel's
    /// BTF has not is looked for in the modules', unless the caller gave a target BTF (as libbpf).</summary>
    private static void ApplyCoreRelocations(
        IElfObject elf, IBtfTypeGraph? btf, IBtfExtInfo? extInfo, BpfLoadOptions? options, KernelTypes kernel)
    {
        if (extInfo is null || extInfo.CoreRelos.Count == 0)
            return;

        var target = options?.TargetBtf ?? kernel.Vmlinux;
        Func<IReadOnlyList<IBtfTypeGraph>>? modules = options?.TargetBtf is null ? () => [.. kernel.Modules.Select(m => m.Btf)] : null;
        CoreRelocator.Apply(elf, btf!, extInfo, target, new CoreReloResolver(), modules); // ReadBtfExt: there is .BTF
    }

    /// <summary>The per-CPU variables of the object's <c>.percpu</c> sections, each with its section.</summary>
    private static Dictionary<string, string> PerCpuGlobalsOf(IElfObject elf, IBtfTypeGraph? btf)
    {
        var globals = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (section, kind) in GlobalDataSections.Of(elf))
        {
            if (kind == GlobalDataKind.PerCpu && btf?.Find(section.Name, BtfKind.Datasec) is IBtfDatasec datasec)
                foreach (var variable in datasec.Variables)
                    globals[variable.Variable.Name] = section.Name;
        }

        return globals;
    }

    private static bool IsPerCpuData(BpfMapSpec spec) => GlobalDataSections.Classify(spec.Name) == GlobalDataKind.PerCpu;

    /// <summary>A read-only section's spec with a program's places of its functions written where the pointers to them are.</summary>
    private static BpfMapSpec WithPointers(in BpfMapSpec spec, IReadOnlyList<(int Offset, ulong Value)> pointers)
    {
        var bytes = (byte[])spec.InitialValue!.Clone();
        foreach (var (offset, value) in pointers)
            System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(offset), value);
        return spec with { InitialValue = bytes, BtfValueTypeId = 0 };
    }

    /// <summary>A read-only section's spec with the host's values written over what the object was compiled with.</summary>
    private static BpfMapSpec WithConstants(BpfMapSpec spec, IBtfTypeGraph? btf, IReadOnlyDictionary<string, long>? constants, HashSet<string> unplaced)
    {
        if (constants is not { Count: > 0 } || spec.InitialValue is null || btf?.Find(spec.Name, BtfKind.Datasec) is not IBtfDatasec datasec)
            return spec;

        var bytes = (byte[])spec.InitialValue.Clone();
        foreach (var variable in datasec.Variables)
        {
            if (!constants.TryGetValue(variable.Variable.Name, out var value))
                continue;

            var size = (int)variable.Size;
            if (size is not (1 or 2 or 4 or 8))
                throw new ArgumentException($"'{variable.Variable.Name}' is {size} bytes; only 1, 2, 4 and 8 byte integers can be set.");
            if (size < 8 && (value < -(1L << (size * 8 - 1)) || value >= (1L << (size * 8))))
                throw new ArgumentException($"{value} does not fit '{variable.Variable.Name}', which is {size} byte(s).");

            var little = new byte[8];
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(little, value);
            little.AsSpan(0, size).CopyTo(bytes.AsSpan((int)variable.Offset, size));
            unplaced.Remove(variable.Variable.Name);
        }

        return spec with { InitialValue = bytes };
    }

    /// <summary>Gives a reused map what a created one has: the object's BTF, the memory of a writable global-data section, the mapping of an arena.</summary>
    private static void AsReused(BpfObjectMap reused, in BpfMapSpec spec, BpfLoadOptions? options, BpfBtfHandle? btf)
    {
        reused.Btf = btf;
        if (GlobalDataSections.Classify(spec.Name) is GlobalDataKind.Data or GlobalDataKind.Bss)
            reused.Section = new GlobalSection(reused.Handle, (int)spec.ValueSize, readOnly: false,
                map: options?.DisableGlobalDataMmap != true && (reused.Flags & (uint)BpfMapCreateFlags.Mmapable) != 0);
        if (spec.Type == BpfMapType.Arena)
            reused.MapArena();
    }

    /// <summary>A perf event array with no size has an entry for every CPU.</summary>
    private static BpfMapSpec WithDefaultSize(in BpfMapSpec spec) =>
        spec.Type == BpfMapType.PerfEventArray && spec.MaxEntries == 0 ? spec with { MaxEntries = (uint)BpfPerCpuMap<int, int>.PossibleCpus() } : spec;

    internal static BpfObjectMap CreateMap(in BpfMapSpec planned, bool mmap, BpfBtfHandle? btf, string? btfError)
    {
        var spec = WithDefaultSize(planned);
        if (btf is null && BpfSyscall.RequiresBtf(spec.Type))
            throw new NotSupportedException(
                $"Map '{spec.Name}' ({spec.Type}) is created with the BTF types of its keys and values, and there is no BTF in the kernel to name them in. {btfError}");

        var types = btf is null ? default : new MapBtf(btf.Fd, spec.BtfKeyTypeId, spec.BtfValueTypeId);
        // A writable global-data section is created so that it can be mapped into this process where the kernel allows it (5.5); an older one refuses the flag, and the map is made without.
        BpfMapHandle? handle = null;
        var mmapable = false;
        var kind = GlobalDataSections.Classify(spec.Name);
        // A section's name may have what an object name may not (".data.my-flags"): libbpf replaces it too.
        var name = KernelName(kind is null
            ? spec.Name
            : new string(spec.Name.Select(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' ? c : '_').ToArray()));
        if (mmap && kind is GlobalDataKind.Data or GlobalDataKind.Bss)
        {
            MemlockLimit.EnsureRaised();
            var fd = BpfSyscall.TryCreateMap(spec.Type, spec.KeySize, spec.ValueSize, spec.MaxEntries, (uint)spec.Flags | (uint)BpfMapCreateFlags.Mmapable, name, types);
            if (fd >= 0)
            {
                handle = new BpfMapHandle();
                handle.SetFd(fd);
                mmapable = true;
            }
        }

        // The kernel learns what a map of maps may hold from one such map, which is not needed afterwards.
        using (var template = spec.Inner is { } inner ? CreateMap(inner.Spec with { Name = spec.Name + ".inner" }, mmap: false, btf, btfError) : null)
        {
            try
            {
                handle ??= BpfSyscall.CreateMap(
                    spec.Type, spec.KeySize, spec.ValueSize, spec.MaxEntries,
                    (uint)spec.Flags, name, types, (uint)(template?.Handle.Fd ?? 0), spec.MapExtra);
            }
            catch (BpfException refused) when (HasWideValues(spec) && !KernelFeatures.Running.HasMapValueSize(spec.Type, 8))
            {
                throw KernelFeatureCatalog.UnsupportedWideValues(spec.Type, refused.Errno);
            }
            finally
            {
                template?.Release();
            }
        }

        var map = new BpfObjectMap(spec, handle) { Btf = btf };
        try
        {
            // Populate before freezing, freeze before any program loads: the verifier
            // reads frozen read-only data at load time and treats it as constant, which is
            // what lets it prune branches on config values (docs/loader/relocations-and-co-re.md).
            if (spec.InitialValue is { } initial)
            {
                ReadOnlySpan<byte> key = stackalloc byte[4]; // index 0 of the array map
                // Per-CPU data starts the same on every CPU.
                BpfSyscall.UpdateElem(handle, key, initial, kind == GlobalDataKind.PerCpu ? (MapUpdateFlags)MapUapi.BPF_F_ALL_CPUS : MapUpdateFlags.Any);
            }
            if (spec.Freeze)
                BpfSyscall.FreezeMap(handle);

            // A per-CPU section is no one memory to read a variable from: it is a per-CPU map (AsPerCpu).
            if (kind is not (null or GlobalDataKind.PerCpu))
                map.Section = new GlobalSection(handle, (int)spec.ValueSize, readOnly: spec.Freeze, map: mmapable);
            if (spec.Type == BpfMapType.Arena)
                map.MapArena();
            return map;
        }
        catch
        {
            map.Release();
            throw;
        }
    }

    /// <summary>A map with 8-byte values that older kernels only make with 4: room for a program (struct bpf_devmap_val, bpf_cpumap_val) or for a socket's cookie.</summary>
    private static bool HasWideValues(in BpfMapSpec spec) =>
        spec.Type is BpfMapType.DevMap or BpfMapType.DevMapHash or BpfMapType.CpuMap or BpfMapType.SockMap or BpfMapType.SockHash && spec.ValueSize == 8;

    /// <summary>
    /// Whether an instruction may name an offset of 512 MiB or more into a map's memory, which of the maps an arena alone is large enough for. Before 7.0 the
    /// verifier refuses it ("direct value offset of %u is not allowed"). Asked as libbpf asks: with a load that fails either way, and says which way.
    /// </summary>
    private static readonly Lazy<bool> FullRangeValueOffsets = new(() =>
    {
        using var map = BpfSyscall.CreateMap(BpfMapType.Array, keySize: 4, valueSize: 1, maxEntries: 1, flags: 0, name: null);
        var (load, high) = Asm.LoadMapFd(Reg.R1, map.Fd);
        BpfInsn[] insns = [load.WithSrcImm(Asm.PseudoMapValue, map.Fd), high.WithImm(1 << 30), Asm.Exit()];
        var fd = BpfSyscall.TryLoadProgram(BpfProgType.SocketFilter, insns, "GPL", name: null, out var log, withLog: true);
        using var loaded = new BpfProgHandle();
        if (fd >= 0)
            loaded.SetFd(fd);
        KernelFeatures.RequireAnswer(fd, "probing map value offsets");
        return log.Contains("invalid access to map value pointer", StringComparison.Ordinal);
    }, LazyThreadSafetyMode.PublicationOnly); // which, unlike the default, does not keep an exception: the next load asks again

    /// <summary>Where in an arena of <paramref name="arenaLength"/> bytes an object's <paramref name="dataLength"/> bytes of <c>__arena</c> variables go.</summary>
    internal static ulong ArenaDataOffset(ulong arenaLength, ulong dataLength)
    {
        var page = (ulong)Environment.SystemPageSize;
        var room = (dataLength + page - 1) / page * page;
        return FullRangeValueOffsets.Value ? arenaLength - room : 0;
    }

    /// <summary>
    /// Copies the object's <c>__arena</c> variables into its arena, where libbpf puts them, and says where that is: at the end of it, or, on a kernel that
    /// takes no offset that far (<see cref="FullRangeValueOffsets"/>), at its start.
    /// </summary>
    private static unsafe ArenaPlace? PlaceArena(IReadOnlyList<BpfMapSpec> specs, Dictionary<string, BpfObjectMap> maps)
    {
        foreach (var spec in specs)
        {
            if (spec.ArenaData is not { } data)
                continue;

            var map = maps[spec.Name];
            var arena = map.Arena!;
            var page = (ulong)Environment.SystemPageSize;
            var room = ((ulong)data.Length + page - 1) / page * page;
            if (room > arena.Length)
                throw new InvalidDataException($"The object's __arena variables are {data.Length} bytes, and its arena '{spec.Name}' is {arena.Length}.");

            var offset = ArenaDataOffset(arena.Length, (ulong)data.Length);
            if (!map.Reused) // an arena taken from a pin holds what its programs made of the variables
                data.CopyTo(arena.Span<byte>(arena.Address + offset, data.Length));
            map.Section = new GlobalSection((byte*)(arena.Address + offset), data.Length);
            return new ArenaPlace(map.Handle.Fd, checked((long)offset));
        }

        return null;
    }

    /// <summary>
    /// Puts into <c>values</c> what the object says is there from the start: maps into a map of maps, or programs into a program array. As libbpf does it, a
    /// map of maps taken from a pin keeps what it holds (this load's inner maps are new and empty, and would replace the ones with the data), while a program
    /// array gets this load's programs whether it was made or reused.
    /// </summary>
    private static unsafe void FillSlots(
        IReadOnlyList<BpfMapSpec> specs, Dictionary<string, BpfObjectMap> maps, Dictionary<string, BpfProgram> programs, bool ofPrograms)
    {
        foreach (var spec in specs)
        {
            if (spec.Slots is not { } slots || (spec.Type == BpfMapType.ProgArray) != ofPrograms)
                continue;
            if (!ofPrograms && maps[spec.Name].Reused)
                continue;
            if (spec.KeySize != 4)
                throw new NotSupportedException($"Map '{spec.Name}' has initial values, which go in by index: its keys have to be 4 bytes.");

            foreach (var slot in slots)
            {
                var fd = slot.IsProgram
                    ? programs.TryGetValue(slot.Symbol, out var program) ? program.Handle.Fd : throw Missing(spec, slot)
                    : maps.TryGetValue(slot.Symbol, out var map) ? map.Handle.Fd : throw Missing(spec, slot);
                var index = slot.Index;
                BpfSyscall.UpdateElem(maps[spec.Name].Handle, &index, &fd, MapUpdateFlags.Any);
            }
        }

        static InvalidDataException Missing(in BpfMapSpec spec, in BpfMapSlot slot) =>
            new($"Map '{spec.Name}' holds '{slot.Symbol}' at index {slot.Index}, which the object does not have.");
    }

    /// <summary>Contents of the object's license section; the kernel gates some
    /// helpers on it being GPL-compatible. Empty when the object declares none, as
    /// libbpf has it: no license is claimed on the author's behalf.</summary>
    internal static string License(IElfObject elf)
    {
        if (elf.FindSection("license") is not { } section)
            return "";

        int nul = Array.IndexOf<byte>(section.Data, 0);
        return Encoding.ASCII.GetString(
            section.Data, 0, nul < 0 ? section.Data.Length : nul);
    }

    /// <summary>Kernel object names cap at 15 bytes; longer ELF names are truncated
    /// rather than rejected because the ELF name stays the real identifier.</summary>
    private static string KernelName(string name)
        => name.Length > 15 ? name[..15] : name;

    public void Dispose()
    {
        foreach (var program in Programs.Values) program.Dispose();
        foreach (var map in Maps.Values) map.Release();
        BtfHandle?.Dispose();
        foreach (var module in _moduleBtfs) module.Dispose();
    }
}
