using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Nbpf.Btf;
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
/// <see cref="BpfProgram.AttachTc(string, TcAttachMechanism)"/>,
/// <see cref="BpfProgram.AttachTracing"/> or
/// <see cref="BpfProgram.AttachXdp(string, XdpAttachMode, XdpAttachMechanism)"/>.
/// </summary>
public sealed class BpfObject : IDisposable
{
    /// <summary>User maps by BTF name ("events", "counts") plus the global-data
    /// array maps by section name (".rodata", ".data", ".bss", and any <c>.rodata.*</c>, <c>.data.*</c>, <c>.bss.*</c>).</summary>
    public IReadOnlyDictionary<string, BpfObjectMap> Maps { get; }

    /// <summary>Loaded programs keyed by C function name ("handle_exec").</summary>
    public IReadOnlyDictionary<string, BpfProgram> Programs { get; }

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

    private readonly Dictionary<string, GlobalVariable> _globals;

    /// <summary>Where a global variable is: the section it is in, and its place there.</summary>
    internal readonly record struct GlobalVariable(BpfObjectMap Section, int Offset, int Size);

    private BpfObject(
        Dictionary<string, BpfObjectMap> maps, Dictionary<string, BpfProgram> programs, Dictionary<string, GlobalVariable> globals,
        BpfBtfHandle? btf, string? btfError)
    {
        Maps = maps;
        Programs = programs;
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
    public unsafe BpfGlobal<T> Global<T>(string name) where T : unmanaged
    {
        if (!_globals.TryGetValue(name, out var variable))
            throw new KeyNotFoundException($"The object has no global variable named '{name}'.");
        if (sizeof(T) != variable.Size)
            throw new ArgumentException($"'{name}' is {variable.Size} bytes, and {typeof(T).Name} is {sizeof(T)}.");
        return new BpfGlobal<T>(variable.Section.Section!, variable.Offset);
    }

    /// <summary>
    /// Loads the object a C# program was compiled to, found by the program's type: <c>BpfObject.Load(typeof(XdpDrop))</c>, where <c>XdpDrop</c> is a
    /// <c>[BpfObject]</c> class. The object is embedded in the calling project's assembly when it references the program's project and has Nbpf.Core's build
    /// targets (they come with the Nbpf.Core and Nbpf.Userspace.All packages), so no file is looked for. A type is taken, not a type argument, because a
    /// <c>[BpfObject]</c> class is static.
    /// </summary>
    /// <exception cref="FileNotFoundException">No loaded assembly has the object; the message says what the build needs.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)] // the caller is found from the stack
    public static BpfObject Load(Type program, BpfLoadOptions? options = null) =>
        Load(EmbeddedObjects.Read(program, Assembly.GetCallingAssembly()), options);

    /// <summary>BPF_F_SLEEPABLE: the program may sleep, so that it may read user memory that is not resident.</summary>
    private const uint SleepableFlag = 1u << 4;

    public static BpfObject Load(byte[] objectFile, BpfLoadOptions? options = null)
    {
        var elf = ElfReader.Read(objectFile);
        // What clang leaves out of its BTF is filled in first: the kernel wants it, and it is where the globals are.
        var rawBtf = elf.FindSection(".BTF") is { } btfSection
            ? BtfHiddenFunctions.Apply(BtfDatasecFixup.Apply(btfSection.Data, elf), elf)
            : null;
        var btf = rawBtf is null ? null : BtfReader.Read(rawBtf);
        var extInfo = ReadBtfExt(elf);

        // Parsed at most once, and only if CO-RE or an fentry/fexit program needs it.
        var kernelBtf = new Lazy<IBtfTypeGraph>(TracingAttachment.LoadKernelBtf);

        ApplyCoreRelocations(elf, btf, extInfo, options, kernelBtf);
        // __ksym and __kconfig, against the running kernel.
        var externs = Externs.Resolve(elf, btf, kernelBtf);

        var features = options?.Features ?? KernelFeatures.Running;
        var maps = new Dictionary<string, BpfObjectMap>();
        var programs = new Dictionary<string, BpfProgram>();
        var pins = new LoadPins(options);
        BpfBtfHandle? btfHandle = null;
        try
        {
            string? btfError = null;
            if (rawBtf is not null)
                (btfHandle, btfError) = LoadBtf(BtfExternFixup.Apply(rawBtf, externs.ConfigLayout), features);
            var btfStrings = btfHandle is not null && extInfo is not null ? BtfRecords.StringOffsets(rawBtf!) : null;

            var unplaced = new HashSet<string>(options?.Constants?.Keys ?? []);
            var specs = BpfMapPlanner.Plan(elf, btf);
            var config = externs.Config;
            pins.CheckMaps(specs, config is not null);

            foreach (var spec in specs)
            {
                var pin = pins.PathOf(spec);
                if (pin is not null && pins.TryReuse(spec, pin) is { } reused)
                {
                    maps.Add(spec.Name, WithSection(reused, spec, options));
                    continue;
                }

                maps.Add(spec.Name, CreateMap(GlobalDataSections.Classify(spec.Name) == GlobalDataKind.ReadOnly ? WithConstants(spec, btf, options?.Constants, unplaced) : spec, mmap: options?.DisableGlobalDataMmap != true, btfHandle));
                if (pin is null || pins.TryPin(maps[spec.Name], pin))
                    continue;

                // Another loader pinned its map there since the look above: this one's goes, and theirs is taken.
                maps.Remove(spec.Name, out var lost);
                lost!.Section?.Dispose();
                lost.Handle.Dispose();
                maps.Add(spec.Name, WithSection(pins.ReuseOfAnother(spec, pin), spec, options));
            }

            // The configuration values, in a map the programs read and cannot write.
            if (config is not null)
            {
                var datasec = btf!.Find(".kconfig", BtfKind.Datasec)!;
                maps.Add(".kconfig", CreateMap(
                    new BpfMapSpec(".kconfig", BpfMapType.Array, 4, (uint)config.Length, 1, BpfMapCreateFlags.RdonlyProg, config, true, 0, (uint)datasec.Id),
                    mmap: false, btfHandle));
            }

            if (unplaced.Count > 0)
                throw new ArgumentException(
                    $"The object has no read-only global named {string.Join(", ", unplaced.Order().Select(n => $"'{n}'"))} (BpfLoadOptions.Constants).");

            var mapFds = maps.ToDictionary(m => m.Key, m => m.Value.Handle.Fd);
            string license = License(elf);
            var linkedPrograms = BpfLinker.Link(elf, mapFds, externs);
            pins.CheckPrograms(linkedPrograms);
            var usdt = UsdtMaps.Of(maps);
            foreach (var linked in linkedPrograms)
            {
                // Last step before the kernel sees it: swap helpers this kernel lacks
                // for older equivalents (DESIGN §4.5).
                HelperFallbacks.Apply(linked.Type, linked.Insns, features);
                // fentry/fexit programs name their kernel function at load time, by its
                // id in the running kernel's BTF.
                var tracing = linked.Type == BpfProgType.Tracing
                    ? TracingAttachment.ParseSection(linked.SectionName)
                    : null;
                // cgroup programs are verified for the hook their section names, and
                // cgroup_sock_addr ones don't load at all without it.
                var cgroupHook = CgroupAttachment.ParseSection(linked.SectionName);
                var (expectedAttachType, attachBtfId) = tracing is not null
                    ? TracingAttachment.ResolveForLoad(tracing, () => kernelBtf.Value, features)
                    : ((uint)(cgroupHook ?? 0), 0u);
                // A program of a multi-probe section is loaded for the multi link where the kernel has it, and as a plain kprobe where not.
                BpfAttachType? multi = linked.Type != BpfProgType.Kprobe ? null
                    : ProgSections.IsKprobeMulti(linked.SectionName) && features.HasAttachFeature(BpfAttachFeature.KprobeMulti) ? BpfAttachType.TraceKprobeMulti
                    : ProgSections.IsUprobeMulti(linked.SectionName) && features.HasAttachFeature(BpfAttachFeature.UprobeMulti) ? BpfAttachType.TraceUprobeMulti
                    : null;
                if (multi is { } multiType)
                    expectedAttachType = (uint)multiType;
                var flags = (tracing is { Sleepable: true } ? SleepableFlag : 0)
                    | (ProgSections.IsXdpFrags(linked.SectionName) ? KernelFeatures.XdpHasFragsFlag : 0);

                var programBtf = btfStrings is null
                    ? default
                    : ProgramBtfInfo.For(btfHandle!.Fd, linked.Segments, extInfo!, btfStrings);

                BpfProgHandle handle;
                try
                {
                    handle = BpfSyscall.LoadProgram(
                        linked.Type, linked.Insns, license, KernelName(linked.Name), expectedAttachType, attachBtfId, programBtf,
                        flags);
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
                programs.Add(linked.Name, new BpfProgram(handle, linked.Type, linked.SectionName, tracing, cgroupHook)
                {
                    LoadedForMulti = multi is not null,
                    Usdt = linked.Type == BpfProgType.Kprobe ? usdt : null,
                });
            }

            pins.PinPrograms(programs);

            return new BpfObject(maps, programs, GlobalsOf(btf, maps), btfHandle, btfError);
        }
        catch
        {
            pins.Undo();
            foreach (var program in programs.Values) program.Dispose();
            foreach (var map in maps.Values)
            {
                map.Section?.Dispose();
                map.Handle.Dispose();
            }
            btfHandle?.Dispose();
            throw;
        }
    }

    /// <summary>The object's BTF in the kernel, rewritten for what this kernel lacks; or why it would not have it, in which case the object is loaded without.</summary>
    private static (BpfBtfHandle? Handle, string? Error) LoadBtf(byte[] btf, IKernelFeatures features)
    {
        try
        {
            return (BpfSyscall.LoadBtf(BtfSanitizer.Apply(btf, features.HasBtfFeature)), null);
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

        foreach (var (sectionName, map) in maps)
        {
            if (map.Section is null || btf.Find(sectionName, BtfKind.Datasec) is not IBtfDatasec datasec)
                continue;
            foreach (var variable in datasec.Variables)
                globals[variable.Variable.Name] = new GlobalVariable(map, (int)variable.Offset, (int)variable.Size);
        }
        return globals;
    }

    /// <summary>CO-RE, applied before any linking (DESIGN §4.4 step 4). Kernel BTF is
    /// only loaded when the object actually carries relocations, so non-CO-RE objects
    /// keep loading on kernels without <c>/sys/kernel/btf/vmlinux</c>.</summary>
    private static void ApplyCoreRelocations(
        IElfObject elf, IBtfTypeGraph? btf, IBtfExtInfo? extInfo, BpfLoadOptions? options, Lazy<IBtfTypeGraph> kernelBtf)
    {
        if (extInfo is null || extInfo.CoreRelos.Count == 0)
            return;

        var target = options?.TargetBtf ?? kernelBtf.Value;
        CoreRelocator.Apply(elf, btf!, extInfo, target, new CoreReloResolver()); // ReadBtfExt: there is .BTF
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

    /// <summary>A reused map with the memory of its section, when it is a writable global-data one.</summary>
    private static BpfObjectMap WithSection(BpfObjectMap reused, in BpfMapSpec spec, BpfLoadOptions? options)
    {
        if (GlobalDataSections.Classify(spec.Name) is GlobalDataKind.Data or GlobalDataKind.Bss)
            reused.Section = new GlobalSection(reused.Handle, (int)spec.ValueSize, readOnly: false,
                map: options?.DisableGlobalDataMmap != true && (reused.Flags & (uint)BpfMapCreateFlags.Mmapable) != 0);
        return reused;
    }

    private static BpfObjectMap CreateMap(in BpfMapSpec spec, bool mmap, BpfBtfHandle? btf)
    {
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
        handle ??= BpfSyscall.CreateMap(
            spec.Type, spec.KeySize, spec.ValueSize, spec.MaxEntries,
            (uint)spec.Flags, name, types);

        // Populate before freezing, freeze before any program loads: the verifier
        // reads frozen read-only data at load time and treats it as constant, which is
        // what lets it prune branches on config values (DESIGN §4.4).
        if (spec.InitialValue is { } initial)
        {
            ReadOnlySpan<byte> key = stackalloc byte[4]; // index 0 of the array map
            BpfSyscall.UpdateElem(handle, key, initial, MapUpdateFlags.Any);
        }
        if (spec.Freeze)
            BpfSyscall.FreezeMap(handle);

        var map = new BpfObjectMap(spec, handle);
        if (kind is not null)
            map.Section = new GlobalSection(handle, (int)spec.ValueSize, readOnly: spec.Freeze, map: mmapable);
        return map;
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
        foreach (var map in Maps.Values)
        {
            map.Section?.Dispose(); // unmaps first: the mapping outlives nothing
            map.Handle.Dispose();
        }
        BtfHandle?.Dispose();
    }
}
