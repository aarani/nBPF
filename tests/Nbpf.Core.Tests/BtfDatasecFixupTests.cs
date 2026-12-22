using Nbpf.Btf;
using Nbpf.Core.ObjectFile;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>What clang leaves out of an object's BTF, filled in from the ELF. Pure — no syscalls.</summary>
public class BtfDatasecFixupTests
{
    private static IBtfDatasec Datasec(byte[] btf, string name) => (IBtfDatasec)BtfReader.Read(btf).Find(name, BtfKind.Datasec)!;

    [Fact]
    public void Clang_leaves_sizes_and_offsets_of_globals_at_zero()
    {
        var rodata = Datasec(SubprogFixture.Elf.FindSection(".BTF")!.Data, ".rodata");

        Assert.Equal(0u, rodata.SizeBytes);
        Assert.Equal(0u, rodata.Variables.Single(v => v.Variable.Name == "second").Offset);
    }

    [Theory]
    [InlineData(".rodata")]
    [InlineData(".data")]
    [InlineData(".bss")]
    [InlineData(".maps")]
    [InlineData("license")]
    public void Each_datasec_gets_its_section_size_and_variables_in_offset_order(string name)
    {
        var datasec = Datasec(SubprogFixture.Btf, name);

        Assert.Equal(SubprogFixture.Elf.FindSection(name)!.Size, datasec.SizeBytes);
        Assert.Equal(datasec.Variables.OrderBy(v => v.Offset).Select(v => v.Offset), datasec.Variables.Select(v => v.Offset));
        // Each ends before the next begins, which is what the kernel checks.
        for (var i = 1; i < datasec.Variables.Count; i++)
            Assert.True(datasec.Variables[i - 1].Offset + datasec.Variables[i - 1].Size <= datasec.Variables[i].Offset);
    }

    [Fact]
    public void Offsets_come_from_the_symbols_and_a_static_keeps_the_one_it_has()
    {
        var offsets = Datasec(SubprogFixture.Btf, ".rodata").Variables.ToDictionary(v => v.Variable.Name, v => v.Offset);

        Assert.Equal(0u, offsets["first"]);
        Assert.Equal(4u, offsets["second"]);
        Assert.Equal(8u, offsets["third"]); // static: clang wrote it

        var maps = Datasec(SubprogFixture.Btf, ".maps").Variables.ToDictionary(v => v.Variable.Name, v => v.Offset);
        Assert.Equal((0u, 32u), (maps["counts"], maps["pending"]));
    }

    [Fact]
    public void Fixing_up_twice_changes_nothing_and_the_object_is_not_touched()
    {
        var elf = SubprogFixture.Elf;
        var raw = (byte[])elf.FindSection(".BTF")!.Data.Clone();

        var once = BtfDatasecFixup.Apply(elf.FindSection(".BTF")!.Data, elf);

        Assert.Equal(raw, elf.FindSection(".BTF")!.Data);
        Assert.Equal(once, BtfDatasecFixup.Apply(once, elf));
    }

    [Fact]
    public void The_datasec_of_a_global_data_map_is_its_value_type()
    {
        var btf = BtfReader.Read(SubprogFixture.Btf);
        var specs = BpfMapPlanner.Plan(SubprogFixture.Elf, btf).ToDictionary(s => s.Name);

        foreach (var name in new[] { ".rodata", ".data", ".bss" })
        {
            Assert.Equal(0u, specs[name].BtfKeyTypeId);
            Assert.Equal((uint)btf.Find(name, BtfKind.Datasec)!.Id, specs[name].BtfValueTypeId);
        }

        Assert.NotEqual(0u, specs["counts"].BtfKeyTypeId);
        Assert.NotEqual(0u, specs["counts"].BtfValueTypeId);
        Assert.Equal(0u, specs["pending"].BtfKeyTypeId);
        Assert.NotEqual(0u, specs["pending"].BtfValueTypeId);
    }
}
