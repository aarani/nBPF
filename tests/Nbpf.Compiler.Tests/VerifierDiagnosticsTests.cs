using Nbpf.Compiler.Verify;
using Nbpf.Core;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The kernel's refusals turned into advice at a C# line (docs/compiler/verifier-messages.md). The canned logs were captured from real
/// refusals on 6.8.12 and 6.18.64 (their wording differs, and the tests keep both); the live tests make the kernel
/// they run on refuse hand-assembled and compiled programs and check the translation of what it really says.
/// </summary>
public class VerifierDiagnosticsTests
{
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    private static readonly AdviceContext Xdp = new("xdp", "GPL", "6.8.12-nbpf");

    // ------------------------------------------------------------ the log

    [Fact]
    public void The_log_is_read_as_the_last_instruction_and_what_follows_it()
    {
        var verdict = VerifierLog.Parse("""
            0: R1=ctx() R10=fp0
            0: (7a) *(u64 *)(r10 -8) = 0          ; R10=fp0 fp-8_w=00000000
            1: (18) r1 = 0xffff3c4a7243c400       ; R1_w=map_ptr(ks=4,vs=8)
            5: (85) call bpf_map_lookup_elem#1    ; R0_w=map_value_or_null(id=1,ks=4,vs=8)
            6: (79) r0 = *(u64 *)(r0 +0)
            R0 invalid mem access 'map_value_or_null'
            processed 6 insns (limit 1000000) max_states_per_insn 0 total_states 0 peak_states 0 mark_read 0
            """);

        Assert.Equal(6, verdict.Insn);
        Assert.Equal("r0 = *(u64 *)(r0 +0)", verdict.InsnText);
        Assert.Equal(["R0 invalid mem access 'map_value_or_null'"], verdict.Reason);
    }

    [Fact]
    public void A_refusal_with_several_reason_lines_keeps_them_and_stops_at_the_state_dump()
    {
        var verdict = VerifierLog.Parse("""
            0: R1=ctx() R10=fp0
            1: (15) if r0 == 0x0 goto pc-1        ; R0=0
            infinite loop detected at insn 1
            cur state: R0=0 R1=ctx() R10=fp0
            old state: R0=P0 R1=ctx() R10=fp0
            processed 9 insns (limit 1000000) max_states_per_insn 0 total_states 1 peak_states 1 mark_read 0
            """);

        Assert.Equal(1, verdict.Insn);
        Assert.Equal(["infinite loop detected at insn 1"], verdict.Reason);
    }

    [Fact]
    public void The_source_lines_a_log_has_with_line_info_are_not_the_reason()
    {
        var verdict = VerifierLog.Parse("""
            func#0 @0
            0: R1=ctx() R10=fp0
            ; var slot = map.Lookup(0); @ NullChecks.cs:12
            0: (85) call bpf_map_lookup_elem#1    ; R0_w=map_value_or_null(id=1,ks=4,vs=8)
            ; return (uint)slot.Value; @ NullChecks.cs:13
            1: (79) r0 = *(u64 *)(r0 +0)
            R0 invalid mem access 'map_value_or_null'
            processed 2 insns (limit 1000000) max_states_per_insn 0 total_states 0 peak_states 0 mark_read 0
            """);

        Assert.Equal(1, verdict.Insn);
        Assert.Equal(["R0 invalid mem access 'map_value_or_null'"], verdict.Reason);
    }

    [Fact]
    public void A_loop_the_log_names_by_source_line_keeps_only_the_reason()
    {
        var verdict = VerifierLog.Parse("""
            12: ; while (true) @ LoopForever.cs:9
            12: (05) goto pc-1
            13: ; ; @ LoopForever.cs:9
            back-edge from insn 13 to 12
            """);

        Assert.Equal(["back-edge from insn 13 to 12"], verdict.Reason);
    }

    [Fact]
    public void The_report_that_7_3_appends_to_the_reason_is_not_part_of_it()
    {
        // As 7.3.11 gave it, which is longer: its source context and suggestion are cut here. The address in it differs from load to load.
        var verdict = VerifierLog.Parse("""
            0: R1=ctx() R10=fp0
            ; sink = Bpf.GetCurrentTask(); // refused here @ RefusedLicense.cs:14
            0: (85) call bpf_get_current_task#35
            cannot call GPL-restricted function from non-GPL compatible program

            Verification failed: Policy: Operation is not allowed

            Reason:
              The helper bpf_get_current_task#35 is not allowed: this helper is restricted to GPL-compatible
              programs.

            At:
              Run @ RefusedLicense.cs:14:9
              Instruction context:
              >>> 0 | (85) call bpf_get_current_task#35
                  1 | (bf) r1 = r0
                  2 | (18) r2 = 0xffffa16fc0d81000

            processed 1 insns (limit 1000000) max_states_per_insn 0 total_states 0 peak_states 0 mark_read 0
            """);

        Assert.Equal(0, verdict.Insn);
        Assert.Equal("call bpf_get_current_task#35", verdict.InsnText);
        Assert.Equal(["cannot call GPL-restricted function from non-GPL compatible program"], verdict.Reason);
    }

