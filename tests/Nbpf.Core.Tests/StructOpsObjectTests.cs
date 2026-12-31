using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// struct_ops variables of objects that no compiler writes: types nested deeper than is followed, members past their variable and sections with nothing in them.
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
        return Assert.Throws<InvalidDataException>(() => StructOpsObject.Layout(definition, new KernelTypes(Kernel, _ => new([], null))));
    }

    // One more than is followed (StructOpsObject.MaxTypeDepth, libbpf's MAX_RESOLVE_DEPTH). A type that contains itself never gets this far: the BTF reader refuses it.
    private const int TooDeep = 33;

    private static int Typedefs(BtfBlobBuilder builder, int type)
    {
        for (var i = 0; i < TooDeep; i++)
            type = builder.AddTypedef("step", type);
        return type;
    }

    [Fact]
    public void A_variable_behind_more_typedefs_than_are_followed_is_refused()
    {
        var btf = Object(Typedefs);
        Assert.Contains("does not come to an end", Assert.Throws<InvalidDataException>(() => Read(btf)).Message);
    }

    [Fact]
    public void A_member_of_more_arrays_of_arrays_than_are_followed_is_refused()
    {
        var refused = LayoutRefuses((builder, integer) =>
        {
            var array = integer;
            for (var i = 0; i < TooDeep; i++)
                array = builder.AddArray(array, integer, 1);
            return builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", array, 0));
        });
        Assert.Contains("does not come to an end", refused.Message);
    }

    [Fact]
    public void A_member_behind_more_typedefs_than_are_followed_is_refused()
    {
        var refused = LayoutRefuses((builder, integer) =>
            builder.AddStruct("some_ops", 8, new BtfBlobBuilder.Member("flags", Typedefs(builder, integer), 0)));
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

    // libbpf cuts a flavour suffix at the last "___" with something other than an underscore on each side.
    [Theory]
    [InlineData("some_ops", "some_ops")]
    [InlineData("some_ops___local", "some_ops")]
    [InlineData("some_ops___v2___local", "some_ops___v2")]
    [InlineData("___some_ops", "___some_ops")]
    public void A_structure_is_the_variables_type_without_its_flavour_suffix(string declared, string structure)
    {
        var btf = Object((builder, integer) => builder.AddStruct(declared, 8, new BtfBlobBuilder.Member("flags", integer, 0)));

        Assert.Equal(structure, Assert.Single(Read(btf)).Structure);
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
