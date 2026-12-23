using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The probed binary is somebody else's file: what its ELF tables say of sizes and indices is checked against the file before it is used. Each
/// file here is written by hand with one thing wrong, and must be refused as damaged (<see cref="InvalidDataException"/>) without the reader
/// allocating what the file claims or indexing past what it has.
/// </summary>
public class CraftedElfTests
{
    private const uint SHT_SYMTAB = 2, SHT_STRTAB = 3, SHT_NOTE = 7;
    private const ulong CodeOffset = 0x1000, CodeAddress = 0x401000;

    /// <summary>A section of a crafted file; <paramref name="ClaimedSize"/> is what its header says where that is not its data's length.</summary>
    private sealed record Section(string Name, uint Type, byte[] Data, uint Link = 0, ulong? ClaimedSize = null, ulong Address = 0, ulong? Offset = null);

    [Fact]
    public void A_well_formed_crafted_file_is_read()
    {
        using var file = Write(Text(), Strings("f"), Symbols(Symbol(nameOffset: 1, section: 1, value: CodeAddress + 0x10)));

        Assert.Equal(CodeOffset + 0x10, ElfSymbols.FileOffsetOf(file.Path, "f"));
        var found = Assert.Single(ElfSymbols.Functions(file.Path, _ => true));
        Assert.Equal("f", found.Name);
        Assert.Equal(CodeOffset + 0x10, found.FileOffset);
    }

    [Fact]
    public void A_symbol_in_a_section_the_file_has_not_is_refused()
    {
        using var file = Write(Text(), Strings("f"), Symbols(Symbol(nameOffset: 1, section: 40, value: CodeAddress)));

        var byName = Assert.Throws<InvalidDataException>(() => ElfSymbols.FileOffsetOf(file.Path, "f"));
        Assert.Contains("section 40", byName.Message);
        var byPattern = Assert.Throws<InvalidDataException>(() => ElfSymbols.Functions(file.Path, _ => true));
        Assert.Contains("section 40", byPattern.Message);
    }

    [Theory]
    [InlineData(1UL << 40)]        // a terabyte
    [InlineData(ulong.MaxValue)]   // negative as a signed number
    [InlineData(0x7FFF_FFFFUL)]    // just what an array could still be
    public void A_symbol_table_larger_than_the_file_is_refused_before_it_is_read(ulong claimed)
    {
        using var file = Write(Text(), Strings("f"), Symbols(Symbol(nameOffset: 1, section: 1, value: CodeAddress)) with { ClaimedSize = claimed });

        Assert.Contains("the file has", Assert.Throws<InvalidDataException>(() => ElfSymbols.FileOffsetOf(file.Path, "f")).Message);
        Assert.Contains("the file has", Assert.Throws<InvalidDataException>(() => ElfSymbols.Functions(file.Path, _ => true)).Message);
    }

    [Fact]
    public void A_string_table_past_the_end_of_the_file_is_refused()
    {
        using var file = Write(
            Text(), Strings("f") with { Offset = 1UL << 62 }, Symbols(Symbol(nameOffset: 1, section: 1, value: CodeAddress)));

        Assert.Throws<InvalidDataException>(() => ElfSymbols.FileOffsetOf(file.Path, "f"));
        Assert.Throws<InvalidDataException>(() => ElfSymbols.Functions(file.Path, _ => true));
    }

    [Theory]
    [InlineData(1UL << 40)]
    [InlineData(ulong.MaxValue)]
    public void Notes_larger_than_the_file_are_refused_before_they_are_read(ulong claimed)
    {
        using var file = Write(new Section(".note.stapsdt", SHT_NOTE, Note(8, 0)) { ClaimedSize = claimed });

        var refused = Assert.Throws<InvalidDataException>(() => UsdtNotes.Read(file.Path, "nbpf", "probe"));
        Assert.Contains("the file has", refused.Message);
    }

    [Theory]
    [InlineData(0x7FFF_FFFDu, 0u)]   // rounded up to a multiple of four, this is no int any more
    [InlineData(0xFFFF_FFFFu, 0u)]
    [InlineData(8u, 0xFFFF_FFFDu)]
    [InlineData(8u, 0x7FFF_FFFFu)]
    [InlineData(0xFFFF_FFF8u, 0xFFFF_FFF8u)]
    public void A_note_whose_sizes_run_past_the_section_is_refused(uint nameSize, uint descriptionSize)
    {
        using var file = Write(new Section(".note.stapsdt", SHT_NOTE, Note(nameSize, descriptionSize)));

        var refused = Assert.Throws<InvalidDataException>(() => UsdtNotes.Read(file.Path, "nbpf", "probe"));
        Assert.Contains("runs past its section", refused.Message);
    }

