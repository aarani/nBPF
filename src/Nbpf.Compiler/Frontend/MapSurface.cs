using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>
/// The map types of <c>Nbpf.Kernel</c> and what each map's BTF definition has: the BPF type, whether the key and the value are described by their types or
/// only by their sizes (the kernel takes no BTF for some), how large the map is and the flags it needs. One table, read by the object model, the restriction
/// checker and the IR builder.
/// </summary>
internal static class MapSurface
{
    private const string Kernel = "Nbpf.Kernel.";

    /// <summary>The kernel fixes <c>BPF_F_NO_PREALLOC</c> for a trie and the storage maps, and <c>BPF_F_MMAPABLE</c> for an arena.</summary>
    private const uint NoPrealloc = 1, Mmapable = 0x400, StackBuildIds = 0x20;

    /// <summary><c>PERF_MAX_STACK_DEPTH</c>, the default of <c>kernel.perf_event_max_stack</c>.</summary>
    private const int DefaultStackDepth = 127;

    // What no kernel takes, whatever machine it runs on. A machine's own limits (larger pages, its sysctls) are the kernel's to refuse as the object loads.
    private const int MaxStackDepth = 640 * 1024; // as far as kernel.perf_event_max_stack can be raised
    private const int MinPageSize = 4096;
    private const ulong MaxArenaBytes = 1UL << 32;

    /// <summary>The map types that are not in <see cref="KernelSurface.KeyedMaps"/> or <see cref="KernelSurface.SequenceMaps"/>, with the kernel's type of each.</summary>
    private static readonly IReadOnlyDictionary<string, (MapKind Kind, int BpfType)> Others = new Dictionary<string, (MapKind, int)>
    {
        [Kernel + "ProgramArray"] = (MapKind.ProgramArray, 3),
        [Kernel + "PerfEventArray"] = (MapKind.PerfEventArray, 4),
        [Kernel + "StackTraceMap"] = (MapKind.StackTrace, 7),
        [Kernel + "CgroupArray"] = (MapKind.CgroupArray, 8),
        [Kernel + "ArrayOfMaps`1"] = (MapKind.ArrayOfMaps, 12),
        [Kernel + "HashOfMaps`2"] = (MapKind.HashOfMaps, 13),
        [Kernel + "DevMap`1"] = (MapKind.DevMap, 14),
        [Kernel + "SockMap"] = (MapKind.SockMap, 15),
        [Kernel + "CpuMap`1"] = (MapKind.CpuMap, 16),
        [Kernel + "XskMap"] = (MapKind.XskMap, 17),
        [Kernel + "SockHash`1"] = (MapKind.SockHash, 18),
        [Kernel + "ReusePortSockArray"] = (MapKind.ReusePortSockArray, 20),
        [Kernel + "CgroupStorage`1"] = (MapKind.CgroupStorage, 19),
        [Kernel + "PerCpuCgroupStorage`1"] = (MapKind.PerCpuCgroupStorage, 21),
        [Kernel + "SkStorage`1"] = (MapKind.SkStorage, 24),
        [Kernel + "DevMapHash`1"] = (MapKind.DevMapHash, 25),
        [Kernel + "RingBuffer"] = (MapKind.RingBuffer, 27),
        [KernelSurface.TypedRingBuffer] = (MapKind.RingBuffer, 27),
        [Kernel + "InodeStorage`1"] = (MapKind.InodeStorage, 28),
        [Kernel + "TaskStorage`1"] = (MapKind.TaskStorage, 29),
        [Kernel + "BloomFilter`1"] = (MapKind.BloomFilter, 30),
        [Kernel + "UserRingBuffer"] = (MapKind.UserRingBuffer, 31),
        [Kernel + "CgrpStorage`1"] = (MapKind.CgrpStorage, 32),
        [Kernel + "Arena"] = (MapKind.Arena, 33),
    };

    /// <summary>The members of these maps that are the lookup and delete every keyed map has.</summary>
    private static readonly IReadOnlySet<string> Keyed = new HashSet<string>
    {
        Kernel + "DevMap`1::Lookup", Kernel + "DevMapHash`1::Lookup", Kernel + "XskMap::Lookup", Kernel + "ArrayOfMaps`1::Lookup", Kernel + "HashOfMaps`2::Lookup",
        Kernel + "SockMap::Lookup", Kernel + "SockMap::Delete", Kernel + "SockHash`1::Lookup", Kernel + "SockHash`1::Delete",
    };

