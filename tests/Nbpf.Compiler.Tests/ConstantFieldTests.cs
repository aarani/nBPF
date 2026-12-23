using Nbpf.Btf;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A <c>const</c> of a <c>[BpfObject]</c> class is not a global: the object has no storage for it.</summary>
public class ConstantFieldTests
{
    [Fact]
    public void A_const_is_in_the_code_and_not_in_the_objects_data()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Constants")); // asserts there are no diagnostics
        var btf = BtfReader.Read(elf.FindSection(".BTF")!.Data);

        var bss = Assert.IsAssignableFrom<IBtfDatasec>(btf.Find(".bss", BtfKind.Datasec));
        Assert.Equal("hits", Assert.Single(bss.Variables).Variable.Name);
        Assert.Null(elf.FindSection(".data"));
        Assert.Null(elf.FindSection(".rodata"));

        var output = new StringWriter();
        Assert.Equal(0, Cli.Run(["ir", IlCorpus.FixturesPath, "--type", "Constants"], output, new StringWriter()));
        Assert.Contains("6400", output.ToString());
    }
}
