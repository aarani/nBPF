using Nbpf.Btf;
using Nbpf.Elf;

namespace Nbpf.SourceGen;

/// <summary>A program of the object: a function in a program section.</summary>
internal sealed record ProgramDescription(string Name, string Section);

/// <summary>A map the object declares (<c>.maps</c>), with its key and value types as the object's BTF has them.</summary>
internal sealed record MapDescription(string Name, uint Type, uint KeySize, uint ValueSize, uint MaxEntries, IBtfType? Key, IBtfType? Value);

internal enum GlobalKind { ReadOnly, Data, Bss }

/// <summary>A global variable of the object: in <c>.rodata</c> (a <c>static readonly</c> field in C#), <c>.data</c> or <c>.bss</c>, with the bytes it starts as.</summary>
internal sealed record GlobalDescription(string Name, GlobalKind Kind, int Offset, int Size, IBtfType Type, byte[] Default);

/// <summary>
/// What a host needs to know about a BPF object to give it a typed class: its programs, maps and globals, read from the object's ELF and BTF
/// with the loader's own parsers. Pure: no Roslyn, so it can be tested on real objects.
/// </summary>
internal sealed class ObjectDescription
{
    // linux/bpf.h's BPF_MAP_TYPE_*, the numbers a map definition carries.
    internal const uint MapHash = 1, MapArray = 2, MapProgArray = 3, MapPerCpuHash = 5, MapPerCpuArray = 6, MapLruHash = 9, MapLruPerCpuHash = 10, MapLpmTrie = 11, MapQueue = 22, MapStack = 23, MapRingBuf = 27;

    public string Name { get; }
    public IReadOnlyList<ProgramDescription> Programs { get; }
    public IReadOnlyList<MapDescription> Maps { get; }
    public IReadOnlyList<GlobalDescription> Globals { get; }

    private ObjectDescription(string name, IReadOnlyList<ProgramDescription> programs, IReadOnlyList<MapDescription> maps, IReadOnlyList<GlobalDescription> globals)
    {
        Name = name;
        Programs = programs;
        Maps = maps;
        Globals = globals;
    }

    /// <summary>The same object with other globals, so that a test can give the writer one that the compiler would not write.</summary>
    internal ObjectDescription WithGlobals(IReadOnlyList<GlobalDescription> globals) => new(Name, Programs, Maps, globals);

    /// <summary>Reads an object. Throws <see cref="ElfFormatException"/> or <see cref="BtfFormatException"/> for one that is not valid.</summary>
    public static ObjectDescription Read(string name, byte[] objectFile)
    {
        var elf = ElfReader.Read(objectFile);
        var btf = elf.FindSection(".BTF") is { } btfSection ? BtfReader.Read(btfSection.Data) : null;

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
        if (btf is not null)
        {
            foreach (var def in BtfMapDefReader.Read(btf))
                maps.Add(new MapDescription(def.Name, def.MapType, def.KeySize, def.ValueSize, def.MaxEntries, def.KeyType, def.ValueType));

            foreach (var (sectionName, kind) in new[] { (".rodata", GlobalKind.ReadOnly), (".data", GlobalKind.Data), (".bss", GlobalKind.Bss) })
            {
                if (btf.Find(sectionName, BtfKind.Datasec) is not IBtfDatasec datasec)
                    continue;

                var bytes = elf.FindSection(sectionName) is { Type: not ElfSectionType.NoBits } section ? section.Data : null;
                foreach (var variable in datasec.Variables)
                {
                    var size = (int)variable.Size;
                    var start = (int)variable.Offset;
                    var initial = new byte[size];
                    if (bytes is not null && start >= 0 && start + size <= bytes.Length)
                        Array.Copy(bytes, start, initial, 0, size);
                    globals.Add(new GlobalDescription(variable.Variable.Name, kind, start, size, variable.Variable.Type, initial));
                }
            }
        }

        return new ObjectDescription(name, programs, maps, globals);
    }
}