    [Fact]
    public void A_log_with_no_instruction_lines_has_no_instruction()
    {
        var verdict = VerifierLog.Parse("something went wrong\n");
        Assert.Null(verdict.Insn);
        Assert.Equal(["something went wrong"], verdict.Reason);
    }

    [Fact]
    public void The_precision_backtracking_lines_of_5_15_are_not_taken_for_the_reason()
    {
        // The end of the log of a walk that ran out of budget on 5.15.227: the last instruction, then how the verifier
        // worked back through a value's history, and no reason at all (the buffer filled first).
        var verdict = VerifierLog.Parse("""
            20: (bf) r2 = r6                      ; R2_w=scalar(id=3) R6_w=scalar()
            21: (05) goto pc-12
            last_idx 10 first_idx 14
            regs=8 stack=0 before 21: (05) goto pc-12
            regs=8 stack=0 before 20: (bf) r2 = r6
            parent didn't have regs=8 stack=0 marks
            """);

        Assert.Equal(21, verdict.Insn);
        Assert.Empty(verdict.Reason);
    }

    [Fact]
    public void An_E2BIG_is_a_loop_the_verifier_gave_up_on_whatever_the_cut_off_log_says()
    {
        var log = "20: (bf) r2 = r6\n21: (05) goto pc-12\nlast_idx 10 first_idx 14\nregs=8 stack=0 before 21: (05) goto pc-12\n";
        var exception = new BpfProgramTooLargeException(24, 7, log);
        var diagnostic = VerifierDiagnostics.Translate(exception, ObjectWriterTests.XdpDropObject.Value, "5.15.227-nbpf");

        Assert.NotNull(diagnostic);
        Assert.Equal(DiagnosticCodes.VerifierLoop, diagnostic.Code);
        Assert.Contains("the verifier gave up here", diagnostic.Message);
        Assert.Contains("E2BIG", diagnostic.Message);
        Assert.DoesNotContain("last_idx", diagnostic.Message);
    }

    [Fact]
    public void A_log_that_filled_up_on_5_15_is_taken_for_a_walk_that_was_too_long_and_its_state_dumps_are_not_the_reason()
    {
        // As 5.15.227 gave it for LoopForever: the log ends in register state and a cut-off line, and the kernel returned ENOSPC.
        var log = "21: (05) goto pc-12\nR0=map_value(id=0,off=0,ks=4,vs=8,imm=0) R1=map_value(id=0,off=0,ks=4,vs=8,imm=0) R10=fp0 fp-8_r=inv\nregs=8 stack=";
        Assert.Empty(VerifierLog.Parse(log).Reason);

        var diagnostic = VerifierDiagnostics.Translate(new BpfVerifierException(log, 28), ObjectWriterTests.XdpDropObject.Value, "5.15.227-nbpf");

        Assert.NotNull(diagnostic);
        Assert.Equal(DiagnosticCodes.VerifierLoop, diagnostic.Code);
        Assert.Contains("log filled up", diagnostic.Message);
        Assert.DoesNotContain("R0=map_value", diagnostic.Message);

        // Any other errno with the same log is only a refusal with nothing to say.
        Assert.Equal(DiagnosticCodes.VerifierRefused, VerifierDiagnostics.Translate(new BpfVerifierException(log, 13), ObjectWriterTests.XdpDropObject.Value)!.Code);
    }

    [Fact]
    public void The_too_large_exception_says_what_the_log_ended_with_and_whether_the_program_is_even_long()
    {
        var short5 = new BpfProgramTooLargeException(41, 7, "1: (b7) r0 = 0\nThe sequence of 8193 jumps is too complex.\n");
        Assert.Contains("gave up on a program of only 41 instructions", short5.Message);
        Assert.Contains("The sequence of 8193 jumps is too complex.", short5.Message);

        var long5 = new BpfProgramTooLargeException(5000, 7, "");
        Assert.Contains("refused a program of 5000 instructions as too big", long5.Message);
        Assert.Contains("The kernel gave no log", long5.Message);
    }

