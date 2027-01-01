using System.Text;
using Nbpf.Btf;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The differential oracle (docs/testing/testing-strategy.md): every clang-built object of the tests, relocated by libbpf and by nBPF against the same BTF, must come out as the
/// same instructions, and so must those with CO-RE relocations against the BTF of every kernel of the portability matrix. <c>eng/interop-libbpf-oracle.sh</c> has libbpf relocate them (tests/Interop/libbpf-relocate.c) and writes what it did to the directory
/// <c>NBPF_ORACLE_DIR</c> names; this relocates the same objects with the loader's own steps, stopping short of making a map or loading a program. Without
/// that variable the test does nothing, unless <c>NBPF_ORACLE_REQUIRED</c> says it has to.
/// </summary>
public class LibbpfOracleTests
{
    private sealed record Program(string Section, List<string> Instructions);

    /// <summary>One object as one engine relocated it: its programs, or why it has none.</summary>
    private sealed class Relocated
    {
        public string? Error { get; set; }
        public bool HasCoreRelocations { get; set; }
        public SortedDictionary<string, Program> Programs { get; } = new(StringComparer.Ordinal);
    }

    [Fact]
    public void Every_clang_built_object_is_relocated_as_libbpf_relocates_it()
    {
        if (Environment.GetEnvironmentVariable("NBPF_ORACLE_DIR") is not { } dumps)
        {
            Assert.False(Environment.GetEnvironmentVariable("NBPF_ORACLE_REQUIRED") == "1", "NBPF_ORACLE_REQUIRED is set but NBPF_ORACLE_DIR is not: there is nothing to compare with");
            return;
        }

        var root = Environment.GetEnvironmentVariable("NBPF_ORACLE_ROOT") ?? Directory.GetCurrentDirectory();
        var expected = ReadExpected(Path.Combine(root, "eng", "oracle-expected-differences.txt"));
        var seen = new HashSet<(string, string)>();
        var report = new StringBuilder();
        var compared = 0;
        var unlisted = 0;
        var withCore = new HashSet<string>(StringComparer.Ordinal);

        // The pinned BTF first: it has every object, and says which of them the other kernels have to be asked about.
        var files = Directory.GetFiles(dumps, "*.libbpf.txt").OrderBy(f => Path.GetFileName(f) != Pinned).ThenBy(f => f, StringComparer.Ordinal).ToList();
        Assert.Equal(Pinned, Path.GetFileName(files.FirstOrDefault()));
        foreach (var dump in files)
        {
            var (btfPath, objects) = Parse(File.ReadLines(dump));
            var target = BtfReader.Read(File.ReadAllBytes(Path.Combine(root, btfPath)));
            foreach (var missing in withCore.Except(objects.Select(o => o.Path)).ToList())
                report.AppendLine().AppendLine($"{missing} has CO-RE relocations and was not relocated against {Path.GetFileName(btfPath)}: add it to the list in eng/interop-libbpf-oracle.sh.");
            foreach (var (path, theirs) in objects)
            {
                var ours = Relocate(File.ReadAllBytes(Path.Combine(root, path)), target);
                if (ours.HasCoreRelocations)
                    withCore.Add(path);
                foreach (var (program, difference) in Compare(theirs, ours))
                {
                    var listed = new[] { (path, program), (path, "*") }.Where(expected.ContainsKey).ToList();
                    seen.UnionWith(listed);
                    // A systematic difference shows in every object against every kernel: the message stays readable.
                    if (listed.Count == 0 && ++unlisted <= 20)
                        report.AppendLine().AppendLine($"{path}, program {program}, against {Path.GetFileName(btfPath)}:").Append(difference);
                }
                compared += theirs.Programs.Count;
            }
        }

        Assert.True(compared > 0, $"no program in {dumps}: nothing was compared");
        if (unlisted > 20)
            report.AppendLine().AppendLine($"... and {unlisted - 20} more.");
        foreach (var (path, program) in expected.Keys.Where(k => !seen.Contains(k)))
            report.AppendLine().AppendLine($"{path} {program}: listed in eng/oracle-expected-differences.txt ({expected[(path, program)]}), and no longer differs: remove the line.");
        Assert.True(report.Length == 0, $"libbpf and nBPF relocate differently:{report}");
    }

