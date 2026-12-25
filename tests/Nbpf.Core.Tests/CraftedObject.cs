using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Core.Insns;
using Nbpf.Elf;

namespace Nbpf.Core.Tests;

/// <summary>
/// A BPF object file written section by section, for the shapes no fixture has: the bytes of an ELF64 relocatable object as clang lays one out,
/// with the sections, symbols and relocations a test asks for and nothing else.
/// </summary>
internal sealed class CraftedObject
{
    private sealed record Section(string Name, ElfSectionType Type, ElfSectionFlags Flags, byte[] Data, ulong Size)
    {
        public List<(ulong Offset, int Symbol, BpfRelocationType Type)> Relocations { get; } = [];
    }

    private readonly record struct Symbol(string Name, int Section, ulong Value, ulong Size, ElfSymbolType Type, ElfSymbolBinding Binding);

    private readonly List<Section> _sections = [new("", ElfSectionType.Null, ElfSectionFlags.None, [], 0)];
    private readonly List<Symbol> _symbols = [new("", 0, 0, 0, ElfSymbolType.NoType, ElfSymbolBinding.Local)];

    /// <summary>A section with these bytes; its index.</summary>
    public int Data(string name, byte[] data, ElfSectionFlags flags = ElfSectionFlags.Alloc) =>
        Add(new(name, ElfSectionType.ProgBits, flags, data, (ulong)data.Length));

    /// <summary>A section of instructions; its index.</summary>
    public int Code(string name, params BpfInsn[] insns) =>
        Data(name, MemoryMarshal.AsBytes(insns.AsSpan()).ToArray(), ElfSectionFlags.Alloc | ElfSectionFlags.Execute);

    /// <summary>A symbol in a section; its index, which a relocation names it by.</summary>
    public int Define(
        string name, int section, ulong value, ulong size, ElfSymbolType type = ElfSymbolType.Func, ElfSymbolBinding binding = ElfSymbolBinding.Global)
    {
        _symbols.Add(new(name, section, value, size, type, binding));
        return _symbols.Count - 1;
    }

    /// <summary>The symbol of a section itself, which clang relocates a static function's address and a string literal against.</summary>
    public int SectionSymbol(int section) => Define("", section, 0, 0, ElfSymbolType.Section, ElfSymbolBinding.Local);

    public void Relocate(int section, ulong offset, int symbol, BpfRelocationType type = BpfRelocationType.Bpf64_64) =>
        _sections[section].Relocations.Add((offset, symbol, type));