    // ------------------------------------------------------------ the advice, on the logs the kernels gave

    private static Advice Explain(string log, AdviceContext? context = null) => VerifierAdvice.Explain(VerifierLog.Parse(log), context ?? Xdp);

    [Theory]
    [InlineData("unknown func bpf_redirect_peer#155")]                         // 6.8
    [InlineData("program of this type cannot use helper bpf_redirect_peer#155")] // 6.18
    public void A_helper_the_program_type_cannot_call_is_named_with_where_it_can_be_called_from_on_either_wording(string reason)
    {
        var advice = Explain($"0: R1=ctx() R10=fp0\n0: (85) call bpf_redirect_peer#155\n{reason}\nprocessed 1 insns (limit 1000000)\n");

        Assert.Equal(DiagnosticCodes.VerifierHelper, advice.Code);
        Assert.Contains("'bpf_redirect_peer' (added in Linux 5.10) cannot be called from xdp programs on 6.8.12-nbpf", advice.Message);
        Assert.Contains("can be called from SchedAct, SchedCls programs", advice.Message); // the measured kernels: tc programs
    }

    [Fact]
    public void A_helper_newer_than_the_kernel_says_which_release_it_needs()
    {
        var advice = Explain("0: (85) call unknown#208\ninvalid func unknown#208\n", new AdviceContext("xdp", "GPL", "5.15.227-nbpf"));

        Assert.Equal(DiagnosticCodes.VerifierHelper, advice.Code);
        Assert.Contains("'bpf_ktime_get_tai_ns' was added in Linux 6.1, and this kernel is 5.15.227-nbpf", advice.Message);
        Assert.Contains("--target-kernel 6.1", advice.Message);
    }

    [Fact]
    public void A_helper_number_nobody_has_says_so()
    {
        var advice = Explain("0: (85) call unknown#9999\ninvalid func unknown#9999\n");
        Assert.Equal(DiagnosticCodes.VerifierHelper, advice.Code);
        Assert.Contains("helper #9999 does not exist", advice.Message);
    }

    [Fact]
    public void A_gpl_only_helper_names_the_helper_and_the_license()
    {
        var advice = Explain("0: (85) call bpf_get_current_task#35\ncannot call GPL-restricted function from non-GPL compatible program\n", new AdviceContext("xdp", "Proprietary", null));

        Assert.Equal(DiagnosticCodes.VerifierLicense, advice.Code);
        Assert.Contains("'bpf_get_current_task' may only be called from a GPL-licensed program, and this object's license is 'Proprietary'", advice.Message);
    }

    [Fact]
    public void An_unreleased_record_is_reported_where_it_was_reserved()
    {
        var log = "4: (85) call bpf_ringbuf_reserve#131\n6: (95) exit\nUnreleased reference id=2 alloc_insn=4\nprocessed 6 insns (limit 1000000)\n";
        var advice = Explain(log);
        Assert.Equal((DiagnosticCodes.VerifierReference, 4), (advice.Code, advice.Insn));

        // 6.18 says one more thing first.
        var newer = Explain("6: (95) exit\nBPF_EXIT instruction in main prog would lead to reference leak\nUnreleased reference id=2 alloc_insn=4\nprocessed 6 insns\n");
        Assert.Equal((DiagnosticCodes.VerifierReference, 4), (newer.Code, newer.Insn));
    }

    [Theory]
    [InlineData("infinite loop detected at insn 1", DiagnosticCodes.VerifierLoop)]
    [InlineData("BPF program is too large. Processed 1000001 insn", DiagnosticCodes.VerifierLoop)]
    [InlineData("The sequence of 8193 jumps is too complex.", DiagnosticCodes.VerifierLoop)] // what a loop on packet data gets, on 6.8 and 6.18
    [InlineData("invalid write to stack R10 off=-600 size=8", DiagnosticCodes.VerifierStack)]
    [InlineData("combined stack size of 2 calls is 544. Too large", DiagnosticCodes.VerifierStack)]
    [InlineData("R0 invalid mem access 'map_value_or_null'", DiagnosticCodes.VerifierNull)]
    [InlineData("R0 invalid mem access 'ringbuf_mem_or_null'", DiagnosticCodes.VerifierNull)]
    [InlineData("invalid bpf_context access off=1000 size=8", DiagnosticCodes.VerifierContext)]
    [InlineData("R2 !read_ok", DiagnosticCodes.VerifierUninitialized)]
    [InlineData("invalid access to packet, off=12 size=2, R3(id=0,off=12,r=13)", DiagnosticCodes.VerifierPacket)]
    [InlineData("something the compiler has no advice for", DiagnosticCodes.VerifierRefused)]
    public void Each_kind_of_refusal_gets_its_own_code(string reason, string code)
    {
        Assert.Equal(code, Explain($"3: (95) exit\n{reason}\nprocessed 3 insns (limit 1000000)\n").Code);
    }