    /// <summary>The members the builder lowers by name, beyond the keyed ones.</summary>
    private static readonly IReadOnlySet<string> Intrinsics = new HashSet<string>
    {
        Kernel + "BloomFilter`1::Add", Kernel + "BloomFilter`1::MayContain", Kernel + "InnerMap`1::get_IsNull", Kernel + "InnerMap`1::get_Map", Kernel + "Arena::Ref",
    };

    internal const string InnerMapWrapper = Kernel + "InnerMap`1";

    internal static bool IsKeyedMember(string owner, string member) => Keyed.Contains($"{owner}::{member}");

    internal static bool IsIntrinsic(string owner, string member) => Intrinsics.Contains($"{owner}::{member}") || IsKeyedMember(owner, member);

    private static (MapKind Kind, int BpfType)? Find(string name) =>
        KernelSurface.KeyedMaps.TryGetValue(name, out var keyed) ? (keyed.Kind, keyed.BpfType)
        : KernelSurface.SequenceMaps.TryGetValue(name, out var sequence) ? sequence
        : Others.TryGetValue(name, out var other) ? other
        : null;

    private static string? NameOf(TypeSig type) => type switch
    {
        NamedSig named when KernelSurface.IsKernelAssembly(named.Assembly) => named.FullName,
        GenericInstSig generic when KernelSurface.IsKernelAssembly(generic.Generic.Assembly) => generic.Generic.FullName,
        _ => null,
    };

    /// <summary>True for a type that declares a map.</summary>
    internal static bool IsMapType(TypeSig type) => NameOf(type) is { } name && Find(name) is not null;

    /// <summary>What the attributes of a map's field say.</summary>
    internal sealed record Options(int? MaxEntries, uint Flags, int? StackDepth, int? BloomHashes, int? InnerMaxEntries, uint InnerFlags, ulong? ArenaAddress = null);

