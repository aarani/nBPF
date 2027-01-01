using System.Buffers.Binary;
using System.Text;

namespace Nbpf.Compiler.Object;

internal enum ElfSymbolKind : byte
{
    NoType = 0,
    Object = 1,
    Func = 2,
    Section = 3,
    File = 4,
}

/// <summary>A symbol-table entry, before the strings and indices are assigned.</summary>
internal sealed class ElfSym(string name, ElfSymbolKind kind, bool global, int section, ulong value, ulong size)
{
    internal string Name { get; } = name;
    internal ElfSymbolKind Kind { get; } = kind;
    internal bool Global { get; } = global;

    /// <summary>A global that yields to another definition of its name, as <c>__weak</c> does in C. Only for a <see cref="Global"/> symbol.</summary>
    internal bool Weak { get; init; }

    /// <summary>The index of the section the symbol is in (0 for undefined).</summary>
    internal int Section { get; } = section;

    internal ulong Value { get; } = value;
    internal ulong Size { get; } = size;
    internal int Index { get; set; } = -1;
}

internal sealed class ElfSection(string name, uint type, ulong flags, ulong align, byte[] data)
{
    internal string Name { get; } = name;
    internal uint Type { get; } = type;
    internal ulong Flags { get; } = flags;
    internal ulong Align { get; } = align;
    internal byte[] Data { get; set; } = data;

    /// <summary>For a section with no bytes in the file (<c>.bss</c>): its size.</summary>
    internal ulong NoBitsSize { get; init; }

    internal uint Link { get; set; }
    internal uint Info { get; set; }
    internal ulong EntrySize { get; init; }
}

/// <summary>One relocation: where, against which symbol, of what kind (R_BPF_64_64 is 1, R_BPF_64_32 is 10).</summary>
internal readonly record struct ElfRel(ulong Offset, ElfSym Symbol, uint Type);

/// <summary>
/// Writes a relocatable ELF64 object for eBPF: little-endian, machine 247, sections, one symbol table with
/// the locals first, and <c>SHT_REL</c> sections (BPF uses no addends; they are in the instruction). Only
/// what an eBPF loader reads is produced.
/// </summary>
internal sealed class ElfBuilder
{
    internal const uint ShtProgBits = 1, ShtSymTab = 2, ShtStrTab = 3, ShtNoBits = 8, ShtRel = 9;
    internal const ulong ShfWrite = 1, ShfAlloc = 2, ShfExec = 4, ShfInfoLink = 0x40;
    internal const uint RBpf6464 = 1, RBpf64Abs64 = 2, RBpf6432 = 10;
    private const ushort MachineBpf = 247;

    private readonly List<ElfSection> _sections = [new("", 0, 0, 0, [])]; // index 0 is the null section
    private readonly List<ElfSym> _symbols = [];
    private readonly Dictionary<ElfSection, List<ElfRel>> _relocations = [];

    /// <summary>Adds a section and returns its index.</summary>
    internal int Add(ElfSection section)
    {
        _sections.Add(section);
        return _sections.Count - 1;
    }

    internal int IndexOf(ElfSection section) => _sections.IndexOf(section);

    internal ElfSym AddSymbol(ElfSym symbol)
    {
        _symbols.Add(symbol);
        return symbol;
    }

    internal void AddRelocation(ElfSection target, ElfRel relocation)
    {
        if (!_relocations.TryGetValue(target, out var list))
            _relocations[target] = list = [];
        list.Add(relocation);
    }

    /// <summary>The object file.</summary>
    internal byte[] Build()
    {
        // Symbols: the null symbol and the locals first (the symbol table's sh_info is the first global).
        var ordered = _symbols.Where(s => !s.Global).Concat(_symbols.Where(s => s.Global)).ToList();
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].Index = i + 1;
        var firstGlobal = 1 + ordered.Count(s => !s.Global);