    /// <summary>The dump against the pinned BTF, of every object; the others are of the kernels of the portability matrix.</summary>
    private const string Pinned = "pinned.libbpf.txt";

    /// <summary>The differences the file lists: <c>object program #issue why</c>, where the program may be <c>*</c> for all of an object.</summary>
    private static Dictionary<(string Object, string Program), string> ReadExpected(string path)
    {
        var expected = new Dictionary<(string, string), string>();
        foreach (var line in File.ReadLines(path).Where(l => l.Length > 0 && !l.StartsWith('#')))
        {
            var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            Assert.True(parts.Length == 3 && parts[2].StartsWith('#'), $"{path}: '{line}' is not 'object program #issue why'");
            expected.Add((parts[0], parts[1]), parts[2]);
        }
        return expected;
    }

    /// <summary>What the libbpf side wrote; see tests/Interop/libbpf-relocate.c for the format.</summary>
    private static (string Btf, List<(string Path, Relocated Object)> Objects) Parse(IEnumerable<string> lines)
    {
        string? btf = null;
        var objects = new List<(string, Relocated)>();
        Program? program = null;
        foreach (var line in lines)
        {
            var words = line.Split(' ', 2);
            switch (words[0])
            {
                case "btf":
                    btf = words[1];
                    break;
                case "object":
                    objects.Add((words[1], new Relocated()));
                    program = null;
                    break;
                case "error":
                    objects[^1].Item2.Error = words[1];
                    break;
                case "program":
                    var named = words[1].Split(' ', 2);
                    program = new Program(named[1], []);
                    objects[^1].Item2.Programs.Add(named[0], program);
                    break;
                default:
                    (program ?? throw new InvalidDataException($"An instruction outside a program: {line}")).Instructions.Add(line);
                    break;
            }
        }

        return (btf ?? throw new InvalidDataException("The dump names no BTF."), objects);
    }

    /// <summary>The loader's steps as <see cref="BpfObject.Load(byte[], BpfLoadOptions?)"/> takes them, with made-up file descriptors for the maps.</summary>
    private static Relocated Relocate(byte[] bytes, IBtfTypeGraph target)
    {
        var relocated = new Relocated();
        try
        {
            // The externs against the running kernel and its modules, as libbpf resolves them; CO-RE against the BTF given, and no module's.
            using var kernel = KernelTypes.Running(KernelFeatures.Running);
            var opened = BpfObject.Open(bytes, new BpfLoadOptions { TargetBtf = target }, kernel);
            relocated.HasCoreRelocations = opened.ExtInfo is { CoreRelos.Count: > 0 };
            var specs = BpfMapPlanner.Plan(opened.Elf, opened.Btf);
            var names = specs.Select(s => s.Name).Concat(opened.Externs.Config is null ? [] : [".kconfig"]).ToList();
            var fds = names.Select((name, i) => (name, fd: 1000 + i)).ToDictionary(m => m.name, m => m.fd);
            var maps = fds.ToDictionary(m => m.Value, m => m.Key);

            ArenaPlace? arena = null;
            foreach (var spec in specs)
                if (spec.ArenaData is { } data)
                    arena = new ArenaPlace(fds[spec.Name], (long)BpfObject.ArenaDataOffset(spec.MaxEntries * (ulong)Environment.SystemPageSize, (ulong)data.Length));

            foreach (var linked in BpfLinker.Link(opened.Elf, fds, opened.Externs, arena))
            {
                HelperFallbacks.Apply(linked.Type, linked.Insns, KernelFeatures.Running);
                relocated.Programs.Add(linked.Name, new Program(linked.SectionName, linked.Insns.Select(i => Format(i, maps)).ToList()));
            }
        }
        catch (Exception refused)
        {
            relocated.Error = $"{refused.GetType().Name}: {refused.Message}";
        }

        return relocated;
    }

