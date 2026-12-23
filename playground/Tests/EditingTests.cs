namespace Nbpf.Playground.Tests;

public class EditingTests
{
    private static PlaygroundSession Open(Dictionary<string, string> files) => new(Workspace.References.Value, Workspace.Work(), files);

    /// <summary>Puts <paramref name="typed"/> on a new line before the first line containing <paramref name="before"/>, and says where its end is.</summary>
    private static (int Line, int Character) Type(PlaygroundSession session, Dictionary<string, string> files, string path, string before, string typed)
    {
        var lines = files[path].Split('\n').ToList();
        var line = lines.FindIndex(l => l.Contains(before, StringComparison.Ordinal));
        lines.Insert(line, typed);
        session.Update(path, string.Join('\n', lines));
        return (line, typed.Length);
    }

    [Fact]
    public async Task A_maps_operations_are_offered_in_a_program()
    {
        var files = Workspace.Chapter("Counter");
        var session = Open(files);
        var (line, character) = Type(session, files, "Kernel/Counter.cs", "return 0;", "        byUser.");

        var result = await session.CompleteAsync("Kernel/Counter.cs", line, character);

        Assert.Contains(result.Items, i => i.Label == "Lookup" && i.Kind == "Method");
        Assert.Contains(result.Items, i => i.Label == "Update");
        Assert.False(result.Incomplete);
        var index = result.Items.ToList().FindIndex(i => i.Label == "Lookup");
        Assert.Contains("Lookup", await session.DescribeAsync(index));
    }

    [Fact]
    public async Task The_application_completes_the_skeleton_of_what_the_kernel_project_declares()
    {
        var files = Workspace.Chapter("Counter");
        var session = Open(files);
        await session.CheckAsync();
        var (line, character) = Type(session, files, "Host/Program.cs", "using var stop", "counter.");

        var result = await session.CompleteAsync("Host/Program.cs", line, character);

        Assert.Contains(result.Items, i => i.Label == "ByUser");
        Assert.Contains(result.Items, i => i.Label == "OnExec");
    }

    [Fact]
    public async Task A_map_added_to_the_kernel_project_appears_on_the_skeleton_after_a_check()
    {
        var files = Workspace.Chapter("Counter");
        var session = Open(files);
        await session.CheckAsync();
        session.Update("Kernel/Counter.cs", files["Kernel/Counter.cs"].Replace("byUser;", "byUser;\n    [MaxEntries(16)] static HashMap<uint, uint> added;"));
        await session.CheckAsync();
        var (line, character) = Type(session, files, "Host/Program.cs", "using var stop", "counter.");

        var result = await session.CompleteAsync("Host/Program.cs", line, character);

        Assert.Contains(result.Items, i => i.Label == "Added");
    }

    [Fact]
    public async Task A_long_list_is_cut_and_narrows_as_more_is_typed()
    {
        var files = Workspace.Chapter("Counter");
        var session = Open(files);
        var (line, character) = Type(session, files, "Kernel/Counter.cs", "return 0;", "        ");

        var all = await session.CompleteAsync("Kernel/Counter.cs", line, character);
        Assert.True(all.Incomplete);
        Assert.Equal(PlaygroundSession.MostSuggestions, all.Items.Count);

        (line, character) = Type(session, files, "Kernel/Counter.cs", "return 0;", "        byUs");
        var narrowed = await session.CompleteAsync("Kernel/Counter.cs", line, character);
        Assert.Equal("byUser", narrowed.Items[0].Label);
    }

    [Fact]
    public async Task Hover_and_signature_help_describe_a_helper()
    {
        var files = Workspace.Chapter("Counter");
        var session = Open(files);
        var lines = files["Kernel/Counter.cs"].Split('\n').ToList();
        var line = lines.FindIndex(l => l.Contains("byUser.Update(", StringComparison.Ordinal));
        var character = lines[line].IndexOf("Update", StringComparison.Ordinal) + 2;

        var hover = await session.HoverAsync("Kernel/Counter.cs", line, character);
        Assert.Contains("Update", hover!.Signature);

        var help = await session.SignatureHelpAsync("Kernel/Counter.cs", line, lines[line].IndexOf(", 1", StringComparison.Ordinal) + 2);
        Assert.NotNull(help);
        Assert.Equal(1, help.ActiveParameter);
        Assert.Contains("Update", help.Signatures[help.ActiveSignature].Label);
    }
}
