using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>What the planner reads in the map type fixtures. Pure — no bpf(2) syscalls, so these run on any host.</summary>
public class MapKindPlanTests
{
    internal static byte[] Object(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o"));

    private static Dictionary<string, BpfMapSpec> Plan(string name)
    {
        var elf = ElfReader.Read(Object(name));
        var btf = BtfReader.Read(BtfDatasecFixup.Apply(elf.FindSection(".BTF")!.Data, elf));
        return BpfMapPlanner.Plan(elf, btf).ToDictionary(s => s.Name);
    }

    [Fact]
    public void Values_give_maps_of_maps_their_template_and_first_entries()
    {
        var maps = Plan("maps");

        var array = maps["outer_array"];
        Assert.Equal(4u, array.ValueSize);
        Assert.Equal(0u, array.BtfValueTypeId);
        Assert.Equal(BpfMapType.Array, array.Inner!.Spec.Type);
        Assert.Equal(2u, array.Inner.Spec.MaxEntries);
        Assert.Equal(8u, array.Inner.Spec.ValueSize);
        Assert.Equal([new BpfMapSlot(0, "inner_a", false), new BpfMapSlot(1, "inner_b", false)], array.Slots!);
        Assert.Equal([new BpfMapSlot(1, "inner_b", false)], maps["outer_hash"].Slots!);
        Assert.Equal([new BpfMapSlot(2, "tail_target", true)], maps["jumps"].Slots!);
    }

    [Fact]
    public void Maps_that_take_no_btf_types_are_given_none_and_storage_maps_keep_theirs()
    {
        var maps = Plan("maps");

        foreach (var name in new[] { "events", "stacks", "cgroups", "tx_ports", "tx_hash", "cpus", "xsks", "socks", "sock_hash" })
            Assert.Equal((0u, 0u), (maps[name].BtfKeyTypeId, maps[name].BtfValueTypeId));

        Assert.NotEqual(0u, maps["sk_bytes"].BtfKeyTypeId);
        Assert.NotEqual(0u, maps["sk_bytes"].BtfValueTypeId);
        Assert.Equal(16u, maps["cg_packets"].KeySize);
        Assert.Equal(0u, maps["cg_packets"].MaxEntries);
    }

    [Fact]
    public void Map_extra_is_read_from_the_definition()
    {
        var seen = Plan("maps-bloom")["seen"];

        Assert.Equal(BpfMapType.BloomFilter, seen.Type);
        Assert.Equal(3ul, seen.MapExtra);
        Assert.Equal(0u, seen.KeySize);
        Assert.Equal(8u, seen.ValueSize);
    }

    [Fact]
    public void Arena_variables_are_planned_into_the_arena()
    {
        var arena = Plan("arena")["arena"];

        Assert.Equal(BpfMapType.Arena, arena.Type);
        Assert.Equal(16u, arena.MaxEntries);
        Assert.Equal(BitConverter.GetBytes(5ul), arena.ArenaData);
    }

    [Theory]
    [InlineData(0L)] // the start of the arena, where the variables go before 7.0
    [InlineData((3L << 30) - 4096)] // the end of a 3 GB arena: past what a signed immediate holds
    [InlineData(0xFFFF_FFFFL)]
    public void An_arena_variables_offset_is_written_as_unsigned(long place)
    {
        var elf = ElfReader.Read(Object("arena-big"));

        var program = Assert.Single(BpfLinker.Link(elf, new Dictionary<string, int> { ["arena"] = 3 }, arena: new ArenaPlace(3, place)));

        // "counter" is the arena section's only variable, at its start.
        Assert.Equal((3, unchecked((int)(uint)place)), (program.Insns[0].Imm, program.Insns[1].Imm));
    }

    [Fact]
    public void An_arena_variable_past_4_GB_is_refused()
    {
        var elf = ElfReader.Read(Object("arena-big"));

        var refused = Assert.Throws<InvalidDataException>(() =>
            BpfLinker.Link(elf, new Dictionary<string, int> { ["arena"] = 3 }, arena: new ArenaPlace(3, 1L << 32)));

        Assert.Contains("counter", refused.Message);
    }

    [Fact]
    public void Programs_in_map_values_are_loaded_for_where_they_run()
    {
        Assert.Equal(33u, ProgSections.ExpectedAttachType("xdp/devmap"));
        Assert.Equal(35u, ProgSections.ExpectedAttachType("xdp/cpumap"));
        Assert.Equal(0u, ProgSections.ExpectedAttachType("xdp"));
        Assert.Equal(0u, ProgSections.ExpectedAttachType("xdp/devmap_stats"));
    }
}
