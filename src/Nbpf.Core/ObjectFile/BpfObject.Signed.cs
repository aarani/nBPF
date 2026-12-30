using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

public sealed partial class BpfObject
{
    // struct bpf_loader_ctx, the loader's context: sz, flags, log_level, log_size, log_buf; then a struct bpf_map_desc (map_fd, max_entries,
    // initial_value) for each map and a struct bpf_prog_desc (prog_fd) for each program (tools/lib/bpf/skel_internal.h).
    private const int LoaderContextSize = 24, LoaderMapSize = 16, LoaderProgramSize = 4;

    /// <summary>
    /// Loads the signed loader a C# program was built into (<c>NbpfSign=kernel</c>), found by the program's type as <see cref="Load(Type, BpfLoadOptions?)"/>
    /// finds the object.
    /// </summary>
    /// <exception cref="FileNotFoundException">No loaded assembly has the signed loader; the message says what the build needs.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)] // the caller is found from the stack
    public static BpfObject LoadSigned(Type program, BpfSignedLoadOptions? options = null) =>
        LoadSigned(EmbeddedObjects.Read(program, Assembly.GetCallingAssembly(), ".bpf.signed"), options);

    /// <summary>
    /// Loads a signed loader (a <c>.bpf.signed</c> file, Linux 6.18): the kernel verifies its signature against the keyring of
    /// <see cref="BpfSignedLoadOptions.KeyringId"/> and runs it, and it makes the maps and loads the programs. They are then used as those of
    /// <see cref="Load(byte[], BpfLoadOptions?)"/> are.
    /// </summary>
    /// <remarks>
    /// The signature covers the loader, and with it the programs' instructions, the maps and their initial values. It does not cover where the host then
    /// attaches them, which is read from the object the file also holds. A loader signed for before Linux 7.3 takes map sizes and initial values from
    /// whoever runs it: this method gives it neither, but the signature does not stop somebody else from doing so.
    /// </remarks>
    public static BpfObject LoadSigned(byte[] signedLoader, BpfSignedLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(signedLoader);
        var file = SignedLoaderFile.Read(signedLoader);
        var elf = ElfReader.Read(file.Object);
        BpfLinker.Check(elf);
        var rawBtf = elf.FindSection(".BTF") is { } btfSection
            ? BtfHiddenFunctions.Apply(BtfDatasecFixup.Apply(btfSection.Data, elf), elf)
            : null;
        var btf = rawBtf is null ? null : BtfReader.Read(rawBtf);

        // Everything is matched up before anything is made in the kernel.
        var specs = BpfMapPlanner.Plan(elf, btf).ToDictionary(s => s.Name, StringComparer.Ordinal);
        var sections = BpfLinker.Programs(elf).ToDictionary(p => p.Name, StringComparer.Ordinal);
        if (!specs.Keys.ToHashSet().SetEquals(file.Maps) || file.Maps.Count != specs.Count ||
            !sections.Keys.ToHashSet().SetEquals(file.Programs) || file.Programs.Count != sections.Count)
            throw new InvalidDataException("The signed loader is damaged: the maps and programs it names are not those of the object it holds.");

        var context = RunSignedLoader(file, options ?? new BpfSignedLoadOptions());

        var maps = new Dictionary<string, BpfObjectMap>();
        var programs = new Dictionary<string, BpfProgram>();
        // The descriptors the loader made are this process's now: each is owned before anything else can fail.
        var (mapHandles, programHandles) = Descriptors(context, file);

        try
        {
            // A slot the loader did not fill: it makes fewer than the file names.
            if (((BpfFdHandle[])[.. mapHandles, .. programHandles]).Any(h => h.IsInvalid))
                throw new InvalidDataException("The signed loader is damaged: it did not make every map and program the file names.");

            for (var i = 0; i < mapHandles.Length; i++)
                maps.Add(file.Maps[i], WrapLoaded(specs[file.Maps[i]], mapHandles[i]));

            var usdt = UsdtMaps.Of(maps);
            for (var i = 0; i < programHandles.Length; i++)
            {
                var (name, sectionName, type) = sections[file.Programs[i]];
                var tracing = type is BpfProgType.Tracing or BpfProgType.Lsm ? TracingAttachment.ParseSection(sectionName) : null;
                // The loader loads a program for the hook or link its section names, as libbpf does.
                var multi = type == BpfProgType.Kprobe &&
                    (ProgSections.IsKprobeMulti(sectionName) || ProgSections.IsUprobeMulti(sectionName) || ProgSections.SessionAttachType(sectionName) is not null);
                programs.Add(name, new BpfProgram(programHandles[i], type, sectionName, tracing, CgroupAttachment.ParseSection(sectionName))
                {
                    LoadedForMulti = multi,
                    Usdt = type == BpfProgType.Kprobe ? usdt : null,
                });
            }

            return new BpfObject(maps, programs, [], GlobalsOf(btf, maps), btf: null, btfError: null) { _perCpuGlobals = PerCpuGlobalsOf(elf, btf) };
        }
        catch
        {
            foreach (var map in maps.Values) map.Release();
            foreach (var handle in mapHandles) handle.Dispose();
            foreach (var handle in programHandles) handle.Dispose();
            throw;
        }
    }

