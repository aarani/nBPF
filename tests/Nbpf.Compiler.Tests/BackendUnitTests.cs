using System.Buffers.Binary;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.Insns;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The backend's small parts, each checked on its own.</summary>
public class BackendUnitTests
{
    // ------------------------------------------------------------ the disassembler against llvm-objdump

    private static readonly string[][] ObjdumpForms = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Machine", "objdump-forms.txt"))
        .Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).ToArray();

    [Fact]
    public void The_disassembler_prints_what_llvm_objdump_prints_for_the_same_bytes()
    {
        Assert.True(ObjdumpForms.Length > 200, "the table of encodings was not read");
        foreach (var form in ObjdumpForms)
        {
            var bytes = Convert.FromHexString(form[0].Replace(" ", ""));
            BpfInsn At(int slot) => new(bytes[slot * 8], (Reg)(bytes[slot * 8 + 1] & 0xF), (Reg)(bytes[slot * 8 + 1] >> 4),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(slot * 8 + 2)), BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(slot * 8 + 4)));

            var text = Disassembler.Format(At(0), 0, bytes.Length > 8 ? At(1) : default);

            Assert.Equal(form[1], text);
        }
    }

    // ------------------------------------------------------------ jump helpers

    private static readonly byte[] Conditionals =
        [Isa.JEQ, Isa.JNE, Isa.JGT, Isa.JGE, Isa.JLT, Isa.JLE, Isa.JSGT, Isa.JSGE, Isa.JSLT, Isa.JSLE];

    private static bool Holds(byte jump, long a, long b) => (jump & 0xF0) switch
    {
        Isa.JEQ => a == b,
        Isa.JNE => a != b,
        Isa.JGT => (ulong)a > (ulong)b,
        Isa.JGE => (ulong)a >= (ulong)b,
        Isa.JLT => (ulong)a < (ulong)b,
        Isa.JLE => (ulong)a <= (ulong)b,
        Isa.JSGT => a > b,
        Isa.JSGE => a >= b,
        Isa.JSLT => a < b,
        _ => a <= b,
    };

    [Fact]
    public void Inverting_a_jump_negates_it_and_swapping_exchanges_the_operands()
    {
        long[] values = [0, 1, -1, 5, long.MaxValue, long.MinValue, 0x8000_0000, -0x8000_0000];
        foreach (var jump in Conditionals)
        {
            foreach (var a in values)
            {
                foreach (var b in values)
                {
                    Assert.Equal(!Holds(jump, a, b), Holds(Isa.Invert(jump)!.Value, a, b));
                    Assert.Equal(Holds(jump, a, b), Holds(Isa.Swap(jump), b, a));
                }
            }

            Assert.Equal(jump, Isa.Invert(Isa.Invert(jump)!.Value));
            Assert.Equal(jump, Isa.Swap(Isa.Swap(jump)));
        }

        Assert.Null(Isa.Invert(Isa.JSET)); // there is no "none of these bits" jump
    }

    [Fact]
    public void The_32_bit_variants_keep_their_class_through_inversion()
    {
        var jump32 = Isa.Jmp(Isa.JEQ, Isa.K, true);

        Assert.Equal(Isa.Jmp(Isa.JNE, Isa.K, true), Isa.Invert(jump32));
        Assert.Equal(Isa.JMP32, Isa.Class(jump32));
    }

    // ------------------------------------------------------------ parallel copies

    [Fact]
    public void A_parallel_copy_is_sequenced_so_every_destination_gets_the_value_its_source_had_before()
    {
        var random = new Random(77);
        for (var run = 0; run < 5000; run++)
        {
            var registers = random.Next(2, 9);
            var destinations = Enumerable.Range(0, registers).OrderBy(_ => random.Next()).Take(random.Next(1, registers + 1)).ToList();
            var pairs = destinations.Select(d => (Dst: d, Src: random.Next(registers))).ToList();

            var state = Enumerable.Range(0, 100).Select(i => i * 10L + 1).ToArray();
            var expected = (long[])state.Clone();
            foreach (var (dst, src) in pairs)
                expected[dst] = state[src];

            var temp = 50;
            foreach (var (dst, src) in ParallelCopy.Sequence(pairs, () => temp++))
                state[dst] = state[src];

            foreach (var (dst, _) in pairs)
                Assert.True(expected[dst] == state[dst], $"run {run}: {string.Join(", ", pairs.Select(p => $"{p.Dst}<-{p.Src}"))}");
        }
    }

    [Fact]
    public void A_swap_needs_exactly_one_temporary_and_a_chain_none()
    {
        var swap = ParallelCopy.Sequence([(1, 2), (2, 1)], () => 99);
        var chain = ParallelCopy.Sequence([(1, 2), (2, 3)], () => 99);

        Assert.Equal(3, swap.Count);
        Assert.Contains(swap, m => m.Dst == 99 || m.Src == 99);
        Assert.Equal(2, chain.Count);
        Assert.DoesNotContain(chain, m => m.Dst == 99 || m.Src == 99);
        Assert.Empty(ParallelCopy.Sequence([(4, 4)], () => 99));
    }

    // ------------------------------------------------------------ frame, zero-init and spills

    /// <param name="optimize">False for the plain translation, where a header that is read is a stack slot: what the tests of slots are about.</param>
    private static IrModule Module(string objectName, bool optimize = true)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + objectName, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new Nbpf.Compiler.Helpers.CompilerOptions { Optimize = optimize }).BuildModule();
        Assert.Empty(diagnostics);
        return module;
    }

    [Fact]
    public void A_struct_filled_by_a_packet_read_is_not_zeroed_but_one_filled_field_by_field_is()
    {
        var xdp = Module("XdpDrop", optimize: false).Functions.Single();
        var packed = Module("PackedFields").Functions.Single(f => f.Method.Name == "FillsAStructFieldByField");

        Assert.Empty(SlotInitialization.SlotsNeedingZero(xdp)); // TryRead writes every byte
        var zeroed = Assert.Single(SlotInitialization.SlotsNeedingZero(packed)); // three stores, none covering the struct
        Assert.Equal(8, zeroed.Size);
    }

    [Fact]
    public void The_zeroing_is_emitted_at_entry_for_exactly_those_slots()
    {
        var packed = Module("PackedFields").Functions.Single(f => f.Method.Name == "FillsAStructFieldByField");
        var xdp = Module("XdpDrop", optimize: false).Functions.Single();

        var text = Disassembler.Format(BackendCompiler.Compile(packed, new DiagnosticBag())!);
        var plain = Disassembler.Format(BackendCompiler.Compile(xdp, new DiagnosticBag())!);

        Assert.Contains("*(u64 *)(r10 - 0x8) = 0x0", text);
        var entry = plain.Split('\n').TakeWhile(l => !l.Contains("goto")); // a failed TryRead zeroes its slot further down
        Assert.DoesNotContain(entry, l => l.Contains("*(u64 *)(r10 -") && l.EndsWith("= 0x0", StringComparison.Ordinal));
    }

    [Fact]
    public void Stack_slots_are_eight_byte_aligned_and_the_frame_is_slots_scratch_and_spills()
    {
        var function = BackendCompiler.Compile(Module("XdpDrop", optimize: false).Functions.Single(), new DiagnosticBag())!;
        var text = Disassembler.Format(function);

        // Slots of 14, 20 and 8 bytes become 16, 24 and 8; the map key's scratch is 8 below them.
        Assert.Equal(16 + 24 + 8 + 8, function.FrameBytes);
        Assert.Contains("*(u64 *)(r10 - 0x10) = r", text); // the first slot starts 16 bytes down
        Assert.Contains("(r10 - 0x38)", text); // the scratch ends at 56
    }

    [Fact]
    public void Headers_that_are_only_read_take_no_stack_so_the_frame_is_the_scratch_alone()
    {
        var function = BackendCompiler.Compile(Module("XdpDrop").Functions.Single(), new DiagnosticBag())!;
        var text = Disassembler.Format(function);

        Assert.Equal(8, function.FrameBytes);
        Assert.Contains("(r10 - 0x8)", text); // the lookup's key
        Assert.DoesNotContain("(r10 - 0x10)", text);
    }

    [Fact]
    public void The_backend_reports_relocations_for_what_the_loader_must_patch()
    {
        var function = BackendCompiler.Compile(Module("XdpDrop").Functions.Single(), new DiagnosticBag())!;

        var global = Assert.Single(function.Relocations, r => r.Kind == RelocKind.GlobalData);
        var map = Assert.Single(function.Relocations, r => r.Kind == RelocKind.MapFd);
        Assert.Equal("BlockedPort", ((GlobalInfo)global.Target).Name);
        Assert.Equal("drops", ((MapInfo)map.Target).Name);
        Assert.Equal(Isa.PseudoMapValue, (byte)function.Instructions[global.Index].Src);
        Assert.Equal(Isa.PseudoMapFd, (byte)function.Instructions[map.Index].Src);
        Assert.Equal(Isa.LdImm64, function.Instructions[map.Index].OpCode);
    }

    [Fact]
    public void Calls_are_pseudo_calls_with_a_relocation_to_their_target()
    {
        var diagnostics = new DiagnosticBag();
        var calls = new IlToIr(null, diagnostics).BuildFunction(IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, "Calls"))!;
        var compiled = BackendCompiler.Compile(calls, diagnostics)!;

        var callRelocs = compiled.Relocations.Where(r => r.Kind == RelocKind.Call).ToList();
        Assert.Equal(2, callRelocs.Count);
        Assert.All(callRelocs, r =>
        {
            Assert.Equal("ControlFlow.Repeat", ((IrFunction)r.Target).Name);
            Assert.Equal(Isa.PseudoCall, (byte)compiled.Instructions[r.Index].Src);
            Assert.Equal(-1, compiled.Instructions[r.Index].Imm); // the loader fills in the distance
        });
    }

    [Fact]
    public void Every_instruction_carries_a_source_line_where_the_ir_did()
    {
        var function = BackendCompiler.Compile(Module("XdpDrop").Functions.Single(), new DiagnosticBag())!;

        Assert.Equal(function.Instructions.Length, function.Lines.Length);
        Assert.True(function.Lines.Count(l => l is not null) > function.Lines.Length * 0.8, "most instructions should map to a C# line");
        Assert.Contains("XdpDrop.cs", function.Lines.First(l => l is not null)!.Value.File);
    }

    [Fact]
    public void Compiling_through_the_cli_prints_instructions_with_relocations_and_lines()
    {
        var output = new StringWriter();
        var code = Cli.Run(["asm", IlCorpus.FixturesPath, "--type", "XdpDrop", "--lines"], output, new StringWriter());

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.Contains("XdpDrop.Filter:  ; ", text);
        Assert.Contains("r1 = map[drops] ll", text);
        Assert.Contains("r2 = global[BlockedPort] ll", text);
        Assert.Contains("lock *(u64 *)(r0 + 0x0) += r1", text); // on what the lookup returned, where it was returned
        Assert.Contains("; XdpDrop.cs:", text);
        Assert.Contains("; insn", text);
    }

    [Fact]
    public void Asm_reports_front_end_errors_and_does_not_lower_an_object_that_has_them()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var negative = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

        var code = Cli.Run(["asm", negative, "--type", "NullChecks"], output, error);

        Assert.Equal(1, code);
        Assert.Contains("NBPF1001", error.ToString());
        Assert.DoesNotContain("exit", output.ToString());
    }
}
