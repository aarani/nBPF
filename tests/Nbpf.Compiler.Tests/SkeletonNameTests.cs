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
    public void A_project_named_by_keywords_has_a_namespace()
    {
        var text = SkeletonWriter.Write(XdpDrop(), string.Join(".", Words), "Programs");

        SkeletonCompile.AssertCompiles(text);
    }
}
