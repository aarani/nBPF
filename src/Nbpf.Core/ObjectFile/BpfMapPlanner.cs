using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

/// <summary>Everything needed to create one map for an object: a decoded user map
/// definition or a synthesized global-data section map. Pure data — no fds yet.</summary>
internal readonly record struct BpfMapSpec(
    string Name,            // "counts", or a global-data section's name (".rodata", ".data.foo")
    BpfMapType Type,
    uint KeySize,
    uint ValueSize,
    uint MaxEntries,
    BpfMapCreateFlags Flags,
    byte[]? InitialValue,   // written at key 0 before load; null = nothing to write
    bool Freeze,            // BPF_MAP_FREEZE after populating (only read-only global data, and .kconfig)
    uint BtfKeyTypeId = 0,  // the types of keys and values in the object's BTF, 0 = none
    uint BtfValueTypeId = 0,
    bool PinByName = false)  // libbpf's __uint(pinning, LIBBPF_PIN_BY_NAME)
{
    /// <summary>map_extra: a bloom filter's hashes, an arena's user address.</summary>
    public ulong MapExtra { get; init; }

    /// <summary>For a map-of-maps: what its inner maps are like, from its <c>values</c> member.</summary>
    public BpfInnerMapSpec? Inner { get; init; }

    /// <summary>The static initializers of <c>values</c>: the maps of a map-of-maps, or the programs of a program array, by slot.</summary>
    public IReadOnlyList<BpfMapSlot>? Slots { get; init; }

    /// <summary>For an arena: the object's <c>__arena</c> globals (<c>.addr_space.1</c>), to copy into it.</summary>
    public byte[]? ArenaData { get; init; }
}

/// <summary>The template of a map-of-maps' inner maps (a record struct cannot hold itself).</summary>
internal sealed record BpfInnerMapSpec(BpfMapSpec Spec);

/// <summary>One static initializer of a map's <c>values</c>: what goes at <paramref name="Index"/>, a map or a program of the object, by name.</summary>
internal readonly record struct BpfMapSlot(uint Index, string Symbol, bool IsProgram);

/// <summary>
/// Decides which maps an object needs: the BTF-defined user maps from ".maps",
/// plus one single-entry array per global-data section. Pure — no syscalls.
/// </summary>
internal static class BpfMapPlanner
{
    /// <summary>The section clang puts <c>__arena</c> (address space 1) globals in.</summary>
    internal const string ArenaSection = ".addr_space.1";

    internal static IReadOnlyList<BpfMapSpec> Plan(IElfObject elf, IBtfTypeGraph? btf)
    {
        var specs = new List<BpfMapSpec>();

        if (elf.FindSection(".maps") is { } maps)
        {
            if (btf is null)
                throw new NotSupportedException(
                    "The object has a .maps section but no .BTF section; " +
                    "BTF-defined maps cannot be decoded without it.");

            foreach (var def in BtfMapDefReader.Read(btf))
                specs.Add(WithValues(UserMap(def), def, elf, maps));
        }

        // docs/loader/relocations-and-co-re.md: clang emits DATASEC sizes of zero in an unlinked .o, so the
        // value size must come from the ELF section header, never from BTF.
        foreach (var (section, kind) in GlobalDataSections.Of(elf))
        {
            // None for a section without variables, such as .rodata.str1.1 (string literals).
            var datasec = btf?.Find(section.Name, BtfKind.Datasec);
            CheckGlobals(section, datasec as IBtfDatasec);
            // A global-data map has no key type; its one value is the whole section, which the DATASEC describes.
            specs.Add(GlobalDataMap(section, kind) with { BtfValueTypeId = (uint)(datasec?.Id ?? 0) });
        }

        if (elf.FindSection(ArenaSection) is { Size: > 0 } arena)
            PlaceArenaData(specs, arena);

        return specs;
    }

    /// <summary>The loader takes a global's place from the object, and reads and writes there: it has to be inside the section.</summary>
    private static void CheckGlobals(IElfSection section, IBtfDatasec? datasec)
    {
        // Offsets into the section are ints from here on.
        if (section.Size > int.MaxValue)
            throw new InvalidDataException($"Section '{section.Name}' is {section.Size} bytes, too large for a global-data map.");

        foreach (var variable in datasec?.Variables ?? [])
        {
            if ((ulong)variable.Offset + variable.Size > section.Size)
                throw new InvalidDataException(
                    $"Global '{variable.Variable.Name}' ({variable.Size} bytes at offset {variable.Offset}) is outside section '{section.Name}', which is {section.Size} bytes.");
        }
    }

    private static BpfMapSpec UserMap(in BtfMapDef def)
    {
        var type = (BpfMapType)def.MapType;
        if (!Enum.IsDefined(type))
            throw new NotSupportedException(
                $"Map '{def.Name}' has BPF_MAP_TYPE {def.MapType}, which is not supported yet.");

        var typed = TakesBtfTypes(type);
        return new BpfMapSpec(
            def.Name, type, def.KeySize, def.ValueSize, def.MaxEntries,
            (BpfMapCreateFlags)def.MapFlags, InitialValue: null, Freeze: false,
            typed ? (uint)(def.KeyType?.Id ?? 0) : 0, typed ? (uint)(def.ValueType?.Id ?? 0) : 0, def.Pinning != 0)
        {
            MapExtra = def.MapExtra,
        };
    }