    /// <summary>
    /// The map of type <paramref name="type"/> called <paramref name="name"/>, or null when it cannot be declared, with the reason reported.
    /// <paramref name="template"/> is an inner map of a map of maps: its size is the outer field's business. <paramref name="where"/> is what the message calls
    /// the map, and <paramref name="member"/> the field a diagnostic names (<see cref="Diagnostic.Member"/>), or null for a map no field declares.
    /// </summary>
    internal static MapInfo? Declare(string name, TypeSig type, Options options, DiagnosticBag diagnostics, string where, string? member, bool template = false)
    {
        var (kind, bpfType) = Find(NameOf(type)!)!.Value;
        var arguments = type is GenericInstSig generic ? generic.Arguments : [];
        TypeSig u32 = new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt32);
        TypeSig i32 = new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.Int32);

        MapInfo? Fail(string code, string message)
        {
            diagnostics.Error(code, $"map '{where}' {message}", null, member);
            return null;
        }

        var sized = kind is not (MapKind.PerfEventArray or MapKind.SkStorage or MapKind.InodeStorage or MapKind.TaskStorage or MapKind.CgrpStorage
            or MapKind.CgroupStorage or MapKind.PerCpuCgroupStorage);
        if (sized && options.MaxEntries is null && !template)
            return Fail(DiagnosticCodes.MapNeedsMaxEntries, "needs [MaxEntries(n)]: a BPF map has a fixed size.");
        if (!sized && kind != MapKind.PerfEventArray && options.MaxEntries is not null)
            return Fail(DiagnosticCodes.UnsupportedType, "is a storage map, which has no size of its own (its values belong to what it stores them for): remove [MaxEntries].");
        if (sized && options.MaxEntries is <= 0)
            return Fail(DiagnosticCodes.UnsupportedType, $"has a size of {options.MaxEntries}: a map holds at least one entry.");
        // A ring's size is a power of two and a multiple of the page size. A template says nothing of its size.
        if (!template && kind is MapKind.RingBuffer or MapKind.UserRingBuffer && options.MaxEntries is { } bytes
            && !(bytes >= MinPageSize && System.Numerics.BitOperations.IsPow2(bytes)))
            return Fail(DiagnosticCodes.UnsupportedType, $"holds {bytes} bytes: a ring buffer's size is a power of two of pages, so of {MinPageSize} bytes at least.");

        // An array's key is the index: the kernel takes 4 bytes.
        if (kind is MapKind.Array or MapKind.PerCpuArray && TypeLayouts.Of(arguments[0], out _) is { Size: not 4 })
            return Fail(DiagnosticCodes.UnsupportedType, $"has keys of type '{arguments[0]}': an array's key is an index of 4 bytes (uint).");

        int SizeOf(TypeSig value) => TypeLayouts.Of(value, out _)?.Size ?? 0;

        var map = new MapInfo(name, kind, u32, u32, options.MaxEntries ?? 0) { BpfType = bpfType, Flags = options.Flags };
        switch (kind)
        {
            case MapKind.Array or MapKind.Hash or MapKind.PerCpuArray or MapKind.PerCpuHash or MapKind.LruHash or MapKind.LruPerCpuHash or MapKind.LpmTrie:
                (map.Key, map.Value) = (arguments[0], arguments[1]);
                if (kind == MapKind.LpmTrie)
                    map.Flags |= NoPrealloc;
                break;

            case MapKind.Queue or MapKind.Stack:
                (map.Value, map.HasKey) = (arguments[0], false);
                break;

            case MapKind.RingBuffer:
                (map.HasKey, map.HasValue) = (false, false);
                if (arguments.Length == 1)
                    (map.Value, map.CarriesOneEvent) = (arguments[0], !template);
                break;

            case MapKind.UserRingBuffer:
                (map.HasKey, map.HasValue) = (false, false);
                break;

            case MapKind.Arena:
                (map.HasKey, map.HasValue) = (false, false);
                map.Flags |= Mmapable;
                // max_entries counts pages, so the smallest page gives the smallest arena: what does not fit with that fits nowhere.
                var length = (ulong)map.MaxEntries * MinPageSize;
                if (length > MaxArenaBytes)
                    return Fail(DiagnosticCodes.UnsupportedType, $"has {map.MaxEntries} pages: an arena is 4 GB at most.");
                if (options.ArenaAddress is { } address)
                {
                    if (address == 0 || address % MinPageSize != 0 || address >> 32 != (address + length - 1) >> 32)
                        return Fail(DiagnosticCodes.UnsupportedType, $"is mapped at 0x{address:x}: [ArenaAddress] takes the start of a page, with the whole arena inside one 4 GB range.");
                    map.Extra = address;
                }
                break;

            case MapKind.ProgramArray or MapKind.PerfEventArray or MapKind.CgroupArray:
                (map.KeyBytes, map.ValueBytes) = (4, 4);
                // A program array's definition is written with the key's and the value's types, as libbpf's examples do.
                if (kind == MapKind.ProgramArray)
                    (map.KeyBytes, map.ValueBytes) = (0, 0);
                break;

            case MapKind.StackTrace:
                var frames = options.StackDepth ?? DefaultStackDepth;
                if (frames is <= 0 or > MaxStackDepth)
                    return Fail(DiagnosticCodes.UnsupportedType, $"keeps {frames} frames of each stack: [StackDepth] takes 1 to {MaxStackDepth}.");
                // A frame is an address, or with build ids a struct bpf_stack_build_id of 32 bytes.
                (map.KeyBytes, map.ValueBytes) = (4, frames * ((options.Flags & StackBuildIds) != 0 ? 32 : 8));
                break;

            case MapKind.DevMap or MapKind.DevMapHash or MapKind.CpuMap:
                if (SizeOf(arguments[0]) is not (4 or 8))
                    return Fail(DiagnosticCodes.UnsupportedType, $"has values of type '{arguments[0]}': a value is 4 bytes, or 8 with a program (BpfDevmapVal, BpfCpumapVal).");
                (map.Value, map.KeyBytes, map.ValueBytes) = (arguments[0], 4, SizeOf(arguments[0]));
                break;

            case MapKind.XskMap:
                (map.KeyBytes, map.ValueBytes) = (4, 4);
                break;

            case MapKind.SockMap or MapKind.ReusePortSockArray:
                (map.KeyBytes, map.ValueBytes) = (4, 8);
                break;

            case MapKind.SockHash:
                (map.Key, map.ValueBytes) = (arguments[0], 8);
                break;

            case MapKind.SkStorage or MapKind.InodeStorage or MapKind.TaskStorage or MapKind.CgrpStorage:
                (map.Key, map.Value) = (i32, arguments[0]);
                map.Flags |= NoPrealloc;
                break;

            case MapKind.CgroupStorage or MapKind.PerCpuCgroupStorage:
                // The key is a struct bpf_cgroup_storage_key, of 16 bytes.
                (map.Value, map.KeyBytes, map.ValueBytes) = (arguments[0], 16, SizeOf(arguments[0]));
                break;

            case MapKind.BloomFilter:
                var hashes = options.BloomHashes ?? 0;
                if (hashes is < 0 or > 15)
                    return Fail(DiagnosticCodes.UnsupportedType, $"uses {hashes} hash functions: [BloomHashes] takes 1 to 15.");
                (map.Value, map.HasKey, map.Extra) = (arguments[0], false, (ulong)hashes);
                break;

            case MapKind.ArrayOfMaps or MapKind.HashOfMaps:
                if (template)
                    return Fail(DiagnosticCodes.UnsupportedType, "holds maps of maps, which the kernel does not allow.");
                var inner = arguments[^1];
                // The kernel takes as inner maps only those it can tell are alike: not a program array, an arena or a storage map.
                if (!IsMapType(inner) || Find(NameOf(inner)!)!.Value.Kind is MapKind.ProgramArray or MapKind.Arena or MapKind.CgroupStorage or MapKind.PerCpuCgroupStorage
                    or MapKind.SkStorage or MapKind.InodeStorage or MapKind.TaskStorage or MapKind.CgrpStorage)
                    return Fail(DiagnosticCodes.UnsupportedType, $"holds maps of type '{inner}': an inner map is a map type of Nbpf.Kernel other than a program array, an arena or a storage map.");
                if (Find(NameOf(inner)!)!.Value.Kind is not MapKind.PerfEventArray && options.InnerMaxEntries is null)
                    return Fail(DiagnosticCodes.MapNeedsMaxEntries, "needs [InnerMaxEntries(n)]: the maps it holds have a fixed size too.");
                map.Inner = Declare("inner map", inner, new Options(options.InnerMaxEntries, options.InnerFlags, options.StackDepth, options.BloomHashes, null, 0), diagnostics, where, member);
                if (map.Inner is null)
                    return null;
                if (kind == MapKind.HashOfMaps)
                    map.Key = arguments[0];
                else
                    map.KeyBytes = 4;
                map.HasValue = false;
                break;
        }

        // What the host and the programs both read and write must lie the same way for each: a key or value with no layout cannot.
        if (map.HasKey && map.KeyBytes == 0 && TypeLayouts.Of(map.Key, out var keyProblem) is null)
            return Fail(DiagnosticCodes.UnsupportedType, $"has keys of type '{map.Key}': {keyProblem}.");
        if ((map.HasValue && map.ValueBytes == 0 || map.CarriesOneEvent) && TypeLayouts.Of(map.Value, out var valueProblem) is null)
            return Fail(DiagnosticCodes.UnsupportedType, $"has values of type '{map.Value}': {valueProblem}.");

        return map;
    }

    /// <summary>
    /// The shape of a map of type <paramref name="type"/> that a lookup in a map of maps gives: what its operations need to know about it. Null for a type that is
    /// no map, and for a map that cannot be declared, with the reason in <paramref name="refusal"/>: no field declares this map, so the reason belongs to the
    /// statement that uses it, which the caller knows.
    /// </summary>
    internal static MapInfo? Template(TypeSig type, out Diagnostic? refusal)
    {
        refusal = null;
        if (!IsMapType(type))
            return null;

        var found = new DiagnosticBag();
        var map = Declare("inner map", type, new Options(null, 0, null, null, null, 0), found, "inner map", null, template: true);
        refusal = found.FirstOrDefault();
        return map;
    }
}
