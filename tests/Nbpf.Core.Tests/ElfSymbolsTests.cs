using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.Native;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The uprobe symbol resolver, on files that exist everywhere: the checked-in BPF fixture
/// (an ELF with a full symbol table) for the arithmetic, cross-checked against Nbpf.Elf's
/// own reading of it, hand-built files for the choice between symbols of one name, and
/// non-ELF or missing files for the errors. The live resolution against libc is exercised
/// by <see cref="UprobeAttachTests"/>.
/// </summary>
public class ElfSymbolsTests
{
    private static string FixturePath => Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.bpf.o");

    [Theory]
    [InlineData("handle_exec")]
    [InlineData("handle_open")]
    [InlineData("bump")] // a local (static) function: only in .symtab, not .dynsym
    public void Function_resolves_to_its_section_offset_plus_value(string function)
    {
        // A relocatable object's sections all have address 0, so the file offset is the
        // section's offset in the file plus the symbol's offset in the section.
        var symbol = ObjectFixture.Elf.Symbols.First(s => s.Name == function && s.Type == ElfSymbolType.Func);
        var section = ObjectFixture.Elf.Sections[symbol.SectionIndex];

        Assert.Equal(section.Offset + symbol.Value, ElfSymbols.FileOffsetOf(FixturePath, function));
    }

    [Fact]
    public void Missing_function_is_refused_with_its_name()
    {
        var ex = Assert.Throws<ArgumentException>(() => ElfSymbols.FileOffsetOf(FixturePath, "nbpf_no_such_function"));
        Assert.Contains("nbpf_no_such_function", ex.Message);
    }

    [Fact]
    public void A_symbol_that_is_not_a_function_is_not_matched()
    {
        // `counts` is a map: an object symbol in .maps, not code.
        Assert.Throws<ArgumentException>(() => ElfSymbols.FileOffsetOf(FixturePath, "counts"));
    }

    [Fact]
    public void Non_elf_file_is_refused()
    {
        string text = Path.GetTempFileName();
        try
        {
            File.WriteAllText(text, "not an ELF file, long enough to fill the 64-byte header read......");

            var ex = Assert.Throws<ArgumentException>(() => ElfSymbols.FileOffsetOf(text, "main"));
            Assert.Contains("not an ELF file", ex.Message);
        }
        finally
        {
            File.Delete(text);
        }
    }

    [Fact]
    public void Missing_file_is_refused()
    {
        var ex = Assert.Throws<ArgumentException>(() => ElfSymbols.FileOffsetOf("/nbpf/no/such/binary", "main"));
        Assert.Contains("/nbpf/no/such/binary", ex.Message);
    }

    private const byte Local = 0, Global = 1, Weak = 2, Func = 2, Ifunc = 10;

    // Version indexes: 1 is unversioned, 2 is V1, 3 is V2; 0x8000 hides one from new links.
    private const ushort Unversioned = 1, CompatV1 = 0x8002, DefaultV2 = 3;

    [Fact]
    public void Default_version_wins_over_a_compat_one_listed_first()
    {
        // The default is weak, as many of glibc's are: the version decides before the binding.
        var elf = BuildElf(dynamic: [new("f", 0x10, Global, Version: CompatV1), new("f", 0x20, Weak, Version: DefaultV2)]);

        Assert.Equal(FileOffset(0x20), Resolve(elf, "f"));
    }

    [Theory]
    [InlineData("f@V1", 0x10UL)]
    [InlineData("f@@V1", 0x10UL)]
    [InlineData("f@V2", 0x20UL)]
    [InlineData("f@@V2", 0x20UL)]
    public void A_named_version_is_selected(string function, ulong value)
    {
        var elf = BuildElf(dynamic: [new("f", 0x10, Global, Version: CompatV1), new("f", 0x20, Global, Version: DefaultV2)]);

        Assert.Equal(FileOffset(value), Resolve(elf, function));
    }

    [Theory]
    [InlineData("f@V3")]
    [InlineData("f@")]
    public void A_version_the_file_does_not_have_is_refused(string function)
    {
        var elf = BuildElf(dynamic: [new("f", 0x20, Global, Version: DefaultV2)]);

        var ex = Assert.Throws<ArgumentException>(() => Resolve(elf, function));
        Assert.Contains($"no function named '{function}'", ex.Message);
    }

    [Theory]
    [InlineData(Global)]
    [InlineData(Weak)]
    public void Exported_binding_wins_over_a_local_listed_first(byte binding)
    {
        var elf = BuildElf(full: [new("f", 0x10, Local), new("f", 0x20, binding)]);

        Assert.Equal(FileOffset(0x20), Resolve(elf, "f"));
    }