    private static string Format(BpfInsn insn, Dictionary<int, string> maps)
    {
        var source = (byte)insn.Src;
        var imm = insn.OpCode == Asm.LdImm64OpCode && (source == Asm.PseudoMapFd || source == Asm.PseudoMapValue) && maps.TryGetValue(insn.Imm, out var map)
            ? "map:" + map
            // The call that is left where a CO-RE relocation cannot be satisfied, or where a weak kfunc is missing.
            : insn.OpCode == Asm.CallOpCode && source == 0 && insn.Imm == CoreRelocator.PoisonCallImm ? "poisoned"
            : insn.Imm.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $"{insn.OpCode:x2} r{(byte)insn.Dst} r{source} {insn.Offset} {imm}";
    }

    private static IEnumerable<(string Program, string Difference)> Compare(Relocated libbpf, Relocated nbpf)
    {
        // A relocation that means two things on a kernel is refused by both, which agrees.
        if (libbpf.Error?.Contains("relo", StringComparison.Ordinal) == true && nbpf.Error?.StartsWith(nameof(CoreReloException), StringComparison.Ordinal) == true)
            yield break;

        if (libbpf.Error is not null || nbpf.Error is not null)
        {
            yield return ("*", $"  libbpf: {libbpf.Error ?? "relocates it"}\n  nBPF:   {nbpf.Error ?? "relocates it"}\n");
            yield break;
        }

        foreach (var name in libbpf.Programs.Keys.Union(nbpf.Programs.Keys).Order(StringComparer.Ordinal))
        {
            var theirs = libbpf.Programs.GetValueOrDefault(name);
            var ours = nbpf.Programs.GetValueOrDefault(name);
            if (theirs is null || ours is null)
                yield return (name, $"  only {(theirs is null ? "nBPF" : "libbpf")} has this program\n");
            else if (theirs.Section != ours.Section)
                yield return (name, $"  section: libbpf {theirs.Section}, nBPF {ours.Section}\n");
            else if (!theirs.Instructions.SequenceEqual(ours.Instructions))
                yield return (name, Diff(theirs.Instructions, ours.Instructions));
        }
    }

    /// <summary>A unified diff of the two instruction streams: <c>-</c> libbpf's, <c>+</c> nBPF's, each with its index in its own stream.</summary>
    private static string Diff(List<string> libbpf, List<string> nbpf)
    {
        const int Context = 2, Limit = 60;

        // The longest common subsequence of the two, from their ends.
        var common = new int[libbpf.Count + 1, nbpf.Count + 1];
        for (var i = libbpf.Count - 1; i >= 0; i--)
            for (var j = nbpf.Count - 1; j >= 0; j--)
                common[i, j] = libbpf[i] == nbpf[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);

        var lines = new List<(char Mark, int Index, string Text)>();
        for (int i = 0, j = 0; i < libbpf.Count || j < nbpf.Count;)
        {
            if (i < libbpf.Count && j < nbpf.Count && libbpf[i] == nbpf[j])
            {
                lines.Add((' ', i, libbpf[i]));
                i++;
                j++;
            }
            else if (j == nbpf.Count || (i < libbpf.Count && common[i + 1, j] >= common[i, j + 1]))
            {
                lines.Add(('-', i, libbpf[i++]));
            }
            else
            {
                lines.Add(('+', j, nbpf[j++]));
            }
        }

        var near = new bool[lines.Count];
        for (var i = 0; i < lines.Count; i++)
            if (lines[i].Mark != ' ')
                for (var k = Math.Max(0, i - Context); k <= Math.Min(lines.Count - 1, i + Context); k++)
                    near[k] = true;

        var text = new StringBuilder($"  libbpf {libbpf.Count} instructions (-), nBPF {nbpf.Count} (+): index, opcode, dst, src, off, imm\n");
        var written = 0;
        for (var i = 0; i < lines.Count && written < Limit; i++)
        {
            if (!near[i])
                continue;
            if (i > 0 && !near[i - 1])
                text.Append("  ...\n");
            text.Append($"  {lines[i].Mark}{lines[i].Index,5}  {lines[i].Text}\n");
            written++;
        }
        if (written == Limit)
            text.Append("  (more)\n");
        return text.ToString();
    }
}
