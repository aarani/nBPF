namespace Nbpf.Playground.Tests;

public class SessionTests
{
    public static TheoryData<string> Chapters => new("Hello", "Counter", "Events", "Family", "Firewall", "Packets", "Timing", "Debugging");

    private static PlaygroundSession Open(Dictionary<string, string> files) => new(Workspace.References.Value, Workspace.Work(), files);

    private static string Describe(IEnumerable<Problem> problems) => string.Join("\n", problems.Select(p => $"{p.Path}({p.Range.Line + 1}): {p.Code} {p.Message}"));

    [Theory]
    [MemberData(nameof(Chapters))]
    public async Task Every_chapter_of_the_tutorial_builds_with_its_application(string chapter)
    {
        var result = await Open(Workspace.Chapter(chapter)).CheckAsync();

        Assert.True(result.Problems.All(p => p.Severity != "error"), Describe(result.Problems));
        Assert.Equal(8, result.Objects.Count);
    }
}