    /// <summary>The descriptors a loader that ran wrote into its context, each with an owner.</summary>
    private static (BpfMapHandle[] Maps, BpfProgHandle[] Programs) Descriptors(byte[] context, SignedLoaderFile file)
    {
        var maps = new BpfMapHandle[file.Maps.Count];
        var programs = new BpfProgHandle[file.Programs.Count];
        for (var i = 0; i < maps.Length; i++)
            maps[i] = Own(new BpfMapHandle(), LoaderContextSize + i * LoaderMapSize);
        for (var i = 0; i < programs.Length; i++)
            programs[i] = Own(new BpfProgHandle(), LoaderContextSize + maps.Length * LoaderMapSize + i * LoaderProgramSize);
        return (maps, programs);

        // 0 is what an unfilled slot reads, as libbpf's light skeleton takes it too: no descriptor of the loader's is 0, since the data map and the
        // loader are open while it runs, and they take the low numbers first. An owner of 0 would close this process's standard input.
        THandle Own<THandle>(THandle handle, int at) where THandle : BpfFdHandle
        {
            if (BinaryPrimitives.ReadInt32LittleEndian(context.AsSpan(at)) is > 0 and var fd)
                handle.SetFd(fd);
            return handle;
        }
    }

    private static int ContextSize(SignedLoaderFile file) =>
        LoaderContextSize + file.Maps.Count * LoaderMapSize + file.Programs.Count * LoaderProgramSize;

    /// <summary>Loads the loader and runs it; the context it leaves holds the descriptors.</summary>
    private static byte[] RunSignedLoader(SignedLoaderFile file, BpfSignedLoadOptions options)
    {
        using var data = BpfSyscall.CreateLoaderData(file.Instructions, file.Data, file.Coverage);
        using var loader = BpfSyscall.LoadSignedLoader(file.Instructions, file.Signature, options.KeyringId, data, file.Coverage);

        var context = new byte[ContextSize(file)];
        BinaryPrimitives.WriteUInt32LittleEndian(context, (uint)context.Length);
        var result = BpfSyscall.RunLoader(loader, context);
        if (result >= 0)
            return context;

        // Again, asking for the verifier's log of what it loads: the loader closes what it made when it fails, so it can run once more.
        var (errno, log) = LogOfFailedLoader(loader, file);
        throw new BpfException(
            $"The signed loader failed with errno {(errno == 0 ? -result : errno)}: the kernel refused a map or a program it installs." +
            (log.Length == 0 ? "" : $"\n--- verifier log ---\n{(log.Length > 4000 ? log[^4000..] : log)}"),
            errno == 0 ? -result : errno);
    }

    private static unsafe (int Errno, string Log) LogOfFailedLoader(BpfProgHandle loader, SignedLoaderFile file)
    {
        var log = GC.AllocateArray<byte>(1 << 20, pinned: true);
        var context = new byte[ContextSize(file)];
        BinaryPrimitives.WriteUInt32LittleEndian(context, (uint)context.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(context.AsSpan(8), 1); // log_level
        BinaryPrimitives.WriteUInt32LittleEndian(context.AsSpan(12), (uint)log.Length);
        fixed (byte* at = log)
            BinaryPrimitives.WriteUInt64LittleEndian(context.AsSpan(16), (ulong)at);
        var result = BpfSyscall.RunLoader(loader, context);
        if (result >= 0)
        {
            // It worked this time: what it made is of no use to anybody.
            var (maps, programs) = Descriptors(context, file);
            foreach (var handle in (BpfFdHandle[])[.. maps, .. programs])
                handle.Dispose();
        }

        var end = Array.IndexOf<byte>(log, 0);
        return (result < 0 ? -result : 0, Encoding.UTF8.GetString(log, 0, end < 0 ? log.Length : end).Trim());
    }

    /// <summary>
    /// A map the loader made, as the loader's host has it: the object's definition of it, with what the kernel says it was made with. The object is not
    /// signed, so where the two differ in a way the host would act on, the object is refused.
    /// </summary>
    internal static BpfObjectMap WrapLoaded(in BpfMapSpec planned, BpfMapHandle handle)
    {
        var info = BpfMapInfo.Read(handle);
        if (info.Type != planned.Type)
            throw new InvalidDataException($"The signed loader made a {info.Type} map where the object's '{planned.Name}' is a {planned.Type} map.");

        // The host sizes the buffers it gives the kernel by these, and the kernel fills what the map has.
        if (info.KeySize != planned.KeySize || info.ValueSize != planned.ValueSize)
            throw new InvalidDataException(
                $"The signed loader made '{planned.Name}' with {info.KeySize}-byte keys and {info.ValueSize}-byte values, and the object's has " +
                $"{planned.KeySize} and {planned.ValueSize}.");

        var spec = planned with { MaxEntries = info.MaxEntries, Flags = (BpfMapCreateFlags)info.Flags, MapExtra = info.MapExtra };
        var map = new BpfObjectMap(spec, handle);
        var kind = GlobalDataSections.Classify(spec.Name);
        if (kind is not (null or GlobalDataKind.PerCpu))
            map.Section = new GlobalSection(handle, (int)info.ValueSize, readOnly: spec.Freeze,
                map: kind is GlobalDataKind.Data or GlobalDataKind.Bss && (info.Flags & (uint)BpfMapCreateFlags.Mmapable) != 0);
        if (spec.Type == BpfMapType.Arena)
            map.MapArena();
        return map;
    }
}
