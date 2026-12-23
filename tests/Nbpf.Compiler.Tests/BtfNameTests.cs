using Nbpf.Compiler.Object;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The names the compiler writes in BTF are ones a kernel takes: C identifiers, of no more than the oldest kernel's length.</summary>
public class BtfNameTests
{
    [Theory]
    [InlineData("handle_exec", "handle_exec")]
    [InlineData("Subprograms_<Entry>g__Again|1_0", "Subprograms__Entry_g__Again_1_0")]
    [InlineData("<Value>k__BackingField", "_Value_k__BackingField")]
    [InlineData("2nd", "_nd")]
    [InlineData("né", "n_")]
    public void A_name_is_made_an_identifier(string written, string expected) => Assert.Equal(expected, BtfBuilder.Identifier(written));

    [Fact]
    public void A_name_is_cut_to_what_an_old_kernel_reads() => Assert.Equal(127, BtfBuilder.Identifier(new string('a', 300)).Length);

    [Fact]
    public void A_local_functions_symbol_is_an_identifier()
    {
        var symbols = ElfReader.Read(ObjectWriterTests.WriteObject("Subprograms")).Symbols.Select(s => s.Name).ToList();

        Assert.Contains(symbols, name => name.StartsWith("Subprograms__KeepsValuesAcrossCalls_g__Again_", StringComparison.Ordinal));
        Assert.DoesNotContain(symbols, name => name.Contains('<'));
    }
}
