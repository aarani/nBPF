using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>That the fixture assembly built is the test of <c>scoped</c> on the maps' keys; this is that the object of it compiles too.</summary>
public class ScopedKeyTests
{
    [Fact]
    public void A_lookup_result_is_assigned_again_from_a_literal_key() =>
        Assert.NotNull(ElfReader.Read(ObjectWriterTests.WriteObject("ScopedKeys")).FindSection("xdp"));
}