    [Fact]
    public void The_kernels_own_reason_is_kept_in_the_message()
    {
        var advice = Explain("3: (95) exit\nR0 invalid mem access 'map_value_or_null'\n");
        Assert.Contains("(the kernel said: R0 invalid mem access 'map_value_or_null')", advice.Message);
    }

    // ------------------------------------------------------------ the kernel this runs on, refusing hand-assembled programs

    private static string LogOf(BpfProgType type, string license, BpfInsn[] insns)
    {
        try
        {
            using var program = BpfProgram.Load(type, insns, license);
        }
        catch (BpfVerifierException e) { return e.VerifierLog; }
        catch (BpfFeatureUnsupportedException e) { return e.VerifierLog; }
        throw new InvalidOperationException("the kernel accepted a program that is meant to be refused");
    }

    [KernelFact]
    public void The_kernel_this_runs_on_is_understood_when_it_refuses_a_program()
    {
        using var array = BpfMap<uint, ulong>.Create(BpfMapType.Array, 1);
        using var ring = BpfRingBuf<ulong>.Create(1 << 16);
        var (arrayLo, arrayHi) = Asm.LoadMapFd(Reg.R1, array.Handle.Fd);
        var (ringLo, ringHi) = Asm.LoadMapFd(Reg.R1, ring.Handle.Fd);
        var release = VerifierDiagnostics.RunningRelease();

        (string Name, BpfInsn[] Insns, string License, string Code, int? Insn)[] cases =
        [
            ("context out of range", [Asm.LoadDword(Reg.R0, Reg.R1, 1000), Asm.Exit()], "GPL", DiagnosticCodes.VerifierContext, 0),
            ("r0 never set", [Asm.Exit()], "GPL", DiagnosticCodes.VerifierUninitialized, 0),
            ("register read before set", [Asm.MovReg(Reg.R0, Reg.R2), Asm.Exit()], "GPL", DiagnosticCodes.VerifierUninitialized, 0),
            ("stack out of range", [Asm.StoreDwordImm(Reg.R10, -4096, 1), Asm.MovImm(Reg.R0, 0), Asm.Exit()], "GPL", DiagnosticCodes.VerifierStack, 0),
            ("null dereference",
                [Asm.StoreDwordImm(Reg.R10, -8, 0), arrayLo, arrayHi, Asm.MovReg(Reg.R2, Reg.R10), Asm.AddImm(Reg.R2, -8), Asm.CallHelper(1), Asm.LoadDword(Reg.R0, Reg.R0, 0), Asm.Exit()],
                "GPL", DiagnosticCodes.VerifierNull, 6),
            ("unknown helper", [Asm.CallHelper(9999), Asm.MovImm(Reg.R0, 0), Asm.Exit()], "GPL", DiagnosticCodes.VerifierHelper, 0),
            ("helper for another type", [Asm.CallHelper(155), Asm.MovImm(Reg.R0, 0), Asm.Exit()], "GPL", DiagnosticCodes.VerifierHelper, 0),
            ("unreleased record", [ringLo, ringHi, Asm.MovImm(Reg.R2, 8), Asm.MovImm(Reg.R3, 0), Asm.CallHelper(131), Asm.MovImm(Reg.R0, 0), Asm.Exit()], "GPL", DiagnosticCodes.VerifierReference, 4),
            ("an endless loop", [Asm.MovImm(Reg.R0, 0), Asm.JumpEqImm(Reg.R0, 0, -1), Asm.Exit()], "GPL", DiagnosticCodes.VerifierLoop, 1),
            ("GPL-only helper without GPL", [Asm.CallHelper(35), Asm.MovImm(Reg.R0, 0), Asm.Exit()], "Proprietary", DiagnosticCodes.VerifierLicense, 0),
        ];

        foreach (var (name, insns, license, code, insn) in cases)
        {
            var verdict = VerifierLog.Parse(LogOf(BpfProgType.Xdp, license, insns));
            var advice = VerifierAdvice.Explain(verdict, new AdviceContext("xdp", license, release));

            Assert.True(advice.Code == code, $"{name}: expected {code}, got {advice.Code}: {advice.Message}");
            Assert.True((advice.Insn ?? verdict.Insn) == insn, $"{name}: expected instruction {insn}, got {advice.Insn ?? verdict.Insn}");
        }
    }

