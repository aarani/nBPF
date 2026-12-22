using System.Buffers.Binary;
using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.Maps;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Shared;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>A global is read and written only inside its section. Pure — no syscalls.</summary>
public class GlobalRangeTests
{
    // No map behind it: the range is checked before the map is touched.
    private static GlobalSection Section() => new(null!, size: 16, readOnly: false, map: false);

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void An_offset_inside_the_section_is_accepted(int offset) => Section().CheckRange<ulong>(offset);

    [Theory]
    [InlineData(-1)]
    [InlineData(9)]
    [InlineData(int.MaxValue - 3)]
    public void An_offset_outside_the_section_is_refused_for_reads_and_writes(int offset)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Section().Read<ulong>(offset));
        Assert.Throws<ArgumentOutOfRangeException>(() => Section().Write(offset, 1UL));
    }

    // sample.bpf.o's .bss is 8 bytes.
    [Theory]
    [InlineData(1u, 8u)]
    [InlineData(0x7FFFFFFCu, 8u)]
    [InlineData(0u, 9u)]
    [InlineData(uint.MaxValue, 8u)]
    public void A_variable_outside_its_section_is_rejected_when_planning(uint offset, uint size)
    {
        var builder = new BtfBlobBuilder();
        var type = builder.AddInt("unsigned long long", 8);
        var variable = builder.AddVar("x", type, BtfLinkage.Global);
        builder.AddDatasec(".bss", 8, (variable, offset, size));
        var btf = BtfReader.Read(builder.Build());

        var refused = Assert.Throws<InvalidDataException>(() => BpfMapPlanner.Plan(ObjectFixture.Elf, btf));
        Assert.Contains("'x'", refused.Message);
        Assert.Contains("'.bss'", refused.Message);
    }

    [Fact]
    public void A_symbol_value_beyond_32_bits_is_rejected_not_truncated()
    {
        var symbols = ObjectFixture.Elf.Sections.Single(s => s.Type == ElfSectionType.SymTab);
        var dropped = ObjectFixture.Elf.Symbols.Single(s => s.Name == "dropped");
        var bytes = (byte[])ObjectFixture.Bytes.Clone();
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan((int)symbols.Offset + dropped.Index * 24 + 8), 1UL << 32);
        var elf = ElfReader.Read(bytes);
        var btf = BtfReader.Read(BtfDatasecFixup.Apply(elf.FindSection(".BTF")!.Data, elf));

        var refused = Assert.Throws<InvalidDataException>(() => BpfMapPlanner.Plan(elf, btf));
        Assert.Contains("'dropped'", refused.Message);
    }
}
