using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>One place in a binary where a USDT probe is: a probe has one for every place its macro was compiled into (inlined functions).</summary>
/// <param name="Address">The probe's virtual address, as the binary is linked.</param>
/// <param name="FileOffset">The same place as an offset in the file, where the uprobe goes.</param>
/// <param name="SemaphoreOffset">The file offset of the probe's semaphore, a counter of who listens that the program checks before the probe; 0 if it has none.</param>
/// <param name="Arguments">Where each argument is when the probe is hit, as the assembler wrote it (<c>-4@%eax 8@-16(%rbp)</c>).</param>
internal sealed record UsdtLocation(ulong Address, ulong FileOffset, ulong SemaphoreOffset, string Arguments);

/// <summary>What a binary says about one USDT probe.</summary>
/// <param name="IsFixedAddress">True for an executable linked at a fixed address (ET_EXEC): its virtual addresses are those of every process.</param>
/// <param name="Machine">The ELF machine, which says how <see cref="UsdtLocation.Arguments"/> reads.</param>
/// <param name="Locations">Where the probe is.</param>
internal sealed record UsdtProbe(bool IsFixedAddress, ushort Machine, IReadOnlyList<UsdtLocation> Locations);

/// <summary>
/// The <c>.note.stapsdt</c> notes of a binary, which <c>sys/sdt.h</c>'s <c>DTRACE_PROBE</c> macros leave: for each probe site its provider, name,
/// address, semaphore and arguments. Read as libbpf's <c>usdt.c</c> reads them.
/// </summary>
internal static class UsdtNotes
{
    private const ushort ET_EXEC = 2, ET_DYN = 3;
    private const uint PT_LOAD = 1, PF_X = 1, SHT_NOTE = 7, NoteType = 3;
    private const int ProgramHeaderSize = 56;

    private readonly record struct Segment(ulong Offset, ulong Address, ulong Size, bool Executable);