    [Fact]
    public void Notes_that_fit_but_are_not_the_probe_are_only_not_found()
    {
        // The control for the notes above: the same file with honest sizes gets as far as looking for the probe.
        using var file = Write(new Section(".note.stapsdt", SHT_NOTE, Note(8, 0)));

        Assert.Throws<ArgumentException>(() => UsdtNotes.Read(file.Path, "nbpf", "probe"));
    }

    // ---- The files -------------------------------------------------------------------------

    private static Section Text() => new(".text", 1, new byte[64], Address: CodeAddress, Offset: CodeOffset);

    private static Section Strings(params string[] names) =>
        new(".strtab", SHT_STRTAB, Encoding.ASCII.GetBytes("\0" + string.Join('\0', names) + "\0"));

    /// <summary>A symbol table of the null symbol and <paramref name="symbols"/>, whose names are in the section before it (the second).</summary>
    private static Section Symbols(params byte[][] symbols) => new(".symtab", SHT_SYMTAB, [.. new byte[24], .. symbols.SelectMany(s => s)], Link: 2);

    /// <summary>An Elf64_Sym of a global function.</summary>
    private static byte[] Symbol(uint nameOffset, ushort section, ulong value)
    {
        var symbol = new byte[24];
        BinaryPrimitives.WriteUInt32LittleEndian(symbol, nameOffset);
        symbol[4] = 0x12; // STB_GLOBAL, STT_FUNC
        BinaryPrimitives.WriteUInt16LittleEndian(symbol.AsSpan(6), section);
        BinaryPrimitives.WriteUInt64LittleEndian(symbol.AsSpan(8), value);
        return symbol;
    }

    /// <summary>The head of a stapsdt note that says its name and description are this long, whatever follows it.</summary>
    private static byte[] Note(uint nameSize, uint descriptionSize)
    {
        var note = new byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(note, nameSize);
        BinaryPrimitives.WriteUInt32LittleEndian(note.AsSpan(4), descriptionSize);
        BinaryPrimitives.WriteUInt32LittleEndian(note.AsSpan(8), 3); // NT_STAPSDT
        Encoding.ASCII.GetBytes("stapsdt").CopyTo(note.AsSpan(12));
        return note;
    }

    /// <summary>
    /// Writes a little-endian 64-bit shared object of <paramref name="sections"/>, which get the indices 1 and up, followed by the section names
    /// and the section headers. There are no program headers.
    /// </summary>
    private static TemporaryFile Write(params Section[] sections)
    {
        var names = new MemoryStream();
        names.WriteByte(0);
        var nameOffsets = new List<uint>();
        foreach (var name in sections.Select(s => s.Name).Append(".shstrtab"))
        {
            nameOffsets.Add((uint)names.Length);
            names.Write(Encoding.ASCII.GetBytes(name + "\0"));
        }

        var all = sections.Append(new Section(".shstrtab", SHT_STRTAB, names.ToArray())).ToArray();
        var image = new MemoryStream();
        image.Write(new byte[64]);
        var headers = new MemoryStream();
        headers.Write(new byte[64]); // the null section
        for (var i = 0; i < all.Length; i++)
        {
            var section = all[i];
            var offset = section.Offset ?? (ulong)image.Length;
            if (section.Offset is null)
                image.Write(section.Data);

            var header = new byte[64];
            BinaryPrimitives.WriteUInt32LittleEndian(header, nameOffsets[i]);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), section.Type);
            BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(16), section.Address);
            BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(24), offset);
            BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(32), section.ClaimedSize ?? (ulong)section.Data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), section.Link);
            headers.Write(header);
        }

        var sectionTable = (ulong)image.Length;
        image.Write(headers.ToArray());
        var bytes = image.ToArray();
        new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F', 2, 1, 1 }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x10), 3);     // ET_DYN
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x12), 62);    // EM_X86_64
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(0x28), sectionTable);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x3A), 64);    // e_shentsize
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x3C), (ushort)(all.Length + 1));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x3E), (ushort)all.Length);
        return new TemporaryFile(bytes);
    }

    private sealed class TemporaryFile : IDisposable
    {
        internal string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"nbpf-crafted-{Guid.NewGuid():N}.so");

        internal TemporaryFile(byte[] bytes) => File.WriteAllBytes(Path, bytes);

        public void Dispose() => File.Delete(Path);
    }
}