    /// <summary>
    /// False for the map types that take no BTF types for their keys and values: the kernel refuses them or has no use for them. The storage
    /// maps, at the other end, are not created without them.
    /// </summary>
    internal static bool TakesBtfTypes(BpfMapType type) => type is not (
        BpfMapType.PerfEventArray or BpfMapType.CgroupArray or BpfMapType.StackTrace or BpfMapType.ArrayOfMaps or BpfMapType.HashOfMaps or
        BpfMapType.DevMap or BpfMapType.DevMapHash or BpfMapType.CpuMap or BpfMapType.XskMap or BpfMapType.SockMap or BpfMapType.SockHash or
        BpfMapType.Arena);

    internal static bool IsMapOfMaps(BpfMapType type) => type is BpfMapType.ArrayOfMaps or BpfMapType.HashOfMaps;

    /// <summary>What a definition's <c>values</c> member says: the inner maps of a map-of-maps, and what is in the slots from the start.</summary>
    private static BpfMapSpec WithValues(BpfMapSpec spec, in BtfMapDef def, IElfObject elf, IElfSection maps)
    {
        if (def.ValuesType is null)
        {
            if (IsMapOfMaps(spec.Type))
                throw new NotSupportedException(
                    $"Map '{spec.Name}' is a map of maps with no 'values' member to say what its inner maps are like (__array(values, struct ...)).");
            return spec;
        }

        if (BtfMapDefReader.ReadInner(def) is { } inner)
        {
            if (!IsMapOfMaps(spec.Type))
                throw new NotSupportedException($"Map '{spec.Name}' is a {spec.Type} map with map definitions as its values; only a map of maps holds maps.");
            var template = UserMap(inner);
            if (IsMapOfMaps(template.Type) || inner.ValuesType is not null)
                throw new NotSupportedException($"The inner maps of '{spec.Name}' cannot be maps of maps or have values of their own.");
            spec = spec with { Inner = new BpfInnerMapSpec(template) };
        }
        else if (spec.Type != BpfMapType.ProgArray)
        {
            throw new NotSupportedException($"Map '{spec.Name}' is a {spec.Type} map with programs as its values; only a program array holds programs.");
        }

        var slots = Slots(spec, def.ValuesOffset, elf, maps);
        return slots.Count > 0 ? spec with { Slots = slots } : spec;
    }

    /// <summary>The initializers of <c>values</c>: a relocation in .maps for each, at the address of its element, naming the map or the function.</summary>
    private static List<BpfMapSlot> Slots(in BpfMapSpec spec, uint valuesOffset, IElfObject elf, IElfSection maps)
    {
        var slots = new List<BpfMapSlot>();
        var name = spec.Name;
        ElfSymbol? variable = null;
        foreach (var symbol in elf.Symbols)
        {
            if (symbol.SectionIndex == maps.Index && symbol.Type != ElfSymbolType.Section && symbol.Name == name)
                variable = symbol;
        }

        if (variable is not { } map)
            return slots;

        var first = map.Value + valuesOffset;
        foreach (var relocation in maps.Relocations)
        {
            if (relocation.Offset < first || relocation.Offset >= map.Value + map.Size)
                continue;
            if ((relocation.Offset - first) % 8 != 0 || relocation.SymbolIndex >= elf.Symbols.Count)
                throw new InvalidDataException($"Map '{name}': the initializer at 0x{relocation.Offset:X} of .maps is not an element of its values.");

            var target = elf.Symbols[(int)relocation.SymbolIndex];
            var isProgram = spec.Type == BpfMapType.ProgArray;
            if (isProgram ? target.Type != ElfSymbolType.Func : target.SectionIndex != maps.Index || target.Type == ElfSymbolType.Section)
                throw new InvalidDataException(
                    $"Map '{name}': the value at index {(relocation.Offset - first) / 8} is not {(isProgram ? "a program" : "a map")} of the object.");
            slots.Add(new BpfMapSlot((uint)((relocation.Offset - first) / 8), target.Name, isProgram));
        }

        return slots;
    }

    /// <summary>The <c>__arena</c> globals are copied into the object's arena, which has to be the one and only.</summary>
    private static void PlaceArenaData(List<BpfMapSpec> specs, IElfSection section)
    {
        var arenas = specs.Where(s => s.Type == BpfMapType.Arena).ToList();
        if (arenas.Count != 1)
            throw new NotSupportedException(
                $"The object has __arena variables ({ArenaSection}), which live in an arena map, and it has {arenas.Count} of them: it needs exactly one.");
        if (section.Relocations.Count > 0)
            throw new NotSupportedException($"{ArenaSection} holds pointers that need relocating, which is not supported: set them from a program.");

        var index = specs.IndexOf(arenas[0]);
        specs[index] = arenas[0] with
        {
            ArenaData = section.Type == ElfSectionType.NoBits ? new byte[(int)section.Size] : section.Data,
        };
    }

    private static BpfMapSpec GlobalDataMap(IElfSection section, GlobalDataKind kind)
    {
        // .bss is SHT_NOBITS — no bytes in the file, and none needed: the kernel
        // zero-initializes array map values.
        byte[]? initial = section.Type == ElfSectionType.NoBits ? null : section.Data;
        var readOnly = kind == GlobalDataKind.ReadOnly;

        return new BpfMapSpec(
            section.Name,
            kind == GlobalDataKind.PerCpu ? BpfMapType.PerCpuArray : BpfMapType.Array,
            KeySize: 4,
            ValueSize: (uint)section.Size,
            MaxEntries: 1,
            readOnly ? BpfMapCreateFlags.RdonlyProg : BpfMapCreateFlags.None,
            initial,
            Freeze: readOnly);
    }
}
