using System.Runtime.CompilerServices;
using System.Text;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The instructions of every program of every fixture, as <c>nbpf-compiler asm</c> prints them, checked in under <c>Goldens/</c>, one file per
/// <c>[BpfObject]</c> class. A change to the compiler that changes what it emits shows up here as a diff of instructions, to be read and then recorded:
/// <c>NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests</c> rewrites the files.
/// The listing has nothing of the machine in it (the compiler reads the pinned BTF, never the running kernel's), so it is the same everywhere.
/// <para>Beside the listings, <c>Goldens/sizes.tsv</c> has the instruction slots and stack bytes of every program, and of clang's build of the programs
/// that have an oracle: the same command rewrites it, and a size that is not the recorded one fails the same way.</para>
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


    // ------------------------------------------------------------------ sizes

    /// <summary>The recorded sizes: one line per program, then one per function that programs call, then the oracles.</summary>
    private const string SizesFile = "sizes.tsv";

    private const string SizesHeader = """
        # How big every fixture's programs are: instruction slots (an ld_imm64 is two) and bytes of stack. Written by the compiler's tests, never by hand:
        #   NBPF_UPDATE_GOLDENS=1 dotnet test tests/Nbpf.Compiler.Tests --filter FullyQualifiedName~GoldenTests
        # The test fails when a number of this compiler's differs from what is here, so a change of size is a line of the diff to read, as a changed
        # instruction is in the .asm files beside this one.
        #
        # [programs]   a program with everything it calls: the slots of all of them, and the frames along the deepest chain of calls. The last two columns
        #              are the program of the same name in the clang oracle of the same name (tests/Nbpf.Compiler.Fixtures/Oracles), measured from its
        #              object file: its stack is the lowest offset from R10 its instructions reach. "-" where there is no oracle. clang's numbers are
        #              those of the checked-in objects and are not checked: CI builds the oracles again with its own clang.
        # [functions]  a function that programs call, alone.
        # [oracles]    every oracle object and how many programs it has.
        """;

    /// <summary>
    /// The slots and stack of every program, as <c>Goldens/sizes.tsv</c> records them, beside clang's for the programs that have an oracle. What this
    /// compiler writes must be what is recorded; the same variable as for the listings rewrites the file.
    /// </summary>
    [Fact]
    public void Every_program_has_the_size_recorded_for_it()
    {
        var path = Path.Combine(Path.GetDirectoryName(SourceFile())!, "Goldens", SizesFile);
        var measured = MeasureSizes(out var unpaired);
        Assert.True(unpaired.Count == 0, "an oracle's program has to be named as the fixture's is, so that the two are compared:\n" + string.Join('\n', unpaired));

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(UpdateVariable)))
        {
            File.WriteAllText(path, measured);
            return;
        }

        Assert.True(File.Exists(path), $"there is no Goldens/{SizesFile}. Record the sizes with:\n  {Regenerate}");
        var recorded = File.ReadAllText(path).ReplaceLineEndings("\n");
        // clang's columns are the build machine's clang's, so they are left out of the comparison.
        if (WithoutClang(recorded) == WithoutClang(measured))
            return;

        var diff = TextDiff.Unified(WithoutClang(recorded), WithoutClang(measured), $"Goldens/{SizesFile}", "compiled now");
        Assert.Fail($"the sizes of the compiled programs are not those recorded in Goldens/{SizesFile} (clang's columns left out). If the change is meant, record it with:\n" +
            $"  {Regenerate}\n\n{string.Join('\n', diff.Take(DiffLines))}");
    }

    [Fact]
    public void Every_oracle_is_measured_and_the_one_of_structures_has_no_program()
    {
        var oracles = Oracles();

        Assert.Contains("XdpDrop", oracles.Keys);
        Assert.Empty(oracles["HelperStructures"]);
        Assert.Equal(["Parse", "ParseTc"], oracles["PacketParse"].Keys);
        // clang inlines the parse that this compiler calls, and a program with calls counts what it calls.
        Assert.All(oracles.Values.SelectMany(o => o.Values), size => Assert.InRange(size.Slots, 2, 4096));
        var calls = oracles["Subprograms"]["KeepsValuesAcrossCalls"];
        Assert.True(calls.Slots > ElfFunctionSlots("Subprograms", "KeepsValuesAcrossCalls"), "the functions the program calls are counted with it");
        Assert.InRange(oracles["XdpDrop"]["Filter"].Stack, 4, 8); // the key of the one lookup
    }

    [Fact]
    public void The_stack_of_an_object_s_function_is_the_lowest_offset_from_R10_it_reaches()
    {
        static byte[] Insn(byte opcode, int dst, int src, short off, int imm)
        {
            var bytes = new byte[8];
            bytes[0] = opcode;
            bytes[1] = (byte)(dst | src << 4);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(2), off);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), imm);
            return bytes;
        }

        // *(u32 *)(r10 - 4) = 0; r2 = r10; r2 += -24; r3 = *(u64 *)(r10 - 16); r0 = 0; exit
        byte[] code =
        [
            .. Insn(0x62, 10, 0, -4, 0), .. Insn(0xBF, 2, 10, 0, 0), .. Insn(0x07, 2, 0, 0, -24), .. Insn(0x79, 3, 10, -16, 0), .. Insn(0xB7, 0, 0, 0, 0),
            .. Insn(0x95, 0, 0, 0, 0),
        ];

        Assert.Equal(24, ProgramSizes.StackOf(code));
        Assert.Equal(0, ProgramSizes.StackOf([.. Insn(0xB7, 0, 0, 0, 0), .. Insn(0x95, 0, 0, 0, 0)]));
        // An address of another register is not the frame's: r2 = r1; r2 += -24.
        Assert.Equal(0, ProgramSizes.StackOf([.. Insn(0xBF, 2, 1, 0, 0), .. Insn(0x07, 2, 0, 0, -24)]));
    }

    private static int ElfFunctionSlots(string oracle, string function)
    {
        var elf = Nbpf.Elf.ElfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", oracle + ".bpf.o")));
        return (int)(elf.Symbols.Single(s => s.Name == function).Size / 8);
    }

    /// <summary>The programs of every oracle object next to the tests, by the object's name.</summary>
    private static SortedDictionary<string, SortedDictionary<string, CodeSize>> Oracles()
    {
        var oracles = new SortedDictionary<string, SortedDictionary<string, CodeSize>>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Oracles"), "*.bpf.o"))
            oracles.Add(Path.GetFileName(file)[..^".bpf.o".Length], ProgramSizes.OfObject(File.ReadAllBytes(file)));
        return oracles;
    }

    /// <summary>The text of the sizes file for what the compiler writes now and the oracles that are there.</summary>
    /// <param name="unpaired">The programs of oracles that no fixture has under the same name.</param>
    private static string MeasureSizes(out List<string> unpaired)
    {
        var modules = ProgramSizes.CompileFixtures();
        var oracles = Oracles();
        var text = new StringBuilder();
        foreach (var line in SizesHeader.ReplaceLineEndings("\n").Split('\n'))
            text.Append(line).Append('\n');

        var programs = new HashSet<string>(StringComparer.Ordinal);
        text.Append("\n[programs]\n# program\tslots\tstack\tclang slots\tclang stack\n");
        foreach (var (name, module) in modules)
        {
            foreach (var function in module.Functions.Where(f => f.Source.Program is not null).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                var size = ProgramSizes.WithCalls(function, module);
                var program = function.Name[(function.Name.IndexOf('.') + 1)..];
                programs.Add($"{name}.{program}");
                var clang = oracles.TryGetValue(name, out var oracle) && oracle.TryGetValue(program, out var theirs) ? $"{theirs.Slots}\t{theirs.Stack}" : "-\t-";
                text.Append($"{function.Name}\t{size.Slots}\t{size.Stack}\t{clang}\n");
            }
        }

        text.Append("\n[functions]\n# function\tslots\tstack\n");
        foreach (var (_, module) in modules)
        {
            foreach (var function in module.Functions.Where(f => f.Source.Program is null).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                var size = ProgramSizes.Own(function);
                text.Append($"{function.Name}\t{size.Slots}\t{size.Stack}\n");
            }
        }

        text.Append("\n[oracles]\n# oracle\tprograms\n");
        foreach (var (name, oracle) in oracles)
            text.Append($"{name}\t{oracle.Count}\n");

        unpaired = oracles.SelectMany(o => o.Value.Keys.Select(p => $"{o.Key}.{p}")).Where(p => !programs.Contains(p)).ToList();
        return text.ToString();
    }

    /// <summary>The sizes file with the two columns of clang taken off the program lines.</summary>
    private static string WithoutClang(string sizes)
    {
        var kept = new StringBuilder();
        var inPrograms = false;
        foreach (var line in sizes.Split('\n'))
        {
            if (line.StartsWith('['))
                inPrograms = line == "[programs]";
            var fields = line.Split('\t');
            kept.Append(inPrograms && fields.Length == 5 && !line.StartsWith('#') ? string.Join('\t', fields[..3]) : line).Append('\n');
        }

        return kept.ToString();
    }

    private static string SourceFile([CallerFilePath] string path = "") => path;
}
