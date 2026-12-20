using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Elf;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// A relocated and loaded compiled BPF object (a clang `.bpf.o`): CO-RE
/// relocations applied against the target kernel's BTF, every map created,
/// every global-data section materialized, every program accepted by the
/// verifier. Owns all the resulting fds. Externs are not handled yet.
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
    /// array maps by section name (".rodata", ".data", ".bss").</summary>
    public IReadOnlyDictionary<string, BpfObjectMap> Maps { get; }

    /// <summary>Loaded programs keyed by C function name ("handle_exec").</summary>
    public IReadOnlyDictionary<string, BpfProgram> Programs { get; }

    private BpfObject(
        Dictionary<string, BpfObjectMap> maps, Dictionary<string, BpfProgram> programs)
    {
        Maps = maps;
        Programs = programs;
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

    public static BpfObject Load(byte[] objectFile, BpfLoadOptions? options = null)
    {
        var elf = ElfReader.Read(objectFile);
        var btf = elf.FindSection(".BTF") is { } btfSection
            ? BtfReader.Read(btfSection.Data)
            : null;

        // Parsed at most once, and only if CO-RE or an fentry/fexit program needs it.
        var kernelBtf = new Lazy<IBtfTypeGraph>(TracingAttachment.LoadKernelBtf);

        ApplyCoreRelocations(elf, btf, options, kernelBtf);

        var maps = new Dictionary<string, BpfObjectMap>();
        var programs = new Dictionary<string, BpfProgram>();
        try
        {
            var unplaced = new HashSet<string>(options?.Constants?.Keys ?? []);
            foreach (var spec in BpfMapPlanner.Plan(elf, btf))
                maps.Add(spec.Name, CreateMap(spec.Name == ".rodata" ? WithConstants(spec, btf, options?.Constants, unplaced) : spec));

            if (unplaced.Count > 0)
                throw new ArgumentException(
                    $"The object has no read-only global named {string.Join(", ", unplaced.Order().Select(n => $"'{n}'"))} (BpfLoadOptions.Constants).");

            var mapFds = maps.ToDictionary(m => m.Key, m => m.Value.Handle.Fd);
            string license = License(elf);
            var features = options?.Features ?? KernelFeatures.Running;
            foreach (var linked in BpfLinker.Link(elf, mapFds))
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

                BpfProgHandle handle;
                try
                {
                    handle = BpfSyscall.LoadProgram(
                        linked.Type, linked.Insns, license, KernelName(linked.Name), expectedAttachType, attachBtfId);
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
                programs.Add(linked.Name, new BpfProgram(handle, linked.Type, linked.SectionName, tracing, cgroupHook));
            }
        }
        catch
        {
            foreach (var program in programs.Values) program.Dispose();
            foreach (var map in maps.Values) map.Handle.Dispose();
            throw;
        }

        return new BpfObject(maps, programs);
    }

    /// <summary>CO-RE, applied before any linking (DESIGN §4.4 step 4). Kernel BTF is
    /// only loaded when the object actually carries relocations, so non-CO-RE objects
    /// keep loading on kernels without <c>/sys/kernel/btf/vmlinux</c>.</summary>
    private static void ApplyCoreRelocations(
        IElfObject elf, IBtfTypeGraph? btf, BpfLoadOptions? options, Lazy<IBtfTypeGraph> kernelBtf)
    {
        if (elf.FindSection(".BTF.ext") is not { } extSection)
            return;
        if (btf is null)
            throw new InvalidDataException(
                "The object has a .BTF.ext section but no .BTF section to resolve it against.");

        var extInfo = BtfExtReader.Read(extSection.Data, elf.FindSection(".BTF")!.Data);
        if (extInfo.CoreRelos.Count == 0)
            return;

        var target = options?.TargetBtf ?? kernelBtf.Value;
        CoreRelocator.Apply(elf, btf, extInfo, target, new CoreReloResolver());
    }

    /// <summary>The <c>.rodata</c> spec with the host's values written over what the object was compiled with.</summary>
    private static BpfMapSpec WithConstants(BpfMapSpec spec, IBtfTypeGraph? btf, IReadOnlyDictionary<string, long>? constants, HashSet<string> unplaced)
    {
        if (constants is not { Count: > 0 } || spec.InitialValue is null || btf?.Find(".rodata", BtfKind.Datasec) is not IBtfDatasec datasec)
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

    private static BpfObjectMap CreateMap(in BpfMapSpec spec)
    {
        var handle = BpfSyscall.CreateMap(
            spec.Type, spec.KeySize, spec.ValueSize, spec.MaxEntries,
            (uint)spec.Flags, KernelName(spec.Name));

        // Populate before freezing, freeze before any program loads: the verifier
        // reads frozen .rodata at load time and treats it as constant, which is
        // what lets it prune branches on config values (DESIGN §4.4).
        if (spec.InitialValue is { } initial)
        {
            ReadOnlySpan<byte> key = stackalloc byte[4]; // index 0 of the array map
            BpfSyscall.UpdateElem(handle, key, initial, MapUpdateFlags.Any);
        }
        if (spec.Freeze)
            BpfSyscall.FreezeMap(handle);

        return new BpfObjectMap(spec, handle);
    }

    /// <summary>Contents of the object's license section; the kernel gates some
    /// helpers on it being GPL-compatible.</summary>
    private static string License(IElfObject elf)
    {
        if (elf.FindSection("license") is not { } section || section.Data.Length == 0)
            return "GPL";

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
        foreach (var map in Maps.Values) map.Handle.Dispose();
    }
}