    public byte[] Build(bool bigEndian = false)
    {
        var strings = new MemoryStream();
        strings.WriteByte(0);
        uint Name(string name)
        {
            if (name.Length == 0)
                return 0;
            var at = (uint)strings.Length;
            strings.Write(Encoding.UTF8.GetBytes(name));
            strings.WriteByte(0);
            return at;
        }

        var sections = new List<(uint Name, ElfSectionType Type, ElfSectionFlags Flags, byte[] Data, ulong Size, uint Link, uint Info, ulong EntrySize)>();
        foreach (var section in _sections)
            sections.Add((Name(section.Name), section.Type, section.Flags, section.Data, section.Size, 0, 0, 0));

        var relocated = _sections.Count(s => s.Relocations.Count > 0);
        var symtab = _sections.Count + relocated;
        for (var i = 0; i < _sections.Count; i++)
        {
            var relocations = _sections[i].Relocations;
            if (relocations.Count == 0)
                continue;
            var data = new byte[relocations.Count * 16];
            for (var k = 0; k < relocations.Count; k++)
            {
                Write64(data.AsSpan(k * 16), relocations[k].Offset, bigEndian);
                Write64(data.AsSpan(k * 16 + 8), (ulong)relocations[k].Symbol << 32 | (uint)relocations[k].Type, bigEndian);
            }

            sections.Add((Name(".rel" + _sections[i].Name), ElfSectionType.Rel, ElfSectionFlags.InfoLink, data, (ulong)data.Length, (uint)symtab, (uint)i, 16));
        }

        var symbols = new byte[_symbols.Count * 24];
        for (var i = 0; i < _symbols.Count; i++)
        {
            var symbol = _symbols[i];
            var at = symbols.AsSpan(i * 24);
            Write32(at, Name(symbol.Name), bigEndian);
            at[4] = (byte)((byte)symbol.Binding << 4 | (byte)symbol.Type);
            Write16(at[6..], (ushort)symbol.Section, bigEndian);
            Write64(at[8..], symbol.Value, bigEndian);
            Write64(at[16..], symbol.Size, bigEndian);
        }

        sections.Add((Name(".symtab"), ElfSectionType.SymTab, ElfSectionFlags.None, symbols, (ulong)symbols.Length, (uint)symtab + 1, 0, 24));
        var strtab = Name(".strtab");
        var table = strings.ToArray();
        sections.Add((strtab, ElfSectionType.StrTab, ElfSectionFlags.None, table, (ulong)table.Length, 0, 0, 0));

        var file = new MemoryStream();
        file.Write(new byte[64]);
        var offsets = new long[sections.Count];
        for (var i = 0; i < sections.Count; i++)
        {
            while (file.Length % 8 != 0)
                file.WriteByte(0);
            offsets[i] = file.Length;
            file.Write(sections[i].Data);
        }

        while (file.Length % 8 != 0)
            file.WriteByte(0);
        var headers = file.Length;
        for (var i = 0; i < sections.Count; i++)
        {
            var header = new byte[64];
            var (name, type, flags, _, size, link, info, entrySize) = sections[i];
            Write32(header, name, bigEndian);
            Write32(header.AsSpan(4), (uint)type, bigEndian);
            Write64(header.AsSpan(8), (ulong)flags, bigEndian);
            Write64(header.AsSpan(24), i == 0 ? 0 : (ulong)offsets[i], bigEndian);
            Write64(header.AsSpan(32), size, bigEndian);
            Write32(header.AsSpan(40), link, bigEndian);
            Write32(header.AsSpan(44), info, bigEndian);
            Write64(header.AsSpan(48), 8, bigEndian);
            Write64(header.AsSpan(56), entrySize, bigEndian);
            file.Write(header);
        }

        var bytes = file.ToArray();
        new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F', 2, (byte)(bigEndian ? 2 : 1), 1 }.CopyTo(bytes, 0);
        Write16(bytes.AsSpan(16), (ushort)ElfFileType.Relocatable, bigEndian);
        Write16(bytes.AsSpan(18), (ushort)ElfMachine.Bpf, bigEndian);
        Write32(bytes.AsSpan(20), 1, bigEndian);
        Write64(bytes.AsSpan(0x28), (ulong)headers, bigEndian);
        Write16(bytes.AsSpan(0x34), 64, bigEndian);
        Write16(bytes.AsSpan(0x3A), 64, bigEndian);
        Write16(bytes.AsSpan(0x3C), (ushort)sections.Count, bigEndian);
        Write16(bytes.AsSpan(0x3E), (ushort)(sections.Count - 1), bigEndian);
        return bytes;
    }

    private int Add(Section section)
    {
        _sections.Add(section);
        return _sections.Count - 1;
    }

    private static void Write16(Span<byte> at, ushort value, bool bigEndian)
    {
        if (bigEndian)
            BinaryPrimitives.WriteUInt16BigEndian(at, value);
        else
            BinaryPrimitives.WriteUInt16LittleEndian(at, value);
    }

    private static void Write32(Span<byte> at, uint value, bool bigEndian)
    {
        if (bigEndian)
            BinaryPrimitives.WriteUInt32BigEndian(at, value);
        else
            BinaryPrimitives.WriteUInt32LittleEndian(at, value);
    }

    private static void Write64(Span<byte> at, ulong value, bool bigEndian)
    {
        if (bigEndian)
            BinaryPrimitives.WriteUInt64BigEndian(at, value);
        else
            BinaryPrimitives.WriteUInt64LittleEndian(at, value);
    }
}
