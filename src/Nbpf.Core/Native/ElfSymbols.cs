using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Nbpf.Core.Native;

/// <summary>
/// Finds a function in an ELF binary (an executable or shared library such as libc) and
/// turns it into the file offset a uprobe is placed at, as libbpf does:
/// <c>st_value − sh_addr + sh_offset</c> of the section the symbol is in. Only the
/// section headers, the symbol table and its string table are read, so large binaries
/// cost little. Nbpf.Elf isn't used: it reads BPF objects only, by design.
/// </summary>
internal static class ElfSymbols
{
    private const int SectionHeaderSize = 64, SymbolSize = 24;
    private const uint SHT_SYMTAB = 2, SHT_DYNSYM = 11;
    private const byte STT_FUNC = 2, STT_GNU_IFUNC = 10;
    private const ushort SHN_UNDEF = 0, SHN_LORESERVE = 0xFF00;

    /// <summary>The file offset of function <paramref name="function"/> in <paramref name="path"/>.</summary>
    internal static ulong FileOffsetOf(string path, string function)
    {
        using var file = OpenRead(path);

        Span<byte> header = stackalloc byte[64];
        ReadExactly(file, header, 0, path);
        ReadOnlySpan<byte> magic = [0x7F, (byte)'E', (byte)'L', (byte)'F'];
        if (!header[..4].SequenceEqual(magic))
            throw new ArgumentException($"'{path}' is not an ELF file.", nameof(path));
        if (header[4] != 2 || header[5] != 1)
            throw new NotSupportedException(
                $"'{path}' is not a little-endian 64-bit ELF file; only those can be probed here.");

        long sectionTable = (long)BinaryPrimitives.ReadUInt64LittleEndian(header[0x28..]);
        int sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(header[0x3C..]);
        if (sectionTable == 0 || sectionCount == 0)
            throw new ArgumentException($"'{path}' has no section headers, so it has no symbols to find.", nameof(path));

        var sections = new byte[sectionCount * SectionHeaderSize];
        ReadExactly(file, sections, sectionTable, path);

        // The full symbol table (locals included) when the binary isn't stripped; the
        // dynamic one, which a stripped shared library like libc still has, otherwise.
        bool sawSymbols = false;
        foreach (uint wanted in new[] { SHT_SYMTAB, SHT_DYNSYM })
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
                if (FindFunction(file, path, sections, sh, Section(sections, (int)link), function) is { } offset)
                    return offset;
            }
        }

        throw new ArgumentException(sawSymbols
            ? $"'{path}' has no function named '{function}' in its symbol tables."
            : $"'{path}' has no symbol table (it is stripped), so '{function}' can't be found by name; " +
              "probe it by file offset instead.", nameof(function));
    }

    private static ulong? FindFunction(
        SafeFileHandle file, string path, byte[] sections, ReadOnlySpan<byte> symtab, ReadOnlySpan<byte> strtab,
        string function)
    {
        var symbols = new byte[(long)BinaryPrimitives.ReadUInt64LittleEndian(symtab[32..])];
        ReadExactly(file, symbols, (long)BinaryPrimitives.ReadUInt64LittleEndian(symtab[24..]), path);
        var names = new byte[(long)BinaryPrimitives.ReadUInt64LittleEndian(strtab[32..])];
        ReadExactly(file, names, (long)BinaryPrimitives.ReadUInt64LittleEndian(strtab[24..]), path);

        byte[] wanted = Encoding.UTF8.GetBytes(function);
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
            if (type == STT_GNU_IFUNC)
                throw new NotSupportedException(
                    $"'{function}' in '{path}' is an IFUNC: the symbol is the resolver that picks an " +
                    "implementation at load time, not the code that runs. Probe the implementation instead.");
            if (type != STT_FUNC)
                continue;

            var section = Section(sections, sectionIndex);
            ulong address = BinaryPrimitives.ReadUInt64LittleEndian(section[16..]);
            ulong offset = BinaryPrimitives.ReadUInt64LittleEndian(section[24..]);
            return value - address + offset;
        }
        return null;
    }

    private static bool NameIs(ReadOnlySpan<byte> names, ReadOnlySpan<byte> wanted)
        => names.StartsWith(wanted) && names.Length > wanted.Length && names[wanted.Length] == 0;

    private static ReadOnlySpan<byte> Section(byte[] sections, int index)
        => sections.AsSpan(index * SectionHeaderSize, SectionHeaderSize);

    private static SafeFileHandle OpenRead(string path)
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

    private static void ReadExactly(SafeFileHandle file, Span<byte> buffer, long offset, string path)
    {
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
