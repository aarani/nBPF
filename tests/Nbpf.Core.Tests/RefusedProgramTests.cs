using System.Reflection;
using System.Text.RegularExpressions;
using Nbpf.Compiler;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests.Programs;
using Xunit;
using Xunit.Abstractions;

namespace Nbpf.Core.Tests;

/// <summary>
/// Programs the running kernel refuses (docs/compiler/verifier-messages.md): the loader's exception says first the source line and why, which has to be what
/// <c>nbpf-compiler verify</c> says of the same object. The C# programs are Nbpf.Core.Tests.Programs, which the build compiles, embeds here and writes
/// skeletons for; the C one is a clang fixture. The compiler takes programs from 5.15 on, so below that only the C one runs.
/// </summary>
public class RefusedProgramTests(ITestOutputHelper output)
{
    private sealed record Verified(string File, int Line, int Column, string Advice);

    /// <summary>What <c>nbpf-compiler verify</c> reports for the object.</summary>
    private static Verified Verify(byte[] objectFile)
    {
        var path = Path.Combine(Path.GetTempPath(), $"nbpf-refused-{Guid.NewGuid():N}.bpf.o");
        try
        {
            File.WriteAllBytes(path, objectFile);
            var error = new StringWriter();
            Assert.Equal(1, Cli.Run(["verify", path], new StringWriter(), error));
            var said = Regex.Match(error.ToString(), @"^(?<file>.+)\((?<line>\d+),(?<column>\d+)\): error NBPF7\d{3}: (?<advice>.+?)\r?$", RegexOptions.Multiline);
            Assert.True(said.Success, error.ToString());
            return new(said.Groups["file"].Value, int.Parse(said.Groups["line"].Value), int.Parse(said.Groups["column"].Value), said.Groups["advice"].Value);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>The line of a source file of the tests that is marked with <paramref name="marker"/>.</summary>
    private static int MarkedLine(string source, string marker)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "nBPF.sln")))
            root = root.Parent!;
        return File.ReadAllLines(Path.Combine(root.FullName, "tests", source)).Select((text, i) => (text, line: i + 1)).Single(p => p.text.Contains(marker)).line;
    }

    /// <summary>Loads the object of <paramref name="program"/> by its type and by its skeleton, and compares both refusals with what verify says of it.</summary>
    private TException SameRefusalByBothRoutes<TException>(Type program, Action throughSkeleton) where TException : BpfException
    {
        var byType = Assert.Throws<TException>(() => BpfObject.Load(program).Dispose());
        var bySkeleton = Assert.Throws<TException>(throughSkeleton);
        var verified = Verify(EmbeddedObjects.Read(program, Assembly.GetExecutingAssembly()));
        output.WriteLine(byType.Message);

        foreach (var refused in new[] { byType, bySkeleton })
        {
            var (file, line, column, advice) = refused switch
            {
                BpfVerifierException e => (e.SourceFile, e.SourceLine, e.SourceColumn, e.Explanation),
                BpfFeatureUnsupportedException e => (e.SourceFile, e.SourceLine, e.SourceColumn, e.Explanation),
                _ => throw new InvalidOperationException(refused.GetType().Name),
            };
            Assert.Equal(verified, new Verified(file!, line!.Value, column!.Value, advice!));
            Assert.StartsWith($"{file}({line},{column}): {advice}\n", refused.Message);
        }

        Assert.EndsWith($"{program.Name}.cs", verified.File);
        Assert.Equal(MarkedLine($"Nbpf.Core.Tests.Programs/{program.Name}.cs", "// refused here"), verified.Line);
        return byType;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, MinKernel = "5.15")]
    public void A_refusal_of_the_verifier_names_the_line_of_CSharp_and_the_advice_of_verify()
    {
        var refused = SameRefusalByBothRoutes<BpfVerifierException>(typeof(RefusedLicense), () => RefusedLicenseSkeleton.Load().Dispose());

        Assert.Contains("'bpf_get_current_task' may only be called from a GPL-licensed program, and this object's license is 'Proprietary'", refused.Explanation);
        Assert.Contains(refused.VerifierLog, refused.Message);
        Assert.Equal("Run", refused.ProgramName);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, MinKernel = "5.15")]
    public void A_helper_the_kernel_does_not_give_the_program_names_the_line_of_CSharp_too()
    {
        var refused = SameRefusalByBothRoutes<BpfFeatureUnsupportedException>(typeof(RefusedHelper), () => RefusedHelperSkeleton.Load().Dispose());

        Assert.Contains("'bpf_redirect_peer' (added in Linux 5.10) cannot be called from xdp programs", refused.Explanation);
        Assert.Contains("does not support", refused.Message);
    }

    /// <summary>Loads a clang-built object that a rule has advice for: the C line, the advice in words that fit C, and what <c>verify</c> says of it too.</summary>
    private BpfVerifierException RefusedByARule(string name)
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o"));

        var refused = Assert.Throws<BpfVerifierException>(() => BpfObject.Load(bytes).Dispose());
        output.WriteLine(refused.Message);

        var line = MarkedLine($"Nbpf.Elf.Tests/Fixtures/{name}.bpf.c", "// the verifier refuses this");
        Assert.EndsWith(name + ".bpf.c", refused.SourceFile);
        Assert.Equal(line, refused.SourceLine);
        Assert.StartsWith($"{refused.SourceFile}({line},{refused.SourceColumn}): {refused.Explanation}\n", refused.Message);
        Assert.Contains("(the kernel said: ", refused.Explanation);
        // Nothing of C# or of its compiler, which wrote none of this.
        foreach (var word in new[] { "[BpfObject", "IsNull", "Packet.", "NBPF", "compiler", "--target-kernel", "report it" })
            Assert.DoesNotContain(word, refused.Explanation);
        Assert.Equal(Verify(bytes), new Verified(refused.SourceFile!, line, refused.SourceColumn!.Value, refused.Explanation!));
        return refused;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_GPL_helper_in_a_clang_object_of_another_license_says_so_in_words_that_fit_C()
    {
        var refused = RefusedByARule("refused-license");

        Assert.StartsWith("'bpf_trace_printk' may only be called from a GPL-licensed program, and this object's license is 'Proprietary'. " +
            "Give the object a GPL-compatible license (its \"license\" section), or avoid the helper", refused.Explanation);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_map_value_used_unchecked_in_a_clang_object_says_so_in_words_that_fit_C()
    {
        var refused = RefusedByARule("refused-null");

        Assert.StartsWith("a pointer that can be null is used here. Check what the lookup (or reservation) returned against null before using it", refused.Explanation);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb)]
    public void A_refused_object_of_clang_names_the_C_line_and_gives_the_kernels_reason()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "refused.bpf.o"));

        var refused = Assert.Throws<BpfVerifierException>(() => BpfObject.Load(bytes).Dispose());
        output.WriteLine(refused.Message);

        var line = MarkedLine("Nbpf.Elf.Tests/Fixtures/refused.bpf.c", "// the verifier refuses this");
        Assert.EndsWith("refused.bpf.c", refused.SourceFile);
        Assert.Equal(line, refused.SourceLine);
        Assert.StartsWith("the kernel's verifier refused the program here: ", refused.Explanation);
        Assert.Contains("should have been in", refused.Explanation); // the kernel's own words, which differ from release to release
        Assert.StartsWith($"{refused.SourceFile}({line},{refused.SourceColumn}): {refused.Explanation}\n", refused.Message);
        Assert.Contains(refused.VerifierLog, refused.Message);
        Assert.Equal(Verify(bytes), new Verified(refused.SourceFile!, line, refused.SourceColumn!.Value, refused.Explanation!));
    }
}