    /// <summary>Where <paramref name="provider"/>:<paramref name="name"/> is in <paramref name="path"/>.</summary>
    /// <exception cref="ArgumentException">The binary has no such probe.</exception>
    internal static UsdtProbe Read(string path, string provider, string name)
    {
        using var file = ElfSymbols.OpenRead(path);
        var sections = ElfSymbols.ReadSections(file, path, out var type);
        if (type is not (ET_EXEC or ET_DYN))
            throw new ArgumentException($"'{path}' is neither an executable nor a shared library.", nameof(path));

        Span<byte> header = stackalloc byte[64];
        ElfSymbols.ReadExactly(file, header, 0, path);
        ushort machine = BinaryPrimitives.ReadUInt16LittleEndian(header[0x12..]);
        ulong segmentTable = BinaryPrimitives.ReadUInt64LittleEndian(header[0x20..]);
        int segmentCount = BinaryPrimitives.ReadUInt16LittleEndian(header[0x38..]);
        int namesIndex = BinaryPrimitives.ReadUInt16LittleEndian(header[0x3E..]);
        int sectionCount = sections.Length / ElfSymbols.SectionHeaderSize;
        if (namesIndex >= sectionCount)
            throw new InvalidDataException($"'{path}' has no section names.");
        var sectionNames = ElfSymbols.ReadSection(file, path, ElfSymbols.Section(sections, namesIndex));

        byte[]? notes = null;
        ulong baseSection = 0;
        for (var i = 0; i < sectionCount; i++)
        {
            var section = ElfSymbols.Section(sections, i);
            var sectionName = Text(sectionNames, (int)BinaryPrimitives.ReadUInt32LittleEndian(section));
            if (sectionName == ".note.stapsdt" && BinaryPrimitives.ReadUInt32LittleEndian(section[4..]) == SHT_NOTE)
                notes = ElfSymbols.ReadSection(file, path, section);
            else if (sectionName == ".stapsdt.base")
                baseSection = BinaryPrimitives.ReadUInt64LittleEndian(section[16..]);
        }

        if (notes is null)
            throw new ArgumentException($"'{path}' has no USDT probes (no .note.stapsdt section).", nameof(path));

        var table = ElfSymbols.ReadRange(file, path, segmentTable, (ulong)segmentCount * ProgramHeaderSize, "its program headers");
        var segments = new List<Segment>();
        for (var i = 0; i < segmentCount; i++)
        {
            var entry = table.AsSpan(i * ProgramHeaderSize, ProgramHeaderSize);
            if (BinaryPrimitives.ReadUInt32LittleEndian(entry) == PT_LOAD)
                segments.Add(new Segment(
                    BinaryPrimitives.ReadUInt64LittleEndian(entry[8..]), BinaryPrimitives.ReadUInt64LittleEndian(entry[16..]),
                    BinaryPrimitives.ReadUInt64LittleEndian(entry[40..]), (BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]) & PF_X) != 0));
        }

        var locations = new List<UsdtLocation>();
        var others = new SortedSet<string>(StringComparer.Ordinal);
        // The sizes are the file's own, up to four gigabytes each: the sums are 64-bit, so that none wraps round to pass for a small one.
        for (long at = 0; at + 12 <= notes.Length;)
        {
            long nameSize = BinaryPrimitives.ReadUInt32LittleEndian(notes.AsSpan((int)at));
            long descriptionSize = BinaryPrimitives.ReadUInt32LittleEndian(notes.AsSpan((int)at + 4));
            var noteType = BinaryPrimitives.ReadUInt32LittleEndian(notes.AsSpan((int)at + 8));
            long owner = at + 12;
            long description = owner + Align4(nameSize);
            if (description + descriptionSize > notes.Length)
                throw new InvalidDataException($"'{path}': a .note.stapsdt note runs past its section.");
            at = description + Align4(descriptionSize);
            if (noteType != NoteType || Text(notes, (int)owner) != "stapsdt" || descriptionSize < 24)
                continue;

            // Three addresses, then the provider, the name and the arguments, each ending in a NUL.
            var body = notes.AsSpan((int)description, (int)descriptionSize);
            var address = BinaryPrimitives.ReadUInt64LittleEndian(body);
            var linkedBase = BinaryPrimitives.ReadUInt64LittleEndian(body[8..]);
            var semaphore = BinaryPrimitives.ReadUInt64LittleEndian(body[16..]);
            var strings = Encoding.UTF8.GetString(body[24..]).Split('\0');
            if (strings.Length < 3)
                throw new InvalidDataException($"'{path}': a .note.stapsdt note is cut short.");
            if (strings[0] != provider || strings[1] != name)
            {
                others.Add($"{strings[0]}:{strings[1]}");
                continue;
            }

            // Prelink moves a library after it is built; where .stapsdt.base has got to says how far.
            if (baseSection != 0 && linkedBase != 0)
            {
                address += baseSection - linkedBase;
                if (semaphore != 0)
                    semaphore += baseSection - linkedBase;
            }

            var code = Find(segments, address, executable: true)
                ?? throw new InvalidDataException($"'{path}': USDT {provider}:{name} is at 0x{address:x}, which is in no executable segment.");
            ulong semaphoreOffset = 0;
            if (semaphore != 0)
            {
                var data = Find(segments, semaphore, executable: false)
                    ?? throw new InvalidDataException($"'{path}': the semaphore of USDT {provider}:{name}, at 0x{semaphore:x}, is in no data segment.");
                semaphoreOffset = semaphore - data.Address + data.Offset;
            }

            locations.Add(new UsdtLocation(address, address - code.Address + code.Offset, semaphoreOffset, strings[2]));
        }

        if (locations.Count == 0)
        {
            var have = string.Join(", ", others.Take(10)) + (others.Count > 10 ? ", ..." : "");
            throw new ArgumentException($"'{path}' has no USDT probe {provider}:{name}; it has {(have.Length == 0 ? "none" : have)}.", nameof(name));
        }

        return new UsdtProbe(type == ET_EXEC, machine, locations);
    }

    private static Segment? Find(List<Segment> segments, ulong address, bool executable)
    {
        foreach (var segment in segments)
        {
            if (address >= segment.Address && address - segment.Address < segment.Size && segment.Executable == executable)
                return segment;
        }

        return null;
    }

    private static long Align4(long size) => (size + 3) & ~3L;

    private static string Text(byte[] bytes, int offset)
    {
        if (offset < 0 || offset >= bytes.Length)
            return "";
        var rest = bytes.AsSpan(offset);
        var end = rest.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? rest : rest[..end]);
    }
}
