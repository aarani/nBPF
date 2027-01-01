using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.SourceGen;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The names of an object are the object's, not C#'s: whatever they are, the class written from it compiles (<see cref="SkeletonWriter"/>, <see cref="Names"/>).
/// The objects are a fixture given maps, programs and globals of the names in question.
/// </summary>
public class SkeletonNameTests
{
    private static ObjectDescription XdpDrop() => ObjectDescription.Read("XdpDrop", ObjectWriterTests.WriteObject("XdpDrop"));

    private static MapDescription Queue(string name, TypeShape value) => new(name, ObjectDescription.MapQueue, 0, 8, 1, null, value);

    /// <summary>Every keyword of the pinned C#, reserved and contextual, and the words with a meaning of their own that are not listed as keywords.</summary>
    private static readonly string[] Words = SyntaxFacts.GetReservedKeywordKinds().Concat(SyntaxFacts.GetContextualKeywordKinds())
        .Select(SyntaxFacts.GetText)
        .Where(word => word.Length > 0 && word.All(c => char.IsLetter(c) || c == '_'))
        .Concat(["allows", "closed", "dynamic", "extension", "field", "file", "managed", "nint", "notnull", "nuint", "record", "required", "scoped", "union", "unmanaged", "value", "var", "_"])
        .Distinct().Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void A_struct_named_as_any_keyword_is_a_type_the_class_can_use()
    {
        var description = XdpDrop();
        var maps = Words.Select(word => Queue("map of " + word, Synthetic.Struct(word, ("x", Synthetic.UInt32)))).ToList();
        // And every keyword as a member's name, and as the name of a program, a map and a global.
        maps.Add(Queue("members", Synthetic.Struct("AllWords", Words.Select(word => (word, Synthetic.UInt32)).ToArray())));
        var programs = Words.Select(word => new ProgramDescription(word, "xdp")).Append(new ProgramDescription("ops", "struct_ops/ops")).ToList();
        var globals = Words.SelectMany(word => new[] { description.Globals[0] with { Name = word }, description.Globals[0] with { Name = word, Kind = GlobalKind.Data } }).ToList();

        var text = SkeletonWriter.Write(description.WithMaps(maps).WithPrograms(programs).WithGlobals(globals), "Host", "Programs");

        Assert.Contains("public struct @file", text);
        Assert.Contains("BpfSequenceMap<@required> MapOfRequired", text);
        Assert.Contains("BpfSequenceMap<@int> MapOfInt", text);
        SkeletonCompile.AssertCompiles(text);
    }

    [Fact]
    public void Read_only_globals_named_as_Options_Defaults_and_Advanced_or_as_each_other_are_members_of_their_own()
    {
        var description = XdpDrop();
        var readOnly = description.Globals.Single(g => g.Name == "BlockedPort");
        string[] names = ["Advanced", "Options", "Defaults", "advanced_global", "blocked_port", "BlockedPort", "BlockedPort2", "Equals", "GetType", "Finalize"];

        var text = SkeletonWriter.Write(description.WithGlobals(names.Select(name => readOnly with { Name = name }).ToList()), "Host", "Programs");

        foreach (var (global, member) in new[]
        {
            ("Advanced", "AdvancedGlobal"), ("Options", "OptionsGlobal"), ("Defaults", "DefaultsGlobal"), ("advanced_global", "AdvancedGlobal2"),
            ("blocked_port", "BlockedPort"), ("BlockedPort", "BlockedPort2"), ("BlockedPort2", "BlockedPort22"),
        })
        {
            Assert.Contains($"public ushort? {member} {{ get; init; }}", text);
            Assert.Contains($"public const ushort {member} = ", text);
            Assert.Contains($"if (options.{member} is {{ }} ", text);
            Assert.Contains($"constants[\"{global}\"]", text);
        }
        SkeletonCompile.AssertCompiles(text);
    }

    [Fact]
    public void Programs_maps_globals_and_structs_named_as_what_the_class_declares_are_members_of_their_own()
    {
        var description = XdpDrop();
        var readOnly = description.Globals.Single(g => g.Name == "BlockedPort");
        string[] names =
        [
            "Options", "Defaults", "Load", "Loaded", "ReadObject", "Dispose", "Equals", "GetHashCode", "GetType", "ToString", "Finalize", "MemberwiseClone",
            "XdpDropSkeleton", "Advanced", "get_Loaded", "same", "Same", "_same",
        ];
        var programs = names.Select(name => new ProgramDescription(name, "xdp")).ToList();
        // A struct of each name as a map's value, so that the generated types meet the members of every kind.
        var maps = names.Select(name => Queue(name, Synthetic.Struct(name, (name, Synthetic.UInt32)))).ToList();
        var globals = names.SelectMany(name => new[] { readOnly with { Name = name }, readOnly with { Name = name, Kind = GlobalKind.Data } }).ToList();

        SkeletonCompile.AssertCompiles(SkeletonWriter.Write(description.WithPrograms(programs).WithMaps(maps).WithGlobals(globals), "Host", "Programs"));
    }

