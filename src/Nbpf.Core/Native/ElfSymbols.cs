using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Nbpf.Core.Native;

/// <summary>
/// Finds a function in an ELF binary (an executable or shared library such as libc) and
/// turns it into the file offset a uprobe is placed at, as libbpf does:
/// <c>st_value − sh_addr + sh_offset</c> of the section the symbol is in. Only the
/// section headers, the symbol tables, their string tables and the symbol version sections
/// are read, so large binaries cost little. Nbpf.Elf isn't used: it reads BPF objects only,
/// by design.
/// </summary>
internal static class ElfSymbols
{
    internal const int SectionHeaderSize = 64;
    private const int SymbolSize = 24;
    private const uint SHT_SYMTAB = 2, SHT_DYNSYM = 11, SHT_GNU_VERDEF = 0x6FFFFFFD, SHT_GNU_VERSYM = 0x6FFFFFFF;
    private const byte STT_FUNC = 2, STT_GNU_IFUNC = 10;
    private const byte STB_LOCAL = 0, STB_WEAK = 2;
    private const ushort VERSYM_HIDDEN = 0x8000, VER_FLG_BASE = 1;
    private const ushort SHN_UNDEF = 0, SHN_LORESERVE = 0xFF00;

    /// <summary>A defined function symbol whose name matched.</summary>
    private readonly record struct Candidate(string Name, byte Binding, ulong Offset, int Rank, bool IsIfunc);

    /// <summary>
    /// The file offset of function <paramref name="function"/> in <paramref name="path"/>. A bare
    /// name means what the linker would bind a new caller to: the default version before the
    /// compat ones, then a global symbol before a weak one before a local one. <c>name@VERSION</c>
    /// or <c>name@@VERSION</c> selects that version.
    /// </summary>
    internal static ulong FileOffsetOf(string path, string function)
    {
        using var file = OpenRead(path);

        var sections = ReadSections(file, path, out _);
        int sectionCount = sections.Length / SectionHeaderSize;

        // The dynamic table first, as in libbpf: it says what other binaries bind to. The full
        // one (locals included), which stripping removes, for everything that isn't exported.
        bool sawSymbols = false;
        foreach (uint wanted in new[] { SHT_DYNSYM, SHT_SYMTAB })
        {
            for (int i = 0; i < sectionCount; i++)
            {
                var sh = Section(sections, i);
                if (BinaryPrimitives.ReadUInt32LittleEndian(sh[4..]) != wanted)
                    continue;
                sawSymbols = true;

                uint link = BinaryPrimitives.ReadUInt32LittleEndian(sh[40..]);
                if (link >= sectionCount)
                    throw new InvalidDataException($"'{path}': symbol table {i} links to no string table.");
                var versions = wanted == SHT_DYNSYM ? ReadVersions(file, path, sections, i) : default;
                if (FindFunction(file, path, sections, sh, Section(sections, (int)link), versions, function) is { } offset)
                    return offset;
            }
        }

        throw new ArgumentException(sawSymbols
            ? $"'{path}' has no function named '{function}' in its symbol tables."
            : $"'{path}' has no symbol table (it is stripped), so '{function}' can't be found by name; " +
              "probe it by file offset instead.", nameof(function));
    }

