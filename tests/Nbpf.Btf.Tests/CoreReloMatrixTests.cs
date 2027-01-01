using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Core.Insns;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Btf.Tests;

/// <summary>
/// The CO-RE portability matrix (docs/testing/testing-strategy.md): every relocation of every clang-built fixture, resolved and patched as the loader does it against the BTF of
/// the distribution kernels in <c>eng/btf-matrix.tsv</c>, without loading anything. One that cannot be satisfied on a kernel, so that its instruction is
/// poisoned or its value is that of a type the kernel does not have, has to be listed in <c>eng/btf-matrix-expected-failures.txt</c> with the reason, and one
/// listed there has to fail. <c>eng/fetch-btf-matrix.sh</c> downloads the BTF; without it the matrix is skipped, unless <c>NBPF_BTF_MATRIX_REQUIRED</c> is set.
/// </summary>
public class CoreReloMatrixTests
{
    private const string Btf = "artifacts/btf-matrix";

    private static readonly string Root = FindRoot();

    private sealed record Kernel(string Name, Version Release);

    private sealed record Expected(string Object, string Relocation, string Kernels, string Reason)
    {
        /// <summary>Whether this is about the kernel: <c>*</c> is all, and otherwise a list of names and of releases such as <c>&lt;5.14</c> and <c>&gt;=6.1</c>.</summary>
        public bool Covers(Kernel kernel) => Kernels.Split(',').Any(k =>
            k == "*" || k == kernel.Name
            || (k.StartsWith("<", StringComparison.Ordinal) && kernel.Release < Version.Parse(k[1..]))
            || (k.StartsWith(">=", StringComparison.Ordinal) && kernel.Release >= Version.Parse(k[2..])));
    }

    public static TheoryData<string> KernelNames => new(ReadKernels().Select(k => k.Name));

    [MatrixTheory]
    [MemberData(nameof(KernelNames))]
    public void Every_relocation_resolves_or_is_an_expected_failure(string name)
    {
        var kernel = ReadKernels().Single(k => k.Name == name);
        var target = BtfReader.Read(File.ReadAllBytes(Path.Combine(Root, Btf, name + ".btf")));
        var expected = ReadExpected().Where(e => e.Covers(kernel)).ToList();
        var report = new StringBuilder();
        var resolved = 0;

        foreach (var path in Objects())
        {
            var failures = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var all = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (relocation, failure) in Resolve(File.ReadAllBytes(Path.Combine(Root, path)), target))
            {
                resolved++;
                all.Add(relocation);
                if (failure is not null)
                    failures[relocation] = failure;
            }

            var listed = expected.Where(e => e.Object == path).Select(e => e.Relocation).ToHashSet(StringComparer.Ordinal);
            foreach (var (relocation, failure) in failures)
                if (!listed.Contains(relocation))
                    report.AppendLine($"{path} {relocation}: {failure}");
            foreach (var relocation in listed.Where(r => all.Contains(r) && !failures.ContainsKey(r)))
                report.AppendLine($"{path} {relocation}: listed as an expected failure on this kernel, and resolves");
        }