    [Fact]
    public void Structs_of_one_name_are_one_type_only_when_they_are_laid_out_alike()
    {
        static StructShape Pair(int size, string field, int offset) => Synthetic.Struct("pair", size, (field, Synthetic.UInt32, offset));
        MapDescription[] maps = [Queue("one", Pair(8, "a", 0)), Queue("two", Pair(8, "a", 4)), Queue("three", Pair(12, "a", 0)), Queue("four", Pair(8, "b", 0)), Queue("again", Pair(8, "a", 4))];

        var text = SkeletonWriter.Write(XdpDrop().WithMaps(maps), "Host", "Programs");

        Assert.Contains("BpfSequenceMap<pair> One", text);
        Assert.Contains("BpfSequenceMap<pairStruct> Two", text);
        Assert.Contains("BpfSequenceMap<pairStruct2> Three", text);
        Assert.Contains("BpfSequenceMap<pairStruct3> Four", text);
        Assert.Contains("BpfSequenceMap<pairStruct> Again", text);
        SkeletonCompile.AssertCompiles(text);
    }

    [Fact]
    public void Fields_whose_names_are_made_the_same_identifier_are_numbered()
    {
        var named = Synthetic.Struct("s", ("a.b", Synthetic.UInt32), ("a_b", Synthetic.UInt32), ("a-b", Synthetic.UInt32));

        var text = SkeletonWriter.Write(XdpDrop().WithMaps([Queue("m", named)]), "Host", "Programs");

        Assert.Contains(" a_b;", text);
        Assert.Contains(" a_b2;", text);
        Assert.Contains(" a_b3;", text);
        SkeletonCompile.AssertCompiles(text);
    }

    // What the object's names and sections may hold goes into strings and comments of the class: a quote, a backslash, an end of line, what is markup in a comment.
    [Fact]
    public void Names_and_sections_of_any_characters_are_written_as_text()
    {
        var description = XdpDrop();
        var readOnly = description.Globals.Single(g => g.Name == "BlockedPort");
        const string Odd = "a\"b\\c\nd\u2028e</c>&f*/g{0}";
        var text = SkeletonWriter.Write(description
            .WithPrograms([new ProgramDescription(Odd, "uprobe//tmp/" + Odd), new ProgramDescription("ops " + Odd, "struct_ops/" + Odd), new ProgramDescription("plain", Odd)])
            .WithMaps([Queue(Odd, Synthetic.Struct(Odd, (Odd, Synthetic.UInt32)))])
            .WithGlobals([readOnly with { Name = Odd }, readOnly with { Name = Odd, Kind = GlobalKind.Data }, readOnly with { Name = "skipped " + Odd, Section = Odd, Size = 16 }])
            with { Name = Odd, StructOps = new[] { Odd }.ToEquatableArray() }, "Host", "Programs");

        Assert.Contains("loaded.Programs[\"a\\\"b\\\\c\\nd\\u2028e</c>&f*/g{0}\"]", text);
        SkeletonCompile.AssertCompiles(text);
        // The doc comments are still XML.
        var documented = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(documentationMode: DocumentationMode.Diagnose));
        Assert.Empty(documented.GetDiagnostics().Select(d => d.ToString()));
    }

    [Theory]
    [InlineData("MAP")]
    [InlineData("BITMAP")]
    public void A_struct_named_with_what_the_writer_once_replaced_is_left_as_it_is(string name)
    {
        var value = Synthetic.Struct(name, ("x", Synthetic.UInt32));

        var text = SkeletonWriter.Write(XdpDrop().WithMaps([Queue("m", value)]), "Host", "Programs");

        Assert.Contains($"loaded.Maps[\"m\"].AsSequence<{name}>()", text);
        SkeletonCompile.AssertCompiles(text);
    }

    // A variable may be given more room than its type takes, which is no value of that type to read or to set.
    [Fact]
    public void A_global_whose_size_is_not_its_types_is_left_out()
    {
        var description = XdpDrop();
        var readOnly = description.Globals.Single(g => g.Name == "BlockedPort");

        var text = SkeletonWriter.Write(description.WithGlobals([readOnly with { Name = "wide", Size = 4, Default = new byte[] { 1, 2, 3, 4 }.ToEquatableArray(), Type = new IntegerShape(1, false, false) }]),
            "Host", "Programs");

        Assert.DoesNotContain("Wide", text);
        SkeletonCompile.AssertCompiles(text);
    }

    [Fact]
    public void A_project_named_by_keywords_has_a_namespace()
    {
        var text = SkeletonWriter.Write(XdpDrop(), string.Join(".", Words), "Programs");

        SkeletonCompile.AssertCompiles(text);
    }
}
