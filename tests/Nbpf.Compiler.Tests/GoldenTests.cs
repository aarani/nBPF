using System.Runtime.CompilerServices;
using System.Text;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The instructions of every program of every fixture, as <c>nbpf-compiler asm</c> prints them, checked in under <c>Goldens/</c>, one file per
/// <c>[BpfObject]</c> class. A change to the compiler that changes what it emits shows up here as a diff of instructions, to be read and then recorded:
/// <c>NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests</c> rewrites the files.
/// The listing has nothing of the machine in it (the compiler reads the pinned BTF, never the running kernel's), so it is the same everywhere.
/// </summary>
public class GoldenTests
{
    private const string UpdateVariable = "NBPF_UPDATE_GOLDENS";
    private const string Regenerate = $"{UpdateVariable}=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests";

    /// <summary>How many lines of diff a failure shows: enough to read, and the rest of the changed objects are named.</summary>
    private const int DiffLines = 200;

    [Fact]
    public void Every_fixture_compiles_to_the_instructions_of_its_golden()
    {
        var compiled = Compile();
        var directory = Path.Combine(Path.GetDirectoryName(SourceFile())!, "Goldens");
        var goldens = Directory.Exists(directory)
            ? Directory.GetFiles(directory, "*.asm").Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet(StringComparer.Ordinal)
            : [];

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(UpdateVariable)))
        {
            Directory.CreateDirectory(directory);
            foreach (var stale in goldens.Where(g => !compiled.ContainsKey(g)))
                File.Delete(Path.Combine(directory, stale + ".asm"));
            foreach (var (name, listing) in compiled)
                File.WriteAllText(Path.Combine(directory, name + ".asm"), listing);
            return;
        }

        var problems = new List<string>();
        var diffs = new StringBuilder();
        var shown = 0;
        foreach (var (name, listing) in compiled)
        {
            if (!goldens.Contains(name))
            {
                problems.Add($"{name}: there is no Goldens/{name}.asm");
                continue;
            }

            var golden = File.ReadAllText(Path.Combine(directory, name + ".asm")).ReplaceLineEndings("\n");
            if (golden == listing)
                continue;

            problems.Add($"{name}: compiles to other instructions than Goldens/{name}.asm");
            if (shown >= DiffLines)
                continue;

            var diff = TextDiff.Unified(golden, listing, $"Goldens/{name}.asm", "compiled now");
            foreach (var line in diff.Take(DiffLines - shown))
                diffs.AppendLine(line);
            shown += diff.Count;
            if (shown > DiffLines)
                diffs.AppendLine("... (diff cut off)");
        }

        problems.AddRange(goldens.Where(g => !compiled.ContainsKey(g)).Order(StringComparer.Ordinal).Select(g => $"{g}: Goldens/{g}.asm is of no fixture"));
        Assert.True(problems.Count == 0,
            $"{problems.Count} golden file(s) are out of date. If the change is meant, record it with:\n  {Regenerate}\n\n{string.Join('\n', problems)}\n\n{diffs}");
    }

    /// <summary>The <c>asm</c> command's output for the fixtures, cut into one listing per object, by the class's name.</summary>
    private static SortedDictionary<string, string> Compile()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exit = Cli.Run(["asm", IlCorpus.FixturesPath], output, error);
        Assert.True(exit == 0, $"asm failed on the fixtures:\n{error}");

        var listings = new SortedDictionary<string, string>(StringComparer.Ordinal);
        string? name = null;
        var listing = new StringBuilder();

        void End()
        {
            if (name is not null)
                listings.Add(name, listing.ToString().TrimEnd('\n') + "\n");
            listing.Clear();
        }

        foreach (var line in output.ToString().ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.StartsWith("object ", StringComparison.Ordinal))
            {
                End();
                name = line.Split('.', '+', ' ')[^1];
            }

            listing.Append(line).Append('\n');
        }

        End();
        Assert.NotEmpty(listings);
        return listings;
    }

    private static string SourceFile([CallerFilePath] string path = "") => path;
}