        // Relocation sections follow the sections they apply to; the symbol table and the string tables last.
        var all = new List<ElfSection>(_sections);
        foreach (var (target, relocations) in _relocations.OrderBy(p => _sections.IndexOf(p.Key)))
        {
            var data = new byte[relocations.Count * 16];
            for (var i = 0; i < relocations.Count; i++)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(i * 16), relocations[i].Offset);
                BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(i * 16 + 8), ((ulong)relocations[i].Symbol.Index << 32) | relocations[i].Type);
            }

            all.Add(new ElfSection(".rel" + target.Name, ShtRel, ShfInfoLink, 8, data) { EntrySize = 16, Info = (uint)_sections.IndexOf(target) });
        }

        var symbolNames = new StringTable();
        var symtab = new byte[(ordered.Count + 1) * 24];
        for (var i = 0; i < ordered.Count; i++)
        {
            var symbol = ordered[i];
            var entry = symtab.AsSpan((i + 1) * 24);
            BinaryPrimitives.WriteUInt32LittleEndian(entry, symbolNames.Add(symbol.Name));
            entry[4] = (byte)(((symbol.Weak ? 2 : symbol.Global ? 1 : 0) << 4) | (byte)symbol.Kind); // STB_WEAK, STB_GLOBAL, STB_LOCAL
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], (ushort)symbol.Section);
            BinaryPrimitives.WriteUInt64LittleEndian(entry[8..], symbol.Value);
            BinaryPrimitives.WriteUInt64LittleEndian(entry[16..], symbol.Size);
        }

        var symtabIndex = all.Count;
        var strtabIndex = all.Count + 1;
        foreach (var rel in all.Where(s => s.Type == ShtRel))
            rel.Link = (uint)symtabIndex;
        all.Add(new ElfSection(".symtab", ShtSymTab, 0, 8, symtab) { EntrySize = 24, Link = (uint)strtabIndex, Info = (uint)firstGlobal });
        all.Add(new ElfSection(".strtab", ShtStrTab, 0, 1, symbolNames.ToArray()));

        var sectionNames = new StringTable();
        var shstrtab = new ElfSection(".shstrtab", ShtStrTab, 0, 1, []);
        var nameOffsets = all.Select(s => sectionNames.Add(s.Name)).ToList();
        var shstrtabName = sectionNames.Add(shstrtab.Name);
        shstrtab.Data = sectionNames.ToArray();
        all.Add(shstrtab);
        nameOffsets.Add(shstrtabName);

        // Layout: header, then every section's bytes at its alignment, then the section header table.
        var offsets = new ulong[all.Count];
        var cursor = 64UL;
        for (var i = 1; i < all.Count; i++)
        {
            var align = Math.Max(all[i].Align, 1UL);
            cursor = (cursor + align - 1) / align * align;
            offsets[i] = cursor;
            cursor += all[i].Type == ShtNoBits ? 0 : (ulong)all[i].Data.Length;
        }

        var tableOffset = (cursor + 7) / 8 * 8;
        var file = new byte[tableOffset + (ulong)all.Count * 64];
        WriteHeader(file, tableOffset, (ushort)all.Count, (ushort)(all.Count - 1));
        for (var i = 1; i < all.Count; i++)
            all[i].Data.CopyTo(file, (int)offsets[i]);

        for (var i = 0; i < all.Count; i++)
        {
            var section = all[i];
            var header = file.AsSpan((int)(tableOffset + (ulong)i * 64));
            if (i == 0)
                continue;

            BinaryPrimitives.WriteUInt32LittleEndian(header, nameOffsets[i]);
            BinaryPrimitives.WriteUInt32LittleEndian(header[4..], section.Type);
            BinaryPrimitives.WriteUInt64LittleEndian(header[8..], section.Flags);
            BinaryPrimitives.WriteUInt64LittleEndian(header[24..], offsets[i]);
            BinaryPrimitives.WriteUInt64LittleEndian(header[32..], section.Type == ShtNoBits ? section.NoBitsSize : (ulong)section.Data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(header[40..], section.Link);
            BinaryPrimitives.WriteUInt32LittleEndian(header[44..], section.Info);
            BinaryPrimitives.WriteUInt64LittleEndian(header[48..], section.Align);
            BinaryPrimitives.WriteUInt64LittleEndian(header[56..], section.EntrySize);
        }

        return file;
    }

    private static void WriteHeader(byte[] file, ulong sectionTable, ushort sectionCount, ushort nameSection)
    {
        file[0] = 0x7F;
        file[1] = (byte)'E';
        file[2] = (byte)'L';
        file[3] = (byte)'F';
        file[4] = 2; // ELFCLASS64
        file[5] = 1; // little-endian
        file[6] = 1; // EV_CURRENT
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(16), 1); // ET_REL
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(18), MachineBpf);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt64LittleEndian(file.AsSpan(40), sectionTable);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(52), 64); // e_ehsize
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(58), 64); // e_shentsize
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(60), sectionCount);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(62), nameSection);
    }

    private sealed class StringTable
    {
        private readonly List<byte> _bytes = [0];
        private readonly Dictionary<string, uint> _offsets = new() { [""] = 0 };

        internal uint Add(string text)
        {
            if (_offsets.TryGetValue(text, out var known))
                return known;
            var offset = (uint)_bytes.Count;
            _bytes.AddRange(Encoding.UTF8.GetBytes(text));
            _bytes.Add(0);
            return _offsets[text] = offset;
        }

        internal byte[] ToArray() => [.. _bytes];
    }
}