    /// <summary>
    /// The functions of <paramref name="path"/> whose names <paramref name="wanted"/> takes, with the file offset of each, one for each place
    /// (a binary lists a function in both its symbol tables, and may give one place several names). IFUNCs are left out: their symbol is not the
    /// code that runs.
    /// </summary>
    internal static IReadOnlyList<(string Name, ulong FileOffset)> Functions(string path, Func<string, bool> wanted)
    {
        using var file = OpenRead(path);
        var sections = ReadSections(file, path, out _);
        var found = new SortedDictionary<ulong, string>();
        foreach (uint table in new[] { SHT_SYMTAB, SHT_DYNSYM })
        {
            for (int i = 0; i < sections.Length / SectionHeaderSize; i++)
            {
                var sh = Section(sections, i);
                if (BinaryPrimitives.ReadUInt32LittleEndian(sh[4..]) != table)
                    continue;
                uint link = BinaryPrimitives.ReadUInt32LittleEndian(sh[40..]);
                if (link >= sections.Length / SectionHeaderSize)
                    throw new InvalidDataException($"'{path}': symbol table {i} links to no string table.");
                var symbols = ReadSection(file, path, sh);
                var names = ReadSection(file, path, Section(sections, (int)link));
                for (int o = 0; o + SymbolSize <= symbols.Length; o += SymbolSize)
                {
                    var sym = symbols.AsSpan(o, SymbolSize);
                    uint nameOffset = BinaryPrimitives.ReadUInt32LittleEndian(sym);
                    ushort sectionIndex = BinaryPrimitives.ReadUInt16LittleEndian(sym[6..]);
                    if ((sym[4] & 0x0F) != STT_FUNC || sectionIndex == SHN_UNDEF || sectionIndex >= SHN_LORESERVE || nameOffset >= names.Length)
                        continue;
                    var text = names.AsSpan((int)nameOffset);
                    var name = Encoding.UTF8.GetString(text[..Math.Max(0, text.IndexOf((byte)0))]);
                    if (name.Length == 0 || !wanted(name))
                        continue;
                    var section = SectionOf(sections, sectionIndex, name, path);
                    ulong value = BinaryPrimitives.ReadUInt64LittleEndian(sym[8..]);
                    found.TryAdd(value - BinaryPrimitives.ReadUInt64LittleEndian(section[16..]) + BinaryPrimitives.ReadUInt64LittleEndian(section[24..]), name);
                }
            }
        }

        return found.Select(f => (f.Value, f.Key)).ToList();
    }

    /// <summary>The section headers of a little-endian 64-bit ELF file, and its header's type (ET_EXEC, ET_DYN).</summary>
    internal static byte[] ReadSections(SafeFileHandle file, string path, out ushort type)
    {
        Span<byte> header = stackalloc byte[64];
        ReadExactly(file, header, 0, path);
        ReadOnlySpan<byte> magic = [0x7F, (byte)'E', (byte)'L', (byte)'F'];
        if (!header[..4].SequenceEqual(magic))
            throw new ArgumentException($"'{path}' is not an ELF file.", nameof(path));
        if (header[4] != 2 || header[5] != 1)
            throw new NotSupportedException(
                $"'{path}' is not a little-endian 64-bit ELF file; only those can be probed here.");

        type = BinaryPrimitives.ReadUInt16LittleEndian(header[0x10..]);
        ulong sectionTable = BinaryPrimitives.ReadUInt64LittleEndian(header[0x28..]);
        int sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(header[0x3C..]);
        if (sectionTable == 0 || sectionCount == 0)
            throw new ArgumentException($"'{path}' has no section headers, so it has no symbols to find.", nameof(path));

        return ReadRange(file, path, sectionTable, (ulong)sectionCount * SectionHeaderSize, "its section headers");
    }

    /// <summary>The bytes of the section whose header is <paramref name="header"/>.</summary>
    /// <exception cref="InvalidDataException">The header puts the section outside the file.</exception>
    internal static byte[] ReadSection(SafeFileHandle file, string path, ReadOnlySpan<byte> header)
        => ReadRange(
            file, path, BinaryPrimitives.ReadUInt64LittleEndian(header[24..]), BinaryPrimitives.ReadUInt64LittleEndian(header[32..]), "a section");

    /// <summary>
    /// <paramref name="size"/> bytes of the file at <paramref name="offset"/>, both as the file itself gives them: they are checked against its
    /// length before anything is allocated, so a file that claims more than it has costs nothing.
    /// </summary>
    internal static byte[] ReadRange(SafeFileHandle file, string path, ulong offset, ulong size, string what)
    {
        ulong length = (ulong)RandomAccess.GetLength(file);
        if (offset > length || size > length - offset)
            throw new InvalidDataException(
                $"'{path}' is damaged or truncated: {what} would be {size} bytes at offset {offset}, and the file has {length}.");
        if (size > (ulong)Array.MaxLength)
            throw new InvalidDataException($"'{path}': {what} is {size} bytes, more than can be read at once.");

        var bytes = new byte[(int)size];
        ReadExactly(file, bytes, (long)offset, path);
        return bytes;
    }