        Assert.True(resolved > 0, "no fixture has a CO-RE relocation: nothing was resolved");
        Assert.True(report.Length == 0, $"against {name} (Linux {kernel.Release}), see eng/btf-matrix-expected-failures.txt:{Environment.NewLine}{report}");
    }

    [Fact]
    public void Every_expected_failure_is_about_a_relocation_of_a_fixture_and_a_kernel_of_the_matrix()
    {
        var kernels = ReadKernels();
        var target = BtfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "vmlinux-6.8.0-31-generic.min.btf")));
        var relocations = Objects()
            .SelectMany(path => Resolve(File.ReadAllBytes(Path.Combine(Root, path)), target).Select(r => (path, r.Relocation)))
            .ToHashSet();

        Assert.All(ReadExpected(), e =>
        {
            // The objects of tests/Interop are built in CI only, against the runner's kernel, and are not here to be looked in.
            Assert.True(e.Object.StartsWith("artifacts/", StringComparison.Ordinal) || relocations.Contains((e.Object, e.Relocation)),
                $"{e.Object} has no relocation {e.Relocation}");
            Assert.True(kernels.Any(e.Covers), $"'{e.Kernels}' is no kernel of the matrix");
            Assert.NotEmpty(e.Reason);
        });
    }

    [Fact]
    public void The_matrix_has_a_kernel_of_every_supported_series()
    {
        // The table of KERNELS.md: its first column lists the series.
        var series = File.ReadLines(Path.Combine(Root, "KERNELS.md"))
            .Where(line => line.StartsWith("| ", StringComparison.Ordinal) && char.IsAsciiDigit(line[2]))
            .SelectMany(line => line.Split('|')[1].Split(',', StringSplitOptions.TrimEntries))
            .Select(Version.Parse)
            .ToList();
        var matrix = ReadKernels().Select(k => k.Release).ToHashSet();

        Assert.NotEmpty(series);
        Assert.All(series, s => Assert.Contains(s, matrix));
    }

    /// <summary>Each relocation of the object by name, and why the kernel cannot satisfy it, or null.</summary>
    private static IEnumerable<(string Relocation, string? Failure)> Resolve(byte[] objectFile, IBtfTypeGraph target)
    {
        var elf = ElfReader.Read(objectFile);
        if (elf.FindSection(".BTF.ext") is not { } extSection)
            yield break;

        var rawBtf = elf.FindSection(".BTF")!.Data;
        var local = BtfReader.Read(rawBtf);
        var resolver = new CoreReloResolver();
        foreach (var group in BtfExtReader.Read(extSection.Data, rawBtf).CoreRelos)
        {
            var section = elf.FindSection(group.SectionName)!;
            foreach (var relo in group.Records)
                yield return (Name(relo, local), Apply(resolver, relo, local, target, section));
        }
    }

    private static string? Apply(CoreReloResolver resolver, BtfCoreRelo relo, IBtfTypeGraph local, IBtfTypeGraph target, IElfSection section)
    {
        var insns = MemoryMarshal.Cast<byte, BpfInsn>(section.Data.AsSpan()).ToArray();
        var index = (int)(relo.InsnByteOffset / 8);
        CoreReloResult result;
        try
        {
            result = resolver.Resolve(relo, local, target);
            CoreRelocator.Patch(insns, index, result);
        }
        catch (Exception broken) when (broken is CoreReloException or InvalidDataException)
        {
            return $"{relo.Kind}: {broken.Message}";
        }

        if (insns[index].Equals(Asm.CallHelper(CoreRelocator.PoisonCallImm)))
            return result.PoisonAccess
                ? $"{relo.Kind}: the field is {result.NewSize} bytes here and {result.OldSize} in the object, and an access cannot be resized, so it is poisoned"
                : $"{relo.Kind}: the kernel has no such thing, so the instruction is poisoned";
        // A type that is not there is not poisoned, it reads as 0.
        return relo.Kind is BtfCoreReloKind.TypeSize or BtfCoreReloKind.TypeIdTarget && result.NewValue == 0
            ? $"{relo.Kind}: the kernel has no such type, so the value is 0"
            : null;
    }

    /// <summary>What a relocation is about, in names: <c>task_struct.comm[1]</c>, <c>bpf_map_type::BPF_MAP_TYPE_RINGBUF</c> or a type's name.</summary>
    private static string Name(BtfCoreRelo relo, IBtfTypeGraph local)
    {
        Assert.True(local.TryGetType((int)relo.TypeId, out var type));
        var name = new StringBuilder(type!.Name);
        var spec = relo.AccessString.Split(':').Select(int.Parse).ToArray();
        IBtfType? current = Strip(type);
        if (relo.Kind is BtfCoreReloKind.EnumValExists or BtfCoreReloKind.EnumValValue)
            return name.Append("::").Append(current is IBtfEnum narrow ? narrow.Values[spec[0]].Name : ((IBtfEnum64)current!).Values[spec[0]].Name).ToString();

        if (spec[0] != 0)
            name.Append($"[{spec[0]}]");
        foreach (var step in spec.Skip(1))
        {
            if (current is IBtfArray array)
            {
                name.Append($"[{step}]");
                current = Strip(array.ElementType);
                continue;
            }

            var member = current is IBtfStruct structure ? structure.Members[step] : ((IBtfUnion)current!).Members[step];
            if (member.Name.Length > 0)
                name.Append('.').Append(member.Name);
            current = Strip(member.Type);
        }

        return name.ToString();
    }

    private static IBtfType? Strip(IBtfType? type)
    {
        while (true)
        {
            switch (type)
            {
                case IBtfTypedef typedef: type = typedef.Target; break;
                case IBtfQualifier qualifier: type = qualifier.Target; break;
                case IBtfTypeTag tag: type = tag.Target; break;
                default: return type;
            }
        }
    }

    /// <summary>The clang-built objects of the tests, from the repository's root: the checked-in ones, and those of <c>NBPF_MATRIX_OBJECTS</c>.</summary>
    private static IEnumerable<string> Objects()
    {
        string[] directories = ["tests/Nbpf.Elf.Tests/Fixtures", "tests/Nbpf.Compiler.Fixtures/Oracles"];
        if (Environment.GetEnvironmentVariable("NBPF_MATRIX_OBJECTS") is { Length: > 0 } built)
            directories = [.. directories, built];

        return directories
            .SelectMany(directory => Directory.GetFiles(Path.Combine(Root, directory), "*.bpf.o"))
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);
    }

    private static List<Kernel> ReadKernels() =>
        Lines("eng/btf-matrix.tsv").Select(words => new Kernel(words[0], Version.Parse(words[1]))).ToList();

    private static List<Expected> ReadExpected() =>
        Lines("eng/btf-matrix-expected-failures.txt").Select(words => new Expected(words[0], words[1], words[2], string.Join(' ', words[3..]))).ToList();

    /// <summary>The lines of a table of the repository that are not comments, split at white space.</summary>
    private static IEnumerable<string[]> Lines(string path) =>
        File.ReadLines(Path.Combine(Root, path))
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent ?? throw new InvalidOperationException("the tests are not in the repository");
        return directory.FullName;
    }

    /// <summary>A theory that needs the downloaded BTF.</summary>
    private sealed class MatrixTheoryAttribute : TheoryAttribute
    {
        public MatrixTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("NBPF_BTF_MATRIX_REQUIRED") != "1" && !Directory.Exists(Path.Combine(Root, Btf)))
                Skip = "run eng/fetch-btf-matrix.sh to download the kernels' BTF";
        }
    }
}
