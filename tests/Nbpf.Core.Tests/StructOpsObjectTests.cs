using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// struct_ops variables of objects that no compiler writes: types that do not come to an end, members past their variable and sections with nothing in them.
/// Each is refused as invalid data, and none hangs, overflows the stack or gets an argument exception out of a span. No kernel is needed.
/// </summary>
public class StructOpsObjectTests
{
    private const string Section = ".struct_ops";

    /// <summary>A BTF with one variable of type <paramref name="type"/> in <c>.struct_ops</c>.</summary>
    private static IBtfTypeGraph Object(Func<BtfBlobBuilder, int, int> type, uint size = 8)
    {
        var builder = new BtfBlobBuilder();
        var integer = builder.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var variable = builder.AddVar("ops", type(builder, integer), BtfLinkage.Global);
        builder.AddDatasec(Section, size, (variable, 0, size));
        return BtfReader.Read(builder.Build());
    }

    /// <summary>A kernel that has <c>struct some_ops</c> and its struct_ops value.</summary>
    private static IBtfTypeGraph Kernel()
    {
        var builder = new BtfBlobBuilder();
        var integer = builder.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var ops = builder.AddStruct("some_ops", 4, new BtfBlobBuilder.Member("flags", integer, 0));
        builder.AddStruct("bpf_struct_ops_some_ops", 4, new BtfBlobBuilder.Member("data", ops, 0));
        return BtfReader.Read(builder.Build());
    }

    private static IReadOnlyList<StructOpsDefinition> Read(IBtfTypeGraph btf, int bytes = 8, ulong? declared = null) =>
        StructOpsObject.Read(new OneSection(new byte[bytes], declared ?? (ulong)bytes), btf);

    private static InvalidDataException LayoutRefuses(Func<BtfBlobBuilder, int, int> type)
    {
        var definition = Assert.Single(Read(Object(type)));
        return Assert.Throws<InvalidDataException>(() => StructOpsObject.Layout(definition, Kernel()));
    }

    [Fact]
    public void A_variable_whose_type_is_a_typedef_of_itself_is_refused()
    {
        // The next id is the typedef's own.
        var btf = Object((builder, integer) => builder.AddTypedef("loop", integer + 1));
        Assert.Contains("does not come to an end", Assert.Throws<InvalidDataException>(() => Read(btf)).Message);
    }

    [Fact]
    public void A_member_that_is_an_array_of_itself_is_refused()
    {
        var refused = LayoutRefuses((builder, integer) =>
        {
            var array = builder.AddArray(integer + 1, integer, 1);
            return builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", array, 0));
        });
        Assert.Contains("does not come to an end", refused.Message);
    }

    [Fact]
    public void A_member_that_is_a_typedef_of_itself_is_refused()
    {
        var refused = LayoutRefuses((builder, integer) =>
        {
            var loop = builder.AddTypedef("loop", integer + 1);
            return builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", loop, 0));
        });
        Assert.Contains("does not come to an end", refused.Message);
    }

    [Fact]
    public void An_array_larger_than_any_object_is_refused()
    {
        var refused = LayoutRefuses((builder, integer) =>
        {
            var array = builder.AddArray(integer, integer, uint.MaxValue);
            return builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", array, 0));
        });
        Assert.Contains("elements", refused.Message);
    }

    [Theory]
    [InlineData(64u)] // past the end
    [InlineData(48u)] // across it
    public void A_member_that_does_not_fit_its_variable_is_refused(uint bitOffset)
    {
        var refused = LayoutRefuses((builder, integer) => builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", integer, bitOffset)));
        Assert.Contains("does not fit the variable", refused.Message);
    }

    [Theory]
    [InlineData(0)] // NOBITS: the section says its size and holds nothing
    [InlineData(4)]
    public void A_variable_past_what_its_section_holds_is_refused(int held)
    {
        var btf = Object((builder, integer) => builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", integer, 0)));
        Assert.Contains("does not fit its section", Assert.Throws<InvalidDataException>(() => Read(btf, held, declared: 8)).Message);
    }

    /// <summary>An object that is its <c>.struct_ops</c> section.</summary>
    private sealed class OneSection(byte[] data, ulong size) : IElfObject, IElfSection
    {
        public ElfClass Class => default;
        public ElfEndianness Endianness => default;
        public ElfFileType FileType => default;
        public ElfMachine Machine => default;
        public IReadOnlyList<IElfSection> Sections => [this];
        public IReadOnlyList<ElfSymbol> Symbols => [];
        public IElfSection? FindSection(string name) => name == Section ? this : null;

        public int Index => 0;
        public string Name => Section;
        public ElfSectionType Type => ElfSectionType.ProgBits;
        public ElfSectionFlags Flags => default;
        public ulong Address => 0;
        public ulong Offset => 0;
        public ulong Size => size;
        public uint Link => 0;
        public uint Info => 0;
        public ulong AddressAlign => 8;
        public ulong EntrySize => 0;
        public byte[] Data => data;
        public IReadOnlyList<ElfRelocation> Relocations => [];
    }
}