    private static ulong? FindFunction(
        SafeFileHandle file, string path, byte[] sections, ReadOnlySpan<byte> symtab, ReadOnlySpan<byte> strtab,
        (byte[]? Versym, Dictionary<int, string>? Names) versions, string function)
    {
        var symbols = ReadSection(file, path, symtab);
        var names = ReadSection(file, path, strtab);
        if (versions.Versym is { } versym && versym.Length / 2 < symbols.Length / SymbolSize)
            throw new InvalidDataException($"'{path}': the symbol version table is shorter than the symbol table.");

        var (name, version) = SplitVersion(function);
        byte[] wanted = Encoding.UTF8.GetBytes(name);
        var candidates = new List<Candidate>();
        for (int o = 0; o + SymbolSize <= symbols.Length; o += SymbolSize)
        {
            var sym = symbols.AsSpan(o, SymbolSize);
            uint nameOffset = BinaryPrimitives.ReadUInt32LittleEndian(sym);
            if (nameOffset >= names.Length || !NameIs(names.AsSpan((int)nameOffset), wanted))
                continue;

            byte type = (byte)(sym[4] & 0x0F);
            ushort sectionIndex = BinaryPrimitives.ReadUInt16LittleEndian(sym[6..]);
            ulong value = BinaryPrimitives.ReadUInt64LittleEndian(sym[8..]);
            if (sectionIndex == SHN_UNDEF || sectionIndex >= SHN_LORESERVE)
                continue; // an import (or an absolute/common symbol), not code in this file
            if (type != STT_FUNC && type != STT_GNU_IFUNC)
                continue;

            // .symtab spells a version in the name; .dynsym keeps it in the version sections.
            var rest = names.AsSpan((int)nameOffset);
            string symbolName = Encoding.UTF8.GetString(rest[..rest.IndexOf((byte)0)]);
            string? symbolVersion = SplitVersion(symbolName).Version;
            bool hidden = symbolVersion is not null && !symbolName.Contains("@@", StringComparison.Ordinal);
            if (versions.Versym is { } table)
            {
                ushort entry = BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(o / SymbolSize * 2));
                hidden = (entry & VERSYM_HIDDEN) != 0;
                if (versions.Names!.TryGetValue(entry & ~VERSYM_HIDDEN, out symbolVersion))
                    symbolName += (hidden ? "@" : "@@") + symbolVersion;
            }
            if (version is not null && version != symbolVersion)
                continue;

            var section = SectionOf(sections, sectionIndex, function, path);
            ulong address = BinaryPrimitives.ReadUInt64LittleEndian(section[16..]);
            ulong offset = BinaryPrimitives.ReadUInt64LittleEndian(section[24..]);
            byte binding = (byte)(sym[4] >> 4);
            int rank = (hidden ? 0 : 3) + binding switch { STB_LOCAL => 0, STB_WEAK => 1, _ => 2 };
            candidates.Add(new(symbolName, binding, value - address + offset, rank, type == STT_GNU_IFUNC));
        }
        if (candidates.Count == 0)
            return null;

