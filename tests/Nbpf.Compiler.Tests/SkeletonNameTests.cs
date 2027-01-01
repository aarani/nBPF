using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Btf;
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

    private static MapDescription Queue(string name, IBtfType value) => new(name, ObjectDescription.MapQueue, 0, 8, 1, null, value);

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
        var scalar = description.Globals[0].Type;
        var maps = Words.Select(word => Queue("map of " + word, SyntheticStruct.Of(word, ("x", scalar)))).ToList();
        // And every keyword as a member's name, and as the name of a program, a map and a global.
        maps.Add(Queue("members", SyntheticStruct.Of("AllWords", Words.Select(word => (word, scalar)).ToArray())));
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
        var scalar = readOnly.Type;
        string[] names =
        [
            "Options", "Defaults", "Load", "Loaded", "ReadObject", "Dispose", "Equals", "GetHashCode", "GetType", "ToString", "Finalize", "MemberwiseClone",
            "XdpDropSkeleton", "Advanced", "get_Loaded", "same", "Same", "_same",
        ];
        var programs = names.Select(name => new ProgramDescription(name, "xdp")).ToList();
        // A struct of each name as a map's value, so that the generated types meet the members of every kind.
        var maps = names.Select(name => Queue(name, SyntheticStruct.Of(name, (name, scalar)))).ToList();
        var globals = names.SelectMany(name => new[] { readOnly with { Name = name }, readOnly with { Name = name, Kind = GlobalKind.Data } }).ToList();

        SkeletonCompile.AssertCompiles(SkeletonWriter.Write(description.WithPrograms(programs).WithMaps(maps).WithGlobals(globals), "Host", "Programs"));
    }

    [Fact]
    public void Structs_of_one_name_are_one_type_only_when_they_are_laid_out_alike()
    {
        var scalar = XdpDrop().Globals[0].Type;
        SyntheticStruct Pair(int size, string field, uint offset) => new("pair", size, [new BtfMember(field, scalar, offset * 8, 0)]);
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
        var scalar = XdpDrop().Globals[0].Type;

        var text = SkeletonWriter.Write(XdpDrop().WithMaps([Queue("m", SyntheticStruct.Of("s", ("a.b", scalar), ("a_b", scalar), ("a-b", scalar)))]), "Host", "Programs");

        Assert.Contains(" a_b;", text);
        Assert.Contains(" a_b2;", text);
        Assert.Contains(" a_b3;", text);
        SkeletonCompile.AssertCompiles(text);
    }

    [Fact]
    public void A_project_named_by_keywords_has_a_namespace()
    {
        var text = SkeletonWriter.Write(XdpDrop(), string.Join(".", Words), "Programs");

        SkeletonCompile.AssertCompiles(text);
    }
}