    [Fact]
    public void Global_wins_over_a_weak_listed_first()
    {
        var elf = BuildElf(full: [new("f", 0x10, Weak), new("f", 0x20, Global)]);

        Assert.Equal(FileOffset(0x20), Resolve(elf, "f"));
    }

    [Fact]
    public void Versions_spelled_in_symtab_names_are_read()
    {
        var elf = BuildElf(full: [new("f@V1", 0x10, Global), new("f@@V2", 0x20, Global)]);

        Assert.Equal(FileOffset(0x20), Resolve(elf, "f"));
        Assert.Equal(FileOffset(0x10), Resolve(elf, "f@V1"));
    }

    [Fact]
    public void Exported_symbol_wins_over_a_local_one_in_the_full_table()
    {
        var elf = BuildElf(
            dynamic: [new("f", 0x20, Global, Version: DefaultV2)],
            full: [new("f", 0x10, Local), new("f", 0x20, Global), new("g", 0x30, Local)]);

        Assert.Equal(FileOffset(0x20), Resolve(elf, "f"));
        Assert.Equal(FileOffset(0x30), Resolve(elf, "g")); // not exported
    }

    [Theory]
    [InlineData(Local)]
    [InlineData(Global)]
    [InlineData(Weak)]
    public void Equally_good_symbols_at_different_addresses_are_refused(byte binding)
    {
        var elf = BuildElf(full: [new("f", 0x10, binding), new("f", 0x20, binding)]);

        var ex = Assert.Throws<ArgumentException>(() => Resolve(elf, "f"));
        Assert.Contains("ambiguous", ex.Message);
        Assert.Contains($"0x{FileOffset(0x10):x}", ex.Message);
        Assert.Contains($"0x{FileOffset(0x20):x}", ex.Message);
    }

    [Fact]
    public void Two_compat_versions_and_no_default_are_refused_by_name()
    {
        var elf = BuildElf(dynamic: [new("f", 0x10, Global, Version: CompatV1), new("f", 0x20, Global, Version: 0x8003)]);

        var ex = Assert.Throws<ArgumentException>(() => Resolve(elf, "f"));
        Assert.Contains("f@V1", ex.Message);
        Assert.Contains("f@V2", ex.Message);
    }

    [Fact]
    public void Aliases_at_one_address_are_not_ambiguous()
    {
        var elf = BuildElf(full: [new("f", 0x10, Global), new("f", 0x10, Global)]);

        Assert.Equal(FileOffset(0x10), Resolve(elf, "f"));
    }

    [Fact]
    public void A_default_version_that_is_an_ifunc_is_refused_but_the_compat_function_can_be_named()
    {
        var elf = BuildElf(dynamic:
            [new("f", 0x10, Global, Version: CompatV1), new("f", 0x20, Global, Ifunc, DefaultV2)]);

        Assert.Throws<NotSupportedException>(() => Resolve(elf, "f"));
        Assert.Equal(FileOffset(0x10), Resolve(elf, "f@V1"));
    }

    [Theory]
    [InlineData(".gnu.version", 2UL)]
    [InlineData(".gnu.version", 1UL << 40)]
    [InlineData(".gnu.version_d", 10UL)] // inside the first definition
    [InlineData(".gnu.version_d", 24UL)] // before its name
    [InlineData(".gnu.version_d", 40UL)] // inside the chain
    [InlineData(".gnu.version_d", 1UL << 40)]
    public void Truncated_version_sections_are_refused(string section, ulong size)
    {
        var elf = BuildElf(dynamic: [new("f", 0x20, Global, Version: DefaultV2)]);
        int index = section == ".gnu.version" ? 4 : 5;
        long sectionTable = (long)BinaryPrimitives.ReadUInt64LittleEndian(elf.AsSpan(0x28));
        BinaryPrimitives.WriteUInt64LittleEndian(elf.AsSpan((int)sectionTable + index * 64 + 32), size);

        Assert.Throws<InvalidDataException>(() => Resolve(elf, "f"));
    }

    [Fact]
    public void System_libc_resolves_to_the_default_version()
    {
        // sched_setaffinity has a compat version at another address on x86-64 glibc, listed first.
        const string libc = "/lib/x86_64-linux-gnu/libc.so.6";
        if (!File.Exists(libc))
            return;

        ulong bare;
        try
        {
            bare = ElfSymbols.FileOffsetOf(libc, "sched_setaffinity");
        }
        catch (ArgumentException)
        {
            return;
        }
        ulong compat;
        try
        {
            compat = ElfSymbols.FileOffsetOf(libc, "sched_setaffinity@GLIBC_2.3.3");
        }
        catch (ArgumentException)
        {
            return; // a glibc without the old version
        }

        Assert.NotEqual(compat, bare);
        Assert.Equal(ElfSymbols.FileOffsetOf(libc, "sched_setaffinity@@GLIBC_2.3.4"), bare);
    }

