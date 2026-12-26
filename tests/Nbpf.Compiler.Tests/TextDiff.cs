using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A unified diff of two texts, by lines: what a failure prints so that the change can be read without the files.</summary>
internal static class TextDiff
{
    private const int Context = 3;

    internal static List<string> Unified(string before, string after, string beforeName, string afterName)
    {
        var a = before.Split('\n');
        var b = after.Split('\n');

        // What the two start and end with is not worth a table entry: the table is quadratic in what is left.
        var head = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head])
            head++;
        var tail = 0;
        while (tail < a.Length - head && tail < b.Length - head && a[^(tail + 1)] == b[^(tail + 1)])
            tail++;

        // The length of the longest common subsequence of what follows i and j.
        var n = a.Length - head - tail;
        var m = b.Length - head - tail;
        var common = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
        for (var j = m - 1; j >= 0; j--)
            common[i, j] = a[head + i] == b[head + j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);

        // Every line of both, in order: ' ' in both, '-' only before, '+' only after; with the line number each side is at.
        var lines = new List<(char Mark, string Text, int A, int B)>();
        for (var i = 0; i < head; i++)
            lines.Add((' ', a[i], i, i));
        for (int i = 0, j = 0; i < n || j < m;)
        {
            if (i < n && j < m && a[head + i] == b[head + j])
            {
                lines.Add((' ', a[head + i], head + i, head + j));
                i++;
                j++;
            }
            else if (i < n && (j == m || common[i + 1, j] >= common[i, j + 1]))
            {
                lines.Add(('-', a[head + i], head + i, head + j));
                i++;
            }
            else
            {
                lines.Add(('+', b[head + j], head + i, head + j));
                j++;
            }
        }

        for (var i = 0; i < tail; i++)
            lines.Add((' ', a[a.Length - tail + i], a.Length - tail + i, b.Length - tail + i));

        var diff = new List<string> { $"--- {beforeName}", $"+++ {afterName}" };
        for (var at = 0; at < lines.Count; at++)
        {
            if (lines[at].Mark == ' ')
                continue;

            // A hunk goes on while the next change is within two contexts of the last.
            var start = Math.Max(at - Context, 0);
            var last = at;
            for (var next = at + 1; next < lines.Count && next - last <= 2 * Context + 1; next++)
                if (lines[next].Mark != ' ')
                    last = next;
            var end = Math.Min(last + Context + 1, lines.Count);

            var hunk = lines.GetRange(start, end - start);
            diff.Add($"@@ -{hunk[0].A + 1},{hunk.Count(l => l.Mark != '+')} +{hunk[0].B + 1},{hunk.Count(l => l.Mark != '-')} @@");
            diff.AddRange(hunk.Select(l => l.Mark + l.Text));
            at = end - 1;
        }

        return diff;
    }
}

public class TextDiffTests
{
    [Fact]
    public void Two_changes_far_apart_are_two_hunks_with_their_line_numbers()
    {
        var before = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"line {i}"));
        var after = before.Replace("line 5\n", "line five\n").Replace("line 25\n", "line 25\nextra\n");

        Assert.Equal(
            [
                "--- a", "+++ b",
                "@@ -2,7 +2,7 @@", " line 2", " line 3", " line 4", "-line 5", "+line five", " line 6", " line 7", " line 8",
                "@@ -23,6 +23,7 @@", " line 23", " line 24", " line 25", "+extra", " line 26", " line 27", " line 28",
            ],
            TextDiff.Unified(before, after, "a", "b"));
    }

    [Fact]
    public void Equal_texts_have_no_hunk() => Assert.Equal(["--- a", "+++ b"], TextDiff.Unified("x\ny\n", "x\ny\n", "a", "b"));
}