        int bestRank = candidates.Max(c => c.Rank);
        var best = candidates.Where(c => c.Rank == bestRank).ToList();
        if (best.Any(c => c.IsIfunc))
            throw new NotSupportedException(
                $"'{function}' in '{path}' is an IFUNC: the symbol is the resolver that picks an " +
                "implementation at load time, not the code that runs. Probe the implementation instead.");
        if (best.Any(c => c.Offset != best[0].Offset))
            throw new ArgumentException(
                $"'{function}' is ambiguous in '{path}': " +
                string.Join(", ", best.Select(c =>
                    $"{c.Name} ({(c.Binding == STB_LOCAL ? "local" : c.Binding == STB_WEAK ? "weak" : "global")}, " +
                    $"file offset 0x{c.Offset:x})")) +
                ". Name a version as function@VERSION if they differ in one, or probe by file offset.",
                nameof(function));
        return best[0].Offset;
    }

    /// <summary>The .gnu.version entries of symbol table <paramref name="symtab"/> and the names
    /// .gnu.version_d gives their indexes; no entries when the file doesn't version it.</summary>
    private static (byte[]? Versym, Dictionary<int, string>? Names) ReadVersions(
        SafeFileHandle file, string path, byte[] sections, int symtab)
    {
        byte[]? versym = null;
        var names = new Dictionary<int, string>();
        int count = sections.Length / SectionHeaderSize;
        for (int i = 0; i < count; i++)
        {
            var sh = Section(sections, i);
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(sh[4..]);
            uint link = BinaryPrimitives.ReadUInt32LittleEndian(sh[40..]);
            if (type == SHT_GNU_VERSYM && link == symtab)
            {
                versym = ReadSection(file, path, sh);
            }
            else if (type == SHT_GNU_VERDEF)
            {
                if (link >= count)
                    throw new InvalidDataException($"'{path}': the version definitions link to no string table.");
                ReadVersionNames(path, ReadSection(file, path, sh), ReadSection(file, path, Section(sections, (int)link)), names);
            }
        }
        return (versym, names);
    }

    private static void ReadVersionNames(string path, byte[] verdef, byte[] strings, Dictionary<int, string> names)
    {
        // Elf64_Verdef (20 bytes) chained by vd_next, each with its name in an Elf64_Verdaux (8 bytes).
        for (long at = 0; ;)
        {
            if (at + 20 > verdef.Length)
                throw new InvalidDataException($"'{path}': the version definitions are truncated.");
            var entry = verdef.AsSpan((int)at);
            long aux = at + BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            if (aux + 8 > verdef.Length)
                throw new InvalidDataException($"'{path}': the version definitions are truncated.");
            uint nameOffset = BinaryPrimitives.ReadUInt32LittleEndian(verdef.AsSpan((int)aux));
            int length = nameOffset < strings.Length ? strings.AsSpan((int)nameOffset).IndexOf((byte)0) : -1;
            if (length < 0)
                throw new InvalidDataException($"'{path}': a version name lies outside its string table.");

            // The base definition names the file itself, which no symbol is versioned as.
            if ((BinaryPrimitives.ReadUInt16LittleEndian(entry[2..]) & VER_FLG_BASE) == 0)
                names[BinaryPrimitives.ReadUInt16LittleEndian(entry[4..])] = Encoding.UTF8.GetString(strings, (int)nameOffset, length);

            uint next = BinaryPrimitives.ReadUInt32LittleEndian(entry[16..]);
            if (next == 0)
                return;
            at += next;
        }
    }

    private static (string Name, string? Version) SplitVersion(string symbol)
    {
        int at = symbol.IndexOf('@');
        if (at < 0)
            return (symbol, null);
        int start = at + 1 < symbol.Length && symbol[at + 1] == '@' ? at + 2 : at + 1;
        return (symbol[..at], symbol[start..]);
    }

    /// <summary>Whether the string at the start of <paramref name="names"/> is <paramref name="wanted"/>,
    /// with or without a version suffix.</summary>
    private static bool NameIs(ReadOnlySpan<byte> names, ReadOnlySpan<byte> wanted)
        => names.StartsWith(wanted) && names.Length > wanted.Length && names[wanted.Length] is 0 or (byte)'@'
            && names[wanted.Length..].Contains((byte)0);

    /// <summary>The header of the section a symbol says it is in, which the file must have.</summary>
    private static ReadOnlySpan<byte> SectionOf(byte[] sections, ushort index, string symbol, string path)
        => index < sections.Length / SectionHeaderSize
            ? Section(sections, index)
            : throw new InvalidDataException(
                $"'{path}': symbol '{symbol}' is in section {index}, and the file has {sections.Length / SectionHeaderSize} sections.");

    internal static ReadOnlySpan<byte> Section(byte[] sections, int index)
        => index >= 0 && index < sections.Length / SectionHeaderSize
            ? sections.AsSpan(index * SectionHeaderSize, SectionHeaderSize)
            : throw new InvalidDataException($"The ELF file has no section {index}: it has {sections.Length / SectionHeaderSize}.");

    internal static SafeFileHandle OpenRead(string path)
    {
        try
        {
            return File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ArgumentException($"There is no file '{path}' to probe.", nameof(path), e);
        }
    }

    internal static void ReadExactly(SafeFileHandle file, Span<byte> buffer, long offset, string path)
    {
        if (offset < 0)
            throw new InvalidDataException($"'{path}' is damaged: one of its ELF tables is at an offset no file has.");
        int total = 0;
        while (total < buffer.Length)
        {
            int read = RandomAccess.Read(file, buffer[total..], offset + total);
            if (read == 0)
                throw new InvalidDataException($"'{path}' is truncated: it ends inside its ELF headers or tables.");
            total += read;
        }
    }
}
