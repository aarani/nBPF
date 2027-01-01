using System.Text;
using Nbpf.Btf;
using Nbpf.Compiler.Verify;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What the loader puts on the exception of a refused load (COMPILER.md, M12), on compiled C# objects and logs as the kernels write them, so that it is
/// checked on any machine. Nbpf.Core.Tests has the same with a kernel that refuses.
/// </summary>
public class LoaderExplanationTests
{
    private const string Release = "6.8.12-nbpf";

    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    private static readonly Lazy<(byte[] Object, LinkedProgram Program, int Call)> Refused = new(() =>
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-explain-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Equal(0, Cli.Run(["obj", NegativePath, "--out", directory, "--type", "RefusedHelper", "--no-helper-check"], new StringWriter(), new StringWriter()));
            var bytes = File.ReadAllBytes(Path.Combine(directory, "RefusedHelper.bpf.o"));
            var elf = ElfReader.Read(bytes);
            var btf = BtfReader.Read(elf.FindSection(".BTF")!.Data);
            var fds = BpfMapPlanner.Plan(elf, btf).Select((spec, i) => (spec.Name, Fd: 100 + i)).ToDictionary(p => p.Name, p => p.Fd);
            var program = Assert.Single(BpfLinker.Link(elf, fds));
            var call = Array.FindIndex(program.Insns, i => i.OpCode == 0x85 && i.Imm == 155);
            return (bytes, program, call);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    });

    private static string LogAt(int insn, string reason) =>
        $"func#0 @0\n0: R1=ctx() R10=fp0\n{insn}: (85) call bpf_redirect_peer#155\n{reason}\nprocessed {insn + 1} insns (limit 1000000)\n";

    private static string RefusedLog => LogAt(Refused.Value.Call, "unknown func bpf_redirect_peer#155");

    /// <summary>What <see cref="BpfObject.Load(byte[], BpfLoadOptions?)"/> does with a refusal.</summary>
    private static BpfVerifierException Loaded(string log, byte[]? objectFile = null, IReadOnlyList<BpfInsnSegment>? segments = null, int errno = 13)
    {
        var exception = new BpfVerifierException(log, errno) { ProgramName = Refused.Value.Program.Name, Segments = segments ?? Refused.Value.Program.Segments };
        exception.Explain(VerifierRefusals.TryExplain(exception, log, exception.Segments, objectFile ?? Refused.Value.Object, Release));
        return exception;
    }

    private static string Root()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "nBPF.sln")))
            root = root.Parent!;
        return root.FullName;
    }

    private static int MarkedLine()
    {
        var path = Path.Combine(Root(), "tests", "Nbpf.Compiler.NegativeFixtures", "RefusedHelper.cs");
        return File.ReadAllLines(path).Select((text, i) => (text, line: i + 1)).Single(p => p.text.Contains("// verifier NBPF7002")).line;
    }

    [Fact]
    public void The_message_begins_with_the_line_and_the_advice_of_verify_and_keeps_the_log()
    {
        var exception = Loaded(RefusedLog);
        var diagnostic = VerifierDiagnostics.Translate(exception, Refused.Value.Object, Release)!;
        var location = diagnostic.Location!.Value;

        Assert.EndsWith("RefusedHelper.cs", exception.SourceFile);
        Assert.Equal(MarkedLine(), exception.SourceLine);
        Assert.Equal((location.File, location.Line, location.Column), (exception.SourceFile!, exception.SourceLine!.Value, exception.SourceColumn!.Value));
        Assert.Equal(diagnostic.Message, exception.Explanation);
        Assert.Contains("'bpf_redirect_peer' (added in Linux 5.10) cannot be called from xdp programs", exception.Explanation);
        Assert.StartsWith($"{location.File}({location.Line},{location.Column}): {exception.Explanation}\nThe BPF verifier rejected the program.", exception.Message);
        Assert.Contains(RefusedLog, exception.Message);
        Assert.Equal(RefusedLog, exception.VerifierLog);
    }

    [Fact]
    public void An_object_clang_built_has_its_C_line_and_the_kernels_reason()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "refused.bpf.o"));
        var program = Assert.Single(BpfLinker.Link(ElfReader.Read(bytes), new Dictionary<string, int>()));
        const string log = "func#0 @0\n0: R1=ctx() R10=fp0\n0: (b7) r0 = 4                       ; R0_w=4\n1: (95) exit\n" +
            "At program exit the register R0 has smin=4 smax=4 should have been in [0, 1]\nprocessed 2 insns (limit 1000000)\n";

        var exception = Loaded(log, bytes, program.Segments);

        var source = File.ReadAllLines(Path.Combine(Root(), "tests", "Nbpf.Elf.Tests", "Fixtures", "refused.bpf.c"));
        var line = Array.FindIndex(source, text => text.Contains("// the verifier refuses this", StringComparison.Ordinal)) + 1;
        Assert.EndsWith("refused.bpf.c", exception.SourceFile);
        Assert.Equal(line, exception.SourceLine);
        Assert.Equal("the kernel's verifier refused the program here: At program exit the register R0 has smin=4 smax=4 should have been in [0, 1].", exception.Explanation);
        Assert.StartsWith($"{exception.SourceFile}({line},{exception.SourceColumn}): {exception.Explanation}\n", exception.Message);
        Assert.Contains(log, exception.Message);
    }

    [Fact]
    public void A_missing_helper_and_a_program_too_large_are_headed_the_same_way_and_keep_what_they_said()
    {
        var segments = Refused.Value.Program.Segments;

        var missing = new BpfFeatureUnsupportedException("bpf_redirect_peer", "5.10", 22) { VerifierLog = RefusedLog, ProgramName = "Run", Segments = segments };
        var said = missing.Message;
        missing.Explain(VerifierRefusals.TryExplain(missing, missing.VerifierLog, segments, Refused.Value.Object, Release));
        Assert.Equal(MarkedLine(), missing.SourceLine);
        Assert.Equal($"{missing.SourceFile}({missing.SourceLine},{missing.SourceColumn}): {missing.Explanation}\n{said}", missing.Message);

        // The end of a long walk: the last instruction it looked at, and no reason.
        var tooLarge = new BpfProgramTooLargeException(20, 7, $"{Refused.Value.Call}: (85) call bpf_redirect_peer#155\n") { ProgramName = "Run", Segments = segments };
        said = tooLarge.Message;
        tooLarge.Explain(VerifierRefusals.TryExplain(tooLarge, tooLarge.VerifierLog, segments, Refused.Value.Object, Release));
        Assert.Contains("the verifier gave up here", tooLarge.Explanation);
        Assert.Equal($"{tooLarge.SourceFile}({tooLarge.SourceLine},{tooLarge.SourceColumn}): {tooLarge.Explanation}\n{said}", tooLarge.Message);
    }

    [Fact]
    public void An_exception_that_was_not_explained_says_what_it_did_before()
    {
        var exception = new BpfVerifierException("0: (95) exit\nR0 !read_ok\n", 13);

        Assert.Equal("The BPF verifier rejected the program.\n--- verifier log ---\n0: (95) exit\nR0 !read_ok\n", exception.Message);
        Assert.Null(exception.Explanation);
        Assert.Null(exception.SourceFile);
        Assert.Null(exception.SourceLine);
        Assert.Null(VerifierRefusals.TryExplain(new BpfProgramTooLargeException(5000, 7), "", [], Refused.Value.Object, Release));
    }

    [Theory]
    [InlineData(".BTF.ext")] // no line info
    [InlineData(".BTF")]     // nothing to read it with
    public void An_object_with_no_line_info_has_the_reason_and_the_log_and_no_line(string section)
    {
        // The section under another name of the same length, which leaves it out.
        var bytes = Refused.Value.Object.ToArray();
        var name = Encoding.ASCII.GetBytes(section + "\0");
        var at = bytes.AsSpan().IndexOf(name);
        Assert.True(at >= 0);
        bytes[at + 1] = (byte)'X';

        var exception = Loaded(RefusedLog, bytes);

        Assert.Null(exception.SourceFile);
        Assert.Null(exception.SourceLine);
        Assert.StartsWith($"In program '{Refused.Value.Program.Name}': 'bpf_redirect_peer'", exception.Message);
        Assert.Contains("(the kernel said: unknown func bpf_redirect_peer#155)", exception.Explanation);
        Assert.Contains(RefusedLog, exception.Message);
    }

    [Fact]
    public void An_object_that_cannot_be_read_again_leaves_the_reason_and_the_log()
    {
        var exception = Loaded(RefusedLog, [1, 2, 3]);

        Assert.Null(exception.SourceFile);
        Assert.Contains("unknown func bpf_redirect_peer#155", exception.Explanation);
        Assert.Contains(RefusedLog, exception.Message);
    }

    [Fact]
    public void A_log_that_is_cut_off_has_the_line_of_the_last_instruction_it_got_to()
    {
        var log = LogAt(Refused.Value.Call, "unknown func bpf_redirect_peer#155");
        var exception = Loaded(log[..log.IndexOf("call", StringComparison.Ordinal)] + "ca");

        Assert.Equal(MarkedLine(), exception.SourceLine);
        Assert.Contains("the kernel's verifier refused the program here: no reason in its log", exception.Explanation);
        Assert.Contains(exception.VerifierLog, exception.Message);
    }

    [Fact]
    public void A_rule_that_throws_leaves_the_kernels_reason_at_the_line()
    {
        // A helper number that does not fit an int.
        var exception = Loaded(LogAt(Refused.Value.Call, "invalid func unknown#99999999999999999999"));

        Assert.Equal(MarkedLine(), exception.SourceLine);
        Assert.Equal("the kernel's verifier refused the program here: invalid func unknown#99999999999999999999.", exception.Explanation);
    }

    [Fact]
    public void A_log_that_cannot_be_parsed_leaves_the_refusal_as_it_was()
    {
        // An instruction number that does not fit an int.
        var log = "99999999999999999999: (95) exit\nR0 !read_ok\n";
        var exception = Loaded(log);

        Assert.Null(exception.Explanation);
        Assert.Equal($"The BPF verifier rejected the program.\n--- verifier log ---\n{log}", exception.Message);
    }

    [Fact]
    public void A_relocation_the_kernel_could_not_make_is_not_reported_as_a_helper()
    {
        var exception = Loaded(LogAt(Refused.Value.Call, $"invalid func unknown#{CoreRelocator.PoisonCallImm}"));

        Assert.StartsWith($"this uses a kernel type, field or enum value that {Release} does not have", exception.Explanation);
        Assert.Equal(MarkedLine(), exception.SourceLine);
        Assert.Equal(exception.Explanation, VerifierDiagnostics.Translate(exception, Refused.Value.Object, Release)!.Message);
    }

    [Fact]
    public void Per_CPU_global_data_a_kernel_cannot_hold_is_not_reported_as_a_helper()
    {
        var exception = Loaded(LogAt(Refused.Value.Call, $"invalid func unknown#{BpfLinker.NotCreatedMapLoad}"));

        Assert.StartsWith($"this uses per-CPU global data (a .percpu variable), which needs Linux 7.3, and {Release} cannot hold it", exception.Explanation);
    }
}
