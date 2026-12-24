using System.Text.RegularExpressions;

namespace Nbpf.Playground.Tests;

/// <summary>
/// The deliberate mistakes of <c>examples/Mistakes</c>: each raises exactly the errors its lines are marked with (<c>// error NBPF1001</c>), so none can quietly stop being a mistake.
/// </summary>
public partial class MistakeTests
{
    [GeneratedRegex(@"// error (NBPF\d+)")]
    private static partial Regex Marker();

    public static TheoryData<string> Mistakes => new(Directory.GetFiles(Path.Combine(Workspace.Root, "examples", "Mistakes"), "*.cs").Select(f => Path.GetFileNameWithoutExtension(f)).Order());

    [Theory]
    [MemberData(nameof(Mistakes))]
    public async Task Each_mistake_is_reported_at_its_marked_lines(string name)
    {
        var path = "Kernel/" + name + ".cs";
        var source = File.ReadAllText(Path.Combine(Workspace.Root, "examples", "Mistakes", name + ".cs"));

        var result = await new PlaygroundSession(Workspace.References.Value, Workspace.Work(), new Dictionary<string, string> { [path] = source }).CheckAsync();

        var expected = source.Split('\n').Select((text, line) => (line, Marker().Match(text))).Where(p => p.Item2.Success).Select(p => $"{p.line + 1} {p.Item2.Groups[1].Value}").Order();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, result.Problems.Where(p => p.Severity == "error").Select(p => $"{p.Range.Line + 1} {p.Code}").Distinct().Order());
    }
}
