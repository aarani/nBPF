using Nbpf.Btf;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>What the probe attributes become in the object: the sections the loader reads, and the map a USDT object gets.</summary>
public class ProbeObjectTests
{
    private static List<string> Sections(string name) =>
        ElfReader.Read(ObjectWriterTests.WriteObject(name)).Sections.Select(s => s.Name).ToList();

    [Theory]
    [InlineData("MultiProbes", "kprobe.multi")]
    [InlineData("MultiProbes", "kretprobe.multi")]
    [InlineData("MultiProbes", "kprobe.multi/do_sys_openat2")]
    [InlineData("MultiProbes", "uprobe.multi")]
    [InlineData("MultiProbes", "uretprobe.multi")]
    [InlineData("MultiProbes", "uprobe")]
    [InlineData("MultiProbes", "uretprobe")]
    [InlineData("NamedProbes", "uprobe//usr/lib/libc.so.6:getpid")]
    [InlineData("NamedProbes", "uretprobe//usr/lib/libc.so.6:getpid+4")]
    [InlineData("NamedProbes", "uprobe.multi//usr/lib/libc.so.6:pthread_*")]
    [InlineData("NamedProbes", "uretprobe.multi//usr/lib/libc.so.6:pthread_*")]
    [InlineData("NamedProbes", "kretprobe.multi/vfs_*")]
    [InlineData("NamedProbes", "usdt//usr/lib/libc.so.6:libc:setjmp")]
    [InlineData("UsdtProbes", "usdt")]
    [InlineData("XdpFragsLength", "xdp.frags")]
    public void Each_attribute_names_its_section(string name, string section) => Assert.Contains(section, Sections(name));

    [Fact]
    public void A_USDT_object_has_the_map_the_loader_writes_the_arguments_into()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("UsdtProbes"));
        var specs = BtfMapDefReader.Read(BtfReader.Read(elf.FindSection(".BTF")!.Data)).Single(d => d.Name == "__bpf_usdt_specs");

        Assert.Equal((4u, 304u, 256u), (specs.KeySize, specs.ValueSize, specs.MaxEntries)); // libbpf 1.7's struct __bpf_usdt_spec
    }

    [Fact]
    public void An_object_without_USDT_programs_has_no_USDT_map()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("MultiProbes"));

        Assert.DoesNotContain(elf.Symbols, s => s.Name == "__bpf_usdt_specs");
    }
}