    // ------------------------------------------------------------ compiled C# the kernel refuses, traced to its line

    private static (int Code, string Out, string Err) Verify(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(["verify", .. args], output, error);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>The line of a fixture that carries <c>// verifier NBPFnnnn</c>.</summary>
    private static int MarkedLine(string fixture, string code)
    {
        // The assembly is loaded from the test project's own bin: find the checkout from where the tests run.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "nBPF.sln")))
            root = root.Parent!;
        var path = Path.Combine(root.FullName, "tests", "Nbpf.Compiler.NegativeFixtures", fixture + ".cs");
        return File.ReadAllLines(path).Select((text, i) => (text, line: i + 1)).Single(p => p.text.Contains($"// verifier {code}")).line;
    }

    [KernelTheory]
    [InlineData("RefusedHelper", "NBPF7002", "'bpf_redirect_peer'")]
    [InlineData("RefusedLicense", "NBPF7004", "'bpf_get_current_task' may only be called from a GPL-licensed program, and this object's license is 'Proprietary'")]
    public void A_program_the_kernel_refuses_is_reported_at_the_line_that_caused_it(string type, string code, string words)
    {
        // The compiler knows about 5.15's helpers now and would refuse RefusedHelper itself; this is about the kernel's refusal.
        var (exit, _, error) = Verify(NegativePath, "--type", type, "--no-helper-check");

        Assert.Equal(1, exit);
        var line = MarkedLine(type, code);
        Assert.Matches($@"{type}\.cs\({line},\d+\): error {code}: ", error);
        Assert.Contains(words, error);
    }

    [KernelTheory]
    [InlineData("LoopUnbounded")]
    [InlineData("LoopHuge")]
    [InlineData("LoopForever")]
    public void A_loop_the_verifier_gives_up_on_is_reported_at_the_loop_when_the_compilers_check_is_off(string type)
    {
        // The compiler refuses these loops itself; with its check off the kernel is the one to say it.
        var (exit, _, error) = Verify(NegativePath, "--type", type, "--no-loop-check");

        Assert.Equal(1, exit);
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(error, $@"{type}\.cs\(\d+,\d+\): error NBPF7003: "), error);
        Assert.Contains("(the kernel said:", error);
    }

    [KernelFact]
    public void A_program_the_kernel_accepts_is_verified()
    {
        var (exit, output, error) = Verify(IlCorpus.FixturesPath, "--type", "XdpDrop");

        Assert.Equal(0, exit);
        Assert.Equal("", error);
        Assert.Contains("verified XdpDrop: 1 program(s) accepted by kernel", output);
    }

    private static string WriteObjects(string directory, string type)
    {
        Assert.Equal(0, Cli.Run(["obj", NegativePath, "--out", directory, "--type", type, "--no-helper-check"], new StringWriter(), new StringWriter()));
        return Path.Combine(directory, type + ".bpf.o");
    }

    [KernelFact]
    public void Object_files_are_verified_as_they_are_and_a_refusal_is_traced_through_their_own_line_info()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-verify-" + Guid.NewGuid().ToString("N"));
        try
        {
            var refused = WriteObjects(directory, "RefusedHelper");
            var ok = Path.Combine(directory, "Fine.bpf.o");
            File.WriteAllBytes(ok, ObjectWriterTests.XdpDropObject.Value);

            var (acceptedExit, accepted, _) = Verify(ok);
            Assert.Equal(0, acceptedExit);
            Assert.Contains("verified Fine.bpf.o: 1 program(s) accepted by kernel", accepted);

            var (exit, output, error) = Verify(ok, refused);
            Assert.Equal(1, exit);
            Assert.Contains("verified Fine.bpf.o", output); // the others are still checked
            Assert.Matches($@"RefusedHelper\.cs\({MarkedLine("RefusedHelper", "NBPF7002")},\d+\): error NBPF7002: ", error);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Verify_takes_one_assembly_or_object_files_not_a_mixture()
    {
        var (exit, _, error) = Verify(IlCorpus.FixturesPath, "Some.bpf.o");
        Assert.Equal(2, exit);
        Assert.Contains("one assembly, or any number of .bpf.o object files, not both", error);
    }

    [Fact]
    public void Verify_needs_Linux_and_an_assembly()
    {
        Assert.Equal(2, Verify().Code);
        if (!OperatingSystem.IsLinux())
            Assert.Contains("needs Linux", Verify(IlCorpus.FixturesPath).Err);
    }
}
