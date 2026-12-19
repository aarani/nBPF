using Nbpf.Core.Native;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The uprobe symbol resolver, on files that exist everywhere: the checked-in BPF fixture
/// (an ELF with a full symbol table) for the arithmetic, cross-checked against Nbpf.Elf's
/// own reading of it, and non-ELF or missing files for the errors. The live resolution
/// against libc is exercised by <see cref="UprobeAttachTests"/>.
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
}