    private sealed record Symbol(string Name, ulong Value, byte Binding, byte Type = Func, ushort Version = Unversioned);

    // .text is at address 0x1000 and file offset 0x40.
    private static ulong FileOffset(ulong value) => value + 0x40;

    private static ulong Resolve(byte[] elf, string function)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, elf);
            return ElfSymbols.FileOffsetOf(path, function);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A shared library's headers and symbol tables: .text (1), .dynsym (2), .dynstr (3),
    /// .gnu.version (4), .gnu.version_d (5), .symtab (6), .strtab (7). Symbol values are offsets into .text.</summary>
    private static byte[] BuildElf(Symbol[]? dynamic = null, Symbol[]? full = null)
    {
        var (dynsym, dynstr) = Table(dynamic ?? [], "lib.so\0V1\0V2\0");
        var (symtab, strtab) = Table(full ?? [], "");
        var versym = new byte[dynsym.Length / 24 * 2];
        for (int i = 0; i < (dynamic?.Length ?? 0); i++)
            BinaryPrimitives.WriteUInt16LittleEndian(versym.AsSpan((i + 1) * 2), dynamic![i].Version);

        var verdef = new byte[3 * 28];
        uint[] names = [1, 8, 11]; // the base definition (the file's name), V1, V2
        for (int i = 0; i < names.Length; i++)
        {
            var d = verdef.AsSpan(i * 28);
            BinaryPrimitives.WriteUInt16LittleEndian(d, 1); // vd_version
            BinaryPrimitives.WriteUInt16LittleEndian(d[2..], (ushort)(i == 0 ? 1 : 0)); // VER_FLG_BASE
            BinaryPrimitives.WriteUInt16LittleEndian(d[4..], (ushort)(i + 1)); // vd_ndx
            BinaryPrimitives.WriteUInt32LittleEndian(d[12..], 20); // vd_aux
            BinaryPrimitives.WriteUInt32LittleEndian(d[16..], i < names.Length - 1 ? 28u : 0); // vd_next
            BinaryPrimitives.WriteUInt32LittleEndian(d[20..], names[i]);
        }

        (uint Type, uint Link, byte[] Data)[] sections =
        [
            (0, 0, []), (1, 0, []), (11, 3, dynsym), (3, 0, dynstr),
            (0x6FFFFFFF, 2, versym), (0x6FFFFFFD, 3, verdef), (2, 7, symtab), (3, 0, strtab),
        ];

        var file = new MemoryStream();
        file.Write(new byte[64]);
        var headers = new byte[sections.Length * 64];
        for (int i = 0; i < sections.Length; i++)
        {
            var h = headers.AsSpan(i * 64);
            BinaryPrimitives.WriteUInt32LittleEndian(h[4..], sections[i].Type);
            BinaryPrimitives.WriteUInt64LittleEndian(h[16..], i == 1 ? 0x1000UL : 0);
            BinaryPrimitives.WriteUInt64LittleEndian(h[24..], i == 1 ? 0x40UL : (ulong)file.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(h[32..], (ulong)sections[i].Data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(h[40..], sections[i].Link);
            file.Write(sections[i].Data);
        }
        long sectionTable = file.Length;
        file.Write(headers);

        var elf = file.ToArray();
        "\u007fELF"u8.CopyTo(elf);
        (elf[4], elf[5]) = (2, 1); // 64-bit, little-endian
        BinaryPrimitives.WriteUInt64LittleEndian(elf.AsSpan(0x28), (ulong)sectionTable);
        BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(0x3C), (ushort)sections.Length);
        return elf;
    }

    private static (byte[] Symbols, byte[] Strings) Table(Symbol[] symbols, string strings)
    {
        var table = new byte[(symbols.Length + 1) * 24]; // entry 0 is the null symbol
        var names = new StringBuilder("\0" + strings);
        for (int i = 0; i < symbols.Length; i++)
        {
            var s = table.AsSpan((i + 1) * 24);
            BinaryPrimitives.WriteUInt32LittleEndian(s, (uint)names.Length);
            names.Append(symbols[i].Name).Append('\0');
            s[4] = (byte)(symbols[i].Binding << 4 | symbols[i].Type);
            BinaryPrimitives.WriteUInt16LittleEndian(s[6..], 1); // in .text
            BinaryPrimitives.WriteUInt64LittleEndian(s[8..], 0x1000 + symbols[i].Value);
        }
        return (table, Encoding.UTF8.GetBytes(names.ToString()));
    }
}
