using Nbpf.Btf;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.SourceGen;

/// <summary>A program of the object: a function in a program section.</summary>
internal sealed record ProgramDescription(string Name, string Section);

/// <summary>
/// A map the object declares (<c>.maps</c>), with its key and value types as the object's BTF has them. <paramref name="Event"/> is what a ring buffer carries when the object says so
/// (a <c>RingBuffer&lt;TEvent&gt;</c>: its event struct has a decl tag naming the map), and null for one that carries records of more than one type.
/// </summary>
internal sealed record MapDescription(string Name, uint Type, uint KeySize, uint ValueSize, uint MaxEntries, TypeShape? Key, TypeShape? Value, TypeShape? Event = null);

internal enum GlobalKind { ReadOnly, Data, Bss, Arena }

/// <summary>
/// A global variable of the object: in <paramref name="Section"/>, a <c>.rodata</c> (a <c>static readonly</c> field in C#), <c>.data</c> or <c>.bss</c> one, or
/// the object's arena (<c>.addr_space.1</c>), with the bytes it starts as.
/// </summary>
internal sealed record GlobalDescription(string Name, GlobalKind Kind, string Section, int Offset, int Size, TypeShape? Type, EquatableArray<byte> Default);

/// <summary>
/// What a host needs to know about a BPF object to give it a typed class: its programs, maps and globals, read from the object's ELF and BTF
/// with the loader's own parsers. Pure: no Roslyn, so it can be tested on real objects. Equal when it says the same, whatever else differs between two objects
/// (their instructions, their line information), so that the generator writes a class again only for an object that says something new.
/// <paramref name="StructOps"/> names the struct_ops variables (<c>.struct_ops</c> and <c>.struct_ops.link</c>), which the loader registers.
/// </summary>
internal sealed record ObjectDescription(
    string Name, EquatableArray<ProgramDescription> Programs, EquatableArray<MapDescription> Maps, EquatableArray<GlobalDescription> Globals, EquatableArray<string> StructOps)
{
    /// <summary>The text of the decl tag on a ring buffer's event struct, before the map's name (what the compiler writes: <c>ObjectWriter.RingBufferEventTag</c>).</summary>
    internal const string RingBufferEventTag = "nbpf:ringbuf:";

    // linux/bpf.h's BPF_MAP_TYPE_*, the numbers a map definition carries.
    internal const uint MapHash = 1, MapArray = 2, MapProgArray = 3, MapPerCpuHash = 5, MapPerCpuArray = 6, MapLruHash = 9, MapLruPerCpuHash = 10, MapLpmTrie = 11, MapQueue = 22, MapStack = 23, MapRingBuf = 27;
    internal const uint MapPerfEventArray = 4, MapStackTrace = 7, MapCgroupArray = 8, MapArrayOfMaps = 12, MapHashOfMaps = 13, MapDevMap = 14, MapSockMap = 15, MapCpuMap = 16, MapXskMap = 17;
    internal const uint MapSockHash = 18, MapCgroupStorage = 19, MapReusePortSockArray = 20, MapPerCpuCgroupStorage = 21, MapSkStorage = 24, MapDevMapHash = 25, MapInodeStorage = 28, MapTaskStorage = 29;
    internal const uint MapBloomFilter = 30, MapUserRingBuf = 31, MapCgrpStorage = 32, MapArena = 33;

    /// <summary>The same object with other programs, so that a test can give the writer one in a section it would not otherwise meet.</summary>
    internal ObjectDescription WithPrograms(IEnumerable<ProgramDescription> programs) => this with { Programs = programs.ToEquatableArray() };

    /// <summary>The same object with other maps, so that a test can give the writer types of any name.</summary>
    internal ObjectDescription WithMaps(IEnumerable<MapDescription> maps) => this with { Maps = maps.ToEquatableArray() };

    /// <summary>The same object with other globals, so that a test can give the writer one that the compiler would not write.</summary>
    internal ObjectDescription WithGlobals(IEnumerable<GlobalDescription> globals) => this with { Globals = globals.ToEquatableArray() };

    /// <summary>Reads an object. Throws <see cref="ElfFormatException"/> or <see cref="BtfFormatException"/> for one that is not valid.</summary>
    public static ObjectDescription Read(string name, byte[] objectFile)
    {
        var elf = ElfReader.Read(objectFile);
        // Fixed up as the loader does it: clang leaves the offsets of globals to the ELF symbols.
        var btf = elf.FindSection(".BTF") is { } btfSection ? BtfReader.Read(BtfDatasecFixup.Apply(btfSection.Data, elf)) : null;

        // The programs the loader would load: functions of the executable sections that are not .text (which holds the subprograms).
        var programs = new List<ProgramDescription>();
        foreach (var section in elf.Sections)
        {
            if (section.Type != ElfSectionType.ProgBits || (section.Flags & ElfSectionFlags.Execute) == 0 || section.Name == ".text")
                continue;
            foreach (var symbol in elf.Symbols)
                if (symbol.Type == ElfSymbolType.Func && symbol.SectionIndex == section.Index)
                    programs.Add(new ProgramDescription(symbol.Name, section.Name));
        }

        var maps = new List<MapDescription>();
        var globals = new List<GlobalDescription>();
        var shapes = new Dictionary<IBtfType, TypeShape?>();
        if (btf is not null)
        {
            // What a ring buffer carries: the structs tagged with its name.
            var events = new Dictionary<string, IBtfType>();
            foreach (var type in btf.Types)
                if (type is IBtfDeclTag { ComponentIndex: -1 } tag && tag.Value.StartsWith(RingBufferEventTag, StringComparison.Ordinal))
                    events[tag.Value.Substring(RingBufferEventTag.Length)] = tag.Target;

            foreach (var def in BtfMapDefReader.Read(btf))
                maps.Add(new MapDescription(def.Name, def.MapType, def.KeySize, def.ValueSize, def.MaxEntries,
                    TypeShape.Of(def.KeyType, shapes), TypeShape.Of(def.ValueType, shapes), events.TryGetValue(def.Name, out var carried) ? TypeShape.Of(carried, shapes) : null));

            // Per-CPU variables are no one value to read or set: their section is a per-CPU map of the loaded object, and the skeleton has no member for them.
            var sections = GlobalDataSections.Of(elf).Where(s => s.Kind != GlobalDataKind.PerCpu).Select(s => (
                s.Section,
                Kind: s.Kind switch { GlobalDataKind.ReadOnly => GlobalKind.ReadOnly, GlobalDataKind.Data => GlobalKind.Data, _ => GlobalKind.Bss },
                Label: s.Section.Name));
            // The variables of the object's arena are in a section of their own, which is no map by itself.
            if (elf.FindSection(".addr_space.1") is { } inArena)
                sections = sections.Append((inArena, GlobalKind.Arena, ".addr_space.1, in the arena"));

            foreach (var (section, kind, label) in sections)
            {
                if (btf.Find(section.Name, BtfKind.Datasec) is not IBtfDatasec datasec)
                    continue;

                var bytes = section.Type != ElfSectionType.NoBits ? section.Data : null;
                foreach (var variable in datasec.Variables)
                {
                    if (variable.Variable.Name.StartsWith("__str", StringComparison.Ordinal))
                        continue; // a string literal of the program's, not a global of its own

                    var size = (int)variable.Size;
                    var start = (int)variable.Offset;
                    var initial = new byte[size];
                    if (bytes is not null && (ulong)variable.Offset + variable.Size <= (ulong)bytes.Length)
                        Array.Copy(bytes, start, initial, 0, size);
                    globals.Add(new GlobalDescription(variable.Variable.Name, kind, label, start, size, TypeShape.Of(variable.Variable.Type, shapes), initial.ToEquatableArray()));
                }
            }
        }

        var structOps = new List<string>();
        foreach (var sectionName in new[] { ".struct_ops", ".struct_ops.link" })
        {
            if (btf?.Find(sectionName, BtfKind.Datasec) is IBtfDatasec datasec)
                foreach (var variable in datasec.Variables)
                    structOps.Add(variable.Variable.Name);
        }

        return new ObjectDescription(name, programs.ToEquatableArray(), maps.ToEquatableArray(), globals.ToEquatableArray(), structOps.ToEquatableArray());
    }
}
