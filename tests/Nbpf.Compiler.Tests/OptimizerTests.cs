using System.Text.RegularExpressions;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Optimization;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What the optimizer does to the instructions, past the header reads (<see cref="HeaderReadTests"/>): the moves, masks, comparisons and stores it removes,
/// where a call's result stays, what it will not touch, and that a program it has been through computes what the plain translation does. The listings of
/// every fixture are in <c>Goldens/</c>; these say which of their properties are meant.
/// </summary>
public class OptimizerTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static IrModule Module(string fixture, bool optimize = true)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + fixture, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { Optimize = optimize }).BuildModule();
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return module;
    }

    private static List<string> Lines(string fixture, string function, bool optimize = true)
    {
        var module = Module(fixture, optimize);
        // A struct_ops function is named for its interface's class, not the object's.
        var name = function.Contains('.') ? function : $"{fixture}.{function}";
        var compiled = BackendCompiler.Compile(module.Functions.Single(f => f.Name == name), new DiagnosticBag())!;
        return Disassembler.Format(compiled).Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Where(l => !l.TrimStart().StartsWith(';')).Select(l => l[(l.IndexOf(':') + 1)..].Trim()).ToList();
    }

    // ------------------------------------------------------------ what a value can be

    private static IrInst Value(Op op, int sub = 0, long imm = 0, params IrInst[] operands)
    {
        var inst = new IrInst(op, IrShape.I32) { Sub = sub, Imm = imm };
        inst.Operands.AddRange(operands);
        return inst;
    }

    private static IrInst Const(long value) => Value(Op.Const, imm: (int)value);

    private static IrInst Load(MemType type) => Value(Op.Load, (int)type, 0, new IrInst(Op.Undef, IrShape.Ptr));

    private static IrInst Binary(BinOp op, IrInst left, IrInst right) => Value(Op.Binary, (int)op, 0, left, right);

    /// <summary>
    /// A chain where every step uses the one before twice (<c>h ^= h >> 7</c>, over and over) has as many ways down it as two to the power of its length:
    /// whatever walks an expression has to look at each instruction once. Sixty steps would not finish otherwise.
    /// </summary>
    [Fact]
    public void A_long_chain_that_uses_each_step_twice_is_walked_once()
    {
        var step = Load(MemType.U8);
        for (var i = 0; i < 60; i++)
            step = Binary(BinOp.Xor, step, Binary(BinOp.UShr, step, Const(1)));
        var ranged = System.Threading.Tasks.Task.Run(() => (new ValueRanges().Max(step), new ValueRanges(asTheVerifier: true).Max(step)));
        Assert.True(ranged.Wait(TimeSpan.FromSeconds(20)), "the range of the chain was not found in time");
        Assert.Equal((255u, 255u), ranged.Result);

        // And round a loop, where each step is found while the loop's own value is still being worked out.
        var round = Value(Op.Phi);
        var inLoop = round;
        for (var i = 0; i < 60; i++)
            inLoop = Binary(BinOp.And, Binary(BinOp.Xor, inLoop, Binary(BinOp.UShr, inLoop, Const(1))), Const(255));
        round.Operands.AddRange([Const(3), inLoop]);
        var looped = System.Threading.Tasks.Task.Run(() => new ValueRanges().Max(inLoop));
        Assert.True(looped.Wait(TimeSpan.FromSeconds(20)), "the range of the chain round a loop was not found in time");
        Assert.Equal(255u, looped.Result);

        // The same shape in a program: the packet-bounds fixture's hash, compiled whole.
        using var set = new Nbpf.Compiler.IL.AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.PacketBounds).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith(".PacketBounds", StringComparison.Ordinal)));
        model.Programs.RemoveAll(p => p.Method.Name != "OffsetFromALongHash");
        var compiled = System.Threading.Tasks.Task.Run(() => BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics));
        Assert.True(compiled.Wait(TimeSpan.FromSeconds(20)), "the compiler did not finish");
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void A_value_s_range_follows_loads_masks_shifts_sums_and_products()
    {
        var ranges = new ValueRanges();
        var lowNibble = Binary(BinOp.And, Load(MemType.U8), Const(15));

        Assert.Equal(255u, ranges.Max(Load(MemType.U8)));
        Assert.Equal(65535u, ranges.Max(Load(MemType.U16)));
        Assert.Equal(uint.MaxValue, ranges.Max(Load(MemType.U32)));
        Assert.Equal(uint.MaxValue, ranges.Max(Load(MemType.S8))); // sign-extended: it may be negative
        Assert.Equal(15u, ranges.Max(lowNibble));
        Assert.Equal(15u, ranges.Max(Binary(BinOp.SShr, Load(MemType.U8), Const(4)))); // a byte has no sign bit as 32 bits
        Assert.Equal(15u * 4 + 14, ranges.Max(Binary(BinOp.Add, Binary(BinOp.Mul, lowNibble, Const(4)), Const(14))));
        Assert.Equal(0x3Fu, ranges.Max(Binary(BinOp.Or, lowNibble, Binary(BinOp.Shl, Const(1), Const(5)))));
        Assert.Equal(uint.MaxValue, ranges.Max(Binary(BinOp.Sub, lowNibble, Const(1)))); // 0 - 1
        Assert.Equal(uint.MaxValue, ranges.Max(Binary(BinOp.Add, Load(MemType.U32), Const(1)))); // may wrap
        Assert.Equal(uint.MaxValue, ranges.Max(Binary(BinOp.Shl, Load(MemType.U16), Const(20)))); // past 32 bits
        Assert.Equal(9u, ranges.Max(Binary(BinOp.URem, Load(MemType.U32), Const(10))));
        Assert.Equal(1u, ranges.Max(Value(Op.Compare, (int)CmpOp.Eq, 0, Const(1), Const(2))));
    }

    [Fact]
    public void A_value_that_feeds_itself_round_a_loop_has_no_range()
    {
        var phi = Value(Op.Phi);
        var next = Binary(BinOp.Add, phi, Const(4));
        phi.Operands.Add(Const(14));
        phi.Operands.Add(next);

        Assert.Equal(uint.MaxValue, new ValueRanges().Max(phi));
        // Where the ways in are all bounded, so is the join.
        var join = Value(Op.Phi, 0, 0, Const(20), Binary(BinOp.And, Load(MemType.U8), Const(63)));
        Assert.Equal(63u, new ValueRanges().Max(join));
    }

    [Fact]
    public void What_the_verifier_does_not_work_out_is_not_assumed_of_it()
    {
        var swapped = Value(Op.Bswap, imm: 16, operands: Load(MemType.U16));
        var remainder = Binary(BinOp.URem, Load(MemType.U32), Const(10));
        var product = Binary(BinOp.Mul, Load(MemType.U32), Const(0));

        // True of the values, and so enough to drop a mask on.
        Assert.Equal(65535u, new ValueRanges().Max(swapped));
        Assert.Equal(9u, new ValueRanges().Max(remainder));
        // The verifier knows nothing of a swap's result before Linux 6.8, or of a remainder, and gives up on a product with a factor of more than 16 bits:
        // the comparison it needs before a packet pointer is moved by such a value stays.
        var verifier = new ValueRanges(asTheVerifier: true);
        Assert.Equal(uint.MaxValue, verifier.Max(swapped));
        Assert.Equal(uint.MaxValue, verifier.Max(remainder));
        Assert.Equal(uint.MaxValue, verifier.Max(product));
        Assert.Equal(60u, verifier.Max(Binary(BinOp.Mul, Binary(BinOp.And, Load(MemType.U8), Const(15)), Const(4))));
    }

    // ------------------------------------------------------------ the IR, simplified

    [Fact]
    public void A_byte_swap_compared_with_a_constant_is_the_value_compared_with_the_swapped_constant()
    {
        var plain = Module("XdpDrop", optimize: false).Functions.Single();
        var optimized = Module("XdpDrop").Functions.Single();

        // eth.HProto == EtherType.Ip: the load, swapped, against 0x0800; then the load against 0x0008.
        Assert.Contains(plain.Instructions, i => i is { Op: Op.Compare } && i.Operands[0].Op == Op.Bswap && i.Operands[1] is { Op: Op.Const, Imm: 0x0800 });
        Assert.Contains(optimized.Instructions, i => i is { Op: Op.Compare } && i.Operands[0].Op == Op.Load && i.Operands[1] is { Op: Op.Const, Imm: 0x0008 });
        // udp.Dest is compared with a global, which is not a constant: that swap stays.
        var swap = Assert.Single(optimized.Instructions, i => i.Op == Op.Bswap);
        Assert.Contains(optimized.Instructions, i => i.Op == Op.Compare && i.Operands[0] == swap);
    }

    [Fact]
    public void A_mask_that_cannot_change_its_operand_is_gone_and_one_that_can_stays()
    {
        var plain = Module("XdpDrop", optimize: false).Functions.Single();
        var optimized = Module("XdpDrop").Functions.Single();

        // ip.Ihl is (byte)(versionIhl & 15): the narrowing to a byte of a value that is at most 15.
        Assert.Contains(plain.Instructions, i => i is { Op: Op.Convert, ConvKind: ConvKind.ZExt8 });
        Assert.DoesNotContain(optimized.Instructions, i => i is { Op: Op.Convert, ConvKind: ConvKind.ZExt8 });
        // The & 15 itself cuts a byte down, and stays.
        Assert.Contains(optimized.Instructions, i => i is { Op: Op.Binary, BinOp: BinOp.And } && i.Operands[1] is { Op: Op.Const, Imm: 15 });
    }

    [Fact]
    public void A_narrow_store_stores_the_value_before_it_was_cut_down_to_what_the_store_writes()
    {
        // Read, which the optimizer puts into the program that calls it.
        var plain = Module("PacketParse", optimize: false).Functions.Single(f => f.Name == "PacketParse.Read");
        var optimized = Module("PacketParse").Functions.Single(f => f.Name == "PacketParse.Parse");

        // r.Tags++ on a byte: tags + 1, narrowed, stored as a byte.
        bool Increment(IrInst value) => value is { Op: Op.Binary, BinOp: BinOp.Add } && value.Operands[1] is { Op: Op.Const, Imm: 1 };
        Assert.Contains(plain.Instructions, i => i is { Op: Op.Store, MemType: MemType.U8 } && i.Operands[1] is { Op: Op.Convert } narrowed && Increment(narrowed.Operands[0]));
        Assert.Contains(optimized.Instructions, i => i is { Op: Op.Store, MemType: MemType.U8 } && Increment(i.Operands[1]));
    }

    [Fact]
    public void A_conversion_of_a_constant_is_a_constant_an_instruction_can_carry()
    {
        // data + sizeof(Ethhdr): the 14 is widened to 64 bits in the IL, and was loaded into a register to be added.
        var plain = Lines("PacketParse", "ReadRaw", optimize: false);
        var optimized = Lines("PacketParse", "ParseRaw"); // where ReadRaw is inlined

        Assert.Contains("r4 = 0xe", plain);
        Assert.DoesNotContain(optimized, l => Regex.IsMatch(l, @"^r\d = 0xe$"));
        Assert.Contains(optimized, l => Regex.IsMatch(l, @"^r\d \+= 0xe$"));
    }

    [Fact]
    public void A_byte_swap_of_a_constant_is_the_swapped_constant()
    {
        // NetworkOrder.ToNetwork(0x7f000002), stored: the plain translation loads the constant and swaps it; the swap is the compiler's to do.
        var plain = Lines("CgroupHelpers", "Connect", optimize: false);
        var optimized = Lines("CgroupHelpers", "Connect");

        Assert.Contains(plain, l => l.EndsWith("= 0x7f000002", StringComparison.Ordinal));
        Assert.Contains(plain, l => l.Contains("be32"));
        Assert.Contains("*(u32 *)(r10 - 0xc) = 0x200007f", optimized);
        Assert.DoesNotContain(optimized, l => l.Contains("be32"));
    }

    [Fact]
    public void A_sign_extension_that_is_narrowed_away_again_is_not_made()
    {
        // (ushort)(short)field of a 16-bit field: a load that extends the sign (two shifts), then a mask back to 16 bits. It is the load of 16 bits.
        static bool Extended(IrInst i) => i is { Op: Op.Convert, ConvKind: ConvKind.ZExt16 } && i.Operands[0] is { Op: Op.Load, MemType: MemType.S16 };
        var plain = Module("UsdtProbes", optimize: false).Functions.SelectMany(f => f.Instructions).ToList();
        var optimized = Module("UsdtProbes").Functions.SelectMany(f => f.Instructions).ToList();

        Assert.Contains(plain, Extended);
        Assert.DoesNotContain(optimized, Extended);
        Assert.True(optimized.Count(i => i is { Op: Op.Load, MemType: MemType.S16 }) < plain.Count(i => i is { Op: Op.Load, MemType: MemType.S16 }));
    }

    // ------------------------------------------------------------ the instructions

    [Fact]
    public void The_drop_filter_has_no_move_mask_or_check_it_does_not_need()
    {
        var lines = Lines("XdpDrop", "Filter");

        Assert.DoesNotContain(lines, l => Regex.IsMatch(l, @"^([wr])(\d+) = \1\2$")); // w3 = w3
        Assert.DoesNotContain(lines, l => l.EndsWith("&= 0xff", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("if w3 != 0x8 goto", StringComparison.Ordinal)); // the EtherType, against the swapped constant
        Assert.DoesNotContain(lines, l => l.Contains("0x800"));
        // The offset of the UDP header is a nibble times four plus fourteen: the verifier knows it is small, and is not shown a comparison for it.
        Assert.DoesNotContain(lines, l => l.Contains("> 0xfff7"));
        // What the lookup returned is tested and used where it is, in R0.
        var call = lines.IndexOf("call 0x1");
        Assert.Equal("if r0 == 0x0 goto +0x2", lines[call + 1]);
        Assert.Contains("lock *(u64 *)(r0 + 0x0) += r1", lines);
        // Four returns of XDP_PASS are one.
        Assert.Single(lines, l => l == "w0 = 0x2");
        Assert.Equal(2, lines.Count(l => l == "exit"));
    }

    [Fact]
    public void The_plain_translation_keeps_the_copies_the_moves_and_a_return_for_each_return()
    {
        var lines = Lines("XdpDrop", "Filter", optimize: false);
        var optimized = Lines("XdpDrop", "Filter");

        // The copy of each header, the moves that clear an upper half, the result of the lookup moved out of R0, a return for each `return`.
        Assert.True(lines.Count > optimized.Count * 3 / 2, $"{lines.Count} instructions plain, {optimized.Count} optimized");
        Assert.Contains(lines, l => Regex.IsMatch(l, @"^\*\(u64 \*\)\(r10 - 0x10\) = r\d$"));
        Assert.Contains("w3 = w3", lines);
        Assert.Contains("r1 = r0", lines);
        Assert.Equal(4, lines.Count(l => l == "w0 = 0x2"));
    }

    /// <summary>The compiler's own comparison of a variable packet offset with the largest one there is, less the size read.</summary>
    private static int OffsetComparisons(List<string> lines) => lines.Count(l => Regex.IsMatch(l, @"^if w\d > 0xff[0-9a-f]{2} goto"));

    [Fact]
    public void A_variable_offset_the_verifier_cannot_bound_is_still_compared_first()
    {
        // Four bytes of the packet, which nothing in the program compares: the comparison with the largest packet offset stays.
        Assert.Equal(1, OffsetComparisons(Lines("CheckedOffsets", "Unbounded")));
    }

    [Fact]
    public void An_offset_the_program_compared_with_a_constant_is_not_compared_again()
    {
        Assert.Equal(0, OffsetComparisons(Lines("CheckedOffsets", "AfterAComparison")));
        // Compared in one read of the field and added to in another: one load, so one value.
        Assert.Equal(0, OffsetComparisons(Lines("CheckedOffsets", "FieldCompared")));
        // A signed comparison, of a value that cannot be negative.
        Assert.Equal(0, OffsetComparisons(Lines("CheckedOffsets", "SignedComparison")));
        // The plain translation compares every variable offset.
        Assert.Equal(1, OffsetComparisons(Lines("CheckedOffsets", "AfterAComparison", optimize: false)));
        Assert.Equal(1, OffsetComparisons(Lines("CheckedOffsets", "SignedComparison", optimize: false)));
    }

    [Fact]
    public void A_comparison_says_nothing_of_a_sum_made_before_it_or_of_a_value_compared_with_another()
    {
        // The verifier narrows the register that was compared: not the sum already made from it, and (before 6.8) nothing when the other side is no constant.
        Assert.Equal(1, OffsetComparisons(Lines("CheckedOffsets", "SumMadeFirst")));
        Assert.Equal(1, OffsetComparisons(Lines("CheckedOffsets", "AgainstAValue")));
    }

    [Fact]
    public void A_mask_a_comparison_left_nothing_for_is_not_made()
    {
        var lines = Lines("CheckedOffsets", "MaskedAfterAComparison");
        Assert.DoesNotContain(lines, l => l.Contains("&= 0x3f"));
        Assert.Equal(0, OffsetComparisons(lines));
        Assert.Contains(Lines("CheckedOffsets", "MaskedAfterAComparison", optimize: false), l => l.Contains("&= 0x3f"));
    }

    [Fact]
    public void A_compared_value_that_waits_on_the_stack_keeps_the_compiler_s_comparison()
    {
        // Five compared values and the cursor across a call, for four registers: the verifier narrowed the register each was compared in, and a slot of
        // the stack stays as wide as it was, so the values that were spilled are compared again and those that kept a register are not.
        var lines = Lines("CheckedOffsets", "KeptAcrossACall");
        var spilled = lines.Where(l => Regex.IsMatch(l, @"^\*\(u64 \*\)\(r10 - 0x[0-9a-f]+\) = r\d$")).Distinct().Count();

        Assert.InRange(spilled, 1, 4);
        Assert.Equal(spilled, OffsetComparisons(lines));
    }

    [Fact]
    public void An_offset_carried_round_a_counted_loop_is_not_compared()
    {
        // The VLAN loop of the parse goes round twice at most, adding four to the offset, and the loop over the packet counts to twenty: the verifier walks
        // both with the exact counter, and every offset after them is a sum of bounded amounts.
        Assert.Equal(0, OffsetComparisons(Lines("PacketParse", "Parse"))); // with Read inlined
        Assert.Equal(0, OffsetComparisons(Lines("LoopOverPacket", "Run")));
        Assert.Equal(7, OffsetComparisons(Lines("PacketParse", "Read", optimize: false)));
    }

    [Fact]
    public void A_shift_by_a_loop_s_counter_needs_no_mask_unless_the_loop_calls_a_kernel_function()
    {
        // `1 << i` is `1 << (i & 31)` in C#; with i counting to twenty the mask clears nothing.
        Assert.DoesNotContain(Lines("SelftestLoop4", "Combinations"), l => l.Contains("&= 0x1f"));
        // Round a kernel function a verifier may forget the counter (an iterator's next is one), so nothing is taken from the count of such a loop.
        Assert.Contains(Lines("KfuncCountedLoop", "OnTest"), l => l.Contains("&= 0x1f"));
    }

    // ------------------------------------------------------------ repeated reads

    private static int Loads(List<string> lines, string what) => lines.Count(l => Regex.IsMatch(l, @"^w\d = \*\(" + Regex.Escape(what)));

    [Fact]
    public void A_field_read_again_is_loaded_once()
    {
        // The TTL, at 22 bytes into the frame, read three times with stores to a map value in between.
        Assert.Equal(1, Loads(Lines("RepeatedReads", "FieldReadAgain"), "u8 *)(r6 + 0x16)"));
        // The plain translation reads the header's copy on the stack at every use: the TTL three times and the protocol once.
        Assert.Equal(4, Loads(Lines("RepeatedReads", "FieldReadAgain", optimize: false), "u8 *)"));

        // The parse (Read, inlined into its program): the first byte of a header is loaded once for each of the four headers that have one read (IPv4's
        // three times in the source, for the version and twice for the length), the TCP flags byte once for its six reads, and of the record it fills
        // only the count of VLAN tags is loaded (it is added to in a loop that may not run): the protocol, at 0x20 in the record, was loaded back for
        // each of four comparisons.
        var parse = Lines("PacketParse", "Parse");
        int At(string offset) => parse.Count(l => Regex.IsMatch(l, @"^w\d = \*\(u8 \*\)\(r\d \+ " + offset + @"\)$"));
        Assert.Equal(4, At("0x0"));
        Assert.Equal(1, At("0xd"));
        Assert.Equal(1, At("0x1e"));
        Assert.Equal(0, At("0x20"));
        Assert.True(Lines("PacketParse", "Read", optimize: false).Count(l => Regex.IsMatch(l, @"^w\d = \*\(u8 \*\)\(r\d \+ 0x20\)$")) > 1);
    }

    [Fact]
    public void A_field_is_loaded_again_after_a_write_that_may_be_to_it_and_after_a_call()
    {
        // A store through another pointer into the packet, and a map lookup, between two reads of the TTL.
        Assert.Equal(2, Loads(Lines("RepeatedReads", "PacketWrittenBetween"), "u8 *)(r6 + 0x16)"));
        Assert.Equal(2, Loads(Lines("RepeatedReads", "CallBetween"), "u8 *)(r6 + 0x16)"));
    }

    [Theory]
    [InlineData("StoredThenRead")]
    [InlineData("StoredOnTwoWays")]
    [InlineData("StoredInALoop")]
    public void A_field_read_back_after_it_was_stored_is_not_loaded(string program)
    {
        // The only 32-bit loads left are the two of the context, for the packet's ends: nothing is read back from the map value.
        Assert.Equal(2, Loads(Lines("RepeatedReads", program), "u32 *)"));
        Assert.True(Loads(Lines("RepeatedReads", program, optimize: false), "u32 *)") > 2);
    }

    [Fact]
    public void A_value_computed_twice_is_computed_once_but_again_after_its_operand_was_compared()
    {
        Assert.Equal(1, Lines("RepeatedReads", "ComputedTwice").Count(l => l.EndsWith("*= 0x3", StringComparison.Ordinal)));
        // The verifier knows more of the compared register after the branch, so the product made from it there is not the one made before.
        Assert.Equal(2, Lines("RepeatedReads", "ComputedAfterAComparison").Count(l => l.EndsWith("*= 0x3", StringComparison.Ordinal)));
    }

    // ------------------------------------------------------------ spills

    [Fact]
    public void A_function_that_spills_is_compiled_three_ways_and_the_shortest_is_kept()
    {
        // Eight values live round a loop, with the map value's pointer and the counter: more than there are registers.
        var function = Module("LoopPressure").Functions.Single(f => f.Name == "LoopPressure.Run");
        var ways = new[] { Spills.ThroughScratch, Spills.ThroughAny, Spills.ThroughAnyWithEveryRegister }
            .Select(way => BackendCompiler.Compile(function, new DiagnosticBag(), way).Compiled!).ToList();
        var kept = BackendCompiler.Compile(function, new DiagnosticBag())!;

        Assert.Equal(ways.Min(w => w.Instructions.Length), kept.Instructions.Length);
        // Here that is the one where R0 and R5 hold values too: one value fewer is left without a register, and the function is shorter for it.
        Assert.True(kept.Instructions.Length < ways[0].Instructions.Length, $"{ways[0].Instructions.Length} through R0 and R5, {kept.Instructions.Length} kept");
        Assert.True(kept.SpillBytes < ways[0].SpillBytes);
        Assert.Equal(ways[2].Instructions.Length, kept.Instructions.Length);
    }

    [Fact]
    public void A_reloaded_value_stays_in_the_register_it_was_reloaded_into()
    {
        var function = Module("LoopPressure").Functions.Single(f => f.Name == "LoopPressure.Run");
        string[] Listing(Spills way) => Disassembler.Format(BackendCompiler.Compile(function, new DiagnosticBag(), way).Compiled!).Split('\n');
        static int Reloads(string[] lines) => lines.Count(l => Regex.IsMatch(l, @": r\d = \*\(u64 \*\)\(r10 - "));

        // Through R0 and R5 a value is loaded again for each instruction that reads it; through a register that is free there, once for several.
        Assert.True(Reloads(Listing(Spills.ThroughAny)) < Reloads(Listing(Spills.ThroughScratch)),
            $"{Reloads(Listing(Spills.ThroughScratch))} reloads through R0 and R5, {Reloads(Listing(Spills.ThroughAny))} through any register");
    }

    [Fact]
    public void A_function_that_does_not_spill_is_the_same_whichever_way()
    {
        var function = Module("XdpDrop").Functions.Single();
        var (first, spilled) = BackendCompiler.Compile(function, new DiagnosticBag(), Spills.ThroughScratch);
        Assert.False(spilled);
        foreach (var way in new[] { Spills.ThroughAny, Spills.ThroughAnyWithEveryRegister })
            Assert.Equal(Disassembler.Format(first!), Disassembler.Format(BackendCompiler.Compile(function, new DiagnosticBag(), way).Compiled!));
    }

    // ------------------------------------------------------------ loops

    private static List<string> BackwardJumps(List<string> lines) => [.. lines.Where(l => l.Contains("goto -", StringComparison.Ordinal))];

    [Fact]
    public void A_loop_s_test_is_written_at_the_bottom()
    {
        // Sixteen rounds of a sum: one jump a round, the test's own, where the plain translation jumps out of the test and back to it.
        var lines = Lines("LoopCounted", "Run");
        var jump = Assert.Single(BackwardJumps(lines));
        Assert.StartsWith("if ", jump);
        var plain = Assert.Single(BackwardJumps(Lines("LoopCounted", "Run", optimize: false)));
        Assert.StartsWith("goto -", plain);
        // The counter starts below its limit, so the loop is entered at its body: nothing jumps forward to the test, which is the last thing in it.
        var test = lines.IndexOf(jump);
        Assert.DoesNotContain(lines.Take(test), l => l.StartsWith("goto +", StringComparison.Ordinal));
        Assert.True(lines.Count < Lines("LoopCounted", "Run", optimize: false).Count);
    }

    /// <summary>
    /// The check of the control flow that the verifiers of Linux 5.15 and 6.1 make before they walk a program (<c>check_cfg</c>): going depth first, an
    /// instruction that is still being explored may be come back to only over the edge of a jump. A loop whose body falls into a test that was reached
    /// first by a jump from before the loop is closed by falling, and those kernels refuse it ("back-edge from insn 49 to 50"). Returns the edge that
    /// would be refused, or null.
    /// </summary>
    private static (int From, int To)? ClosedByFalling(Nbpf.Core.Insns.BpfInsn[] code)
    {
        const int Discovered = 1, Explored = 2;
        var state = new int[code.Length];
        var edge = new int[code.Length]; // how many of an instruction's edges have been followed
        var stack = new Stack<int>([0]);
        state[0] = Discovered;
        while (stack.Count > 0)
        {
            var t = stack.Peek();
            var insn = code[t];
            // The edges, in the order the kernel follows them, each with whether a loop may be closed over it.
            List<(int To, bool LoopOk)> edges;
            if (Class(insn.OpCode) is not (0x05 or 0x06))
                edges = [(t + 1, false)];
            else if (insn.OpCode == Exit)
                edges = [];
            else if (insn.OpCode == Call)
                edges = [(t + 1, false)];
            else if ((insn.OpCode & 0xF0) == 0x00)
                edges = [(t + insn.Offset + 1, true)]; // an unconditional jump
            else
                edges = [(t + 1, true), (t + insn.Offset + 1, true)];

            if (edge[t] == edges.Count)
            {
                state[t] = Explored;
                stack.Pop();
                continue;
            }

            var (to, loopOk) = edges[edge[t]++];
            if (to < 0 || to >= code.Length)
                continue;
            if (state[to] == 0)
            {
                state[to] = Discovered;
                stack.Push(to);
            }
            else if (state[to] == Discovered && !loopOk)
            {
                return (t, to);
            }
        }

        return null;
    }

    [Fact]
    public void No_loop_is_closed_by_falling_into_an_instruction_that_was_jumped_to()
    {
        // Every function of every fixture, as the compiler writes it and as the plain translation: what Linux 5.15 and 6.1 check before anything else.
        foreach (var optimize in new[] { true, false })
        {
            var refused = new List<string>();
            foreach (var (name, module) in ProgramSizes.CompileFixtures(optimize))
                foreach (var function in module.Functions)
                    if (ClosedByFalling(function.Instructions) is var (from, to))
                        refused.Add($"{function.Name}: back-edge from insn {from} to {to}");
            Assert.True(refused.Count == 0, string.Join('\n', refused));
        }

        // And the check does refuse the shape: a jump to a test at the bottom, and a body that falls into it.
        static Nbpf.Core.Insns.BpfInsn Insn(byte opcode, short off = 0) => new(opcode, Nbpf.Core.Insns.Reg.R0, Nbpf.Core.Insns.Reg.R0, off, 0);
        Assert.Equal((2, 3), ClosedByFalling([Insn(0x05, 2), Insn(0x07), Insn(0x07), Insn(0x55, -3), Insn(Exit)]));
        Assert.Null(ClosedByFalling([Insn(0x07), Insn(0x07), Insn(0x55, -3), Insn(Exit)]));
    }

    [Fact]
    public void A_short_loop_over_a_packet_is_written_as_its_rounds()
    {
        // Twenty rounds of one byte each: no jump back, twenty loads at twenty constant offsets, and the packet's ends loaded once for all the checks.
        var lines = Lines("LoopOverPacket", "Run");
        Assert.Empty(BackwardJumps(lines));
        var bytes = lines.Select(l => Regex.Match(l, @"^w\d = \*\(u8 \*\)\(r\d \+ (0x[0-9a-f]+)\)$")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(20, bytes.Distinct().Count());
        Assert.Equal(20, bytes.Count);
        Assert.Equal(2, lines.Count(l => Regex.IsMatch(l, @"^w\d = \*\(u32 \*\)\(r6 \+ 0x[04]\)$")));
        Assert.Equal(0, OffsetComparisons(lines));

        // The parse's loop over VLAN tags, two rounds, with `if (i == 0)` decided in each.
        Assert.Empty(BackwardJumps(Lines("PacketParse", "Parse")));
        Assert.NotEmpty(BackwardJumps(Lines("PacketParse", "Read", optimize: false)));

        // A loop that does not walk the packet stays a loop, however short.
        Assert.Single(BackwardJumps(Lines("LoopCounted", "Run")));
        Assert.Single(BackwardJumps(Lines("SelftestLoop4", "Combinations")));
    }

    [Fact]
    public void What_a_loop_reads_the_same_in_every_round_is_read_before_it()
    {
        // skb.Len, which the loop compares with zero in every round: loaded once, before the jump into the loop.
        var lines = Lines("SelftestLoop4", "Combinations");
        var load = lines.FindIndex(l => l.EndsWith("= *(u32 *)(r1 + 0x0)", StringComparison.Ordinal));
        Assert.True(load >= 0 && load < lines.FindIndex(l => l.Contains("goto", StringComparison.Ordinal)), string.Join("; ", lines));
        Assert.Equal(1, lines.Count(l => l.Contains("*(u32 *)(r1 + 0x0)", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_branch_on_a_constant_is_a_jump()
    {
        // The fields around the one a failed read zeroed, stored as 1 and 3 and compared with 1 and 3: nothing is left to compare.
        var lines = Lines("FailedReads", "IntoAField");
        Assert.DoesNotContain(lines, l => Regex.IsMatch(l, @"^if w\d != 0x[13] goto"));
        Assert.Contains(Lines("FailedReads", "IntoAField", optimize: false), l => Regex.IsMatch(l, @"^if w\d != 0x1 goto"));
    }

    // ------------------------------------------------------------ calls

    private static List<string> Calls(string program) =>
        [.. Lines("InlinedCalls", program).Where(l => l.StartsWith("call InlinedCalls.", StringComparison.Ordinal)).Select(l => l["call InlinedCalls.".Length..])];

    [Fact]
    public void A_function_no_program_calls_twice_and_a_short_one_are_part_of_their_callers()
    {
        // Header is called once by each of two programs, which are each loaded with their own copy of it either way; Twice is as short as a call.
        Assert.Empty(Calls("CalledOnce"));
        Assert.Empty(Calls("CalledOnceHereToo"));
        Assert.Empty(Calls("ShortEverywhere"));

        var left = Module("InlinedCalls").Functions.Select(f => f.Name["InlinedCalls.".Length..]).ToList();
        Assert.DoesNotContain("Header", left);
        Assert.DoesNotContain("Twice", left);
        // The plain translation calls every function.
        Assert.Contains("InlinedCalls.Header", Module("InlinedCalls", optimize: false).Functions.Select(f => f.Name));
        Assert.Contains("call InlinedCalls.Header", Lines("InlinedCalls", "CalledOnce", optimize: false));

        // The parse of the packet is one function, as clang's is.
        Assert.DoesNotContain(Module("PacketParse").Functions, f => f.Name is "PacketParse.Read" or "PacketParse.ReadRaw");
    }

    [Fact]
    public void A_function_stays_a_call_where_inlining_it_would_cost()
    {
        // Longer than a call and called twice by one program: two copies are more instructions than one and two calls.
        Assert.Equal(["Fold", "Fold"], Calls("LongTwice"));
        // Two frames of 160 bytes that take turns on the stack would lie side by side in the program's.
        Assert.Equal(["First", "Second"], Calls("LargeFramesInTurn"));
        var compiled = ProgramSizes.CompileFixtures()["InlinedCalls"];
        var program = compiled.Functions.Single(f => f.Name == "InlinedCalls.LargeFramesInTurn");
        Assert.True(program.FrameBytes < 160, $"{program.FrameBytes} bytes");
        Assert.True(ProgramSizes.WithCalls(program, compiled).Stack < 320);
        // Marked [MethodImpl(MethodImplOptions.NoInlining)].
        Assert.Equal(["Kept"], Calls("MarkedNotToBe"));
    }

    [Fact]
    public void A_function_the_kernel_calls_back_and_a_program_are_never_inlined()
    {
        foreach (var (name, module) in ProgramSizes.CompileFixtures())
        {
            var functions = module.Functions.Select(f => f.Source).ToList();
            foreach (var reference in functions.SelectMany(f => f.Instructions).Where(i => i.Op is Op.FuncAddr or Op.Call))
                Assert.Contains((IrFunction)reference.Aux!, functions); // what is still referred to is still there
            Assert.All(module.Source.Object.Programs, program => Assert.Contains(functions, f => f.Program == program));
        }
    }

    [Fact]
    public void The_checked_offsets_are_read_as_the_model_reads_them_optimized_and_not()
    {
        foreach (var optimize in new[] { false, true })
        {
            var module = Module("CheckedOffsets", optimize);
            foreach (var program in CheckedOffsetModel.Programs)
            {
                var diagnostics = new DiagnosticBag();
                var root = module.Functions.Single(f => f.Name == $"CheckedOffsets.{program}");
                var functions = Programs.Closure(root, diagnostics);
                Assert.Empty(diagnostics);
                var answers = new HashSet<uint>();
                foreach (var whole in CheckedOffsetModel.Frames())
                {
                    for (var length = 0; length <= whole.Length; length++)
                    {
                        var environment = new XdpEnvironment();
                        environment.AddMap("calls", keySize: 4, valueSize: 4, maxEntries: 1);
                        var expected = CheckedOffsetModel.Expected(program, whole.AsSpan(0, length));
                        var actual = (uint)environment.Run(functions[root.Name], whole[..length], functions);
                        Assert.True(expected == actual, $"{program} (optimize: {optimize}), {length} bytes of {Convert.ToHexString(whole[14..34])}: expected {expected}, got {actual}");
                        answers.Add(expected);
                    }
                }

                Assert.Equal(3, answers.Count);
            }
        }
    }

    /// <summary>
    /// The comparison before a variable packet offset is left out on what the verifier works out for itself, and inside a function the kernel calls back a
    /// newer verifier forgets such things between rounds. That cannot meet: a callback is handed an unmanaged struct, which C# does not let hold a packet
    /// cursor or a program's context (they are ref structs), so no callback has a cursor to read through. And should that change, the compiler keeps the
    /// comparison in every callback.
    /// </summary>
    [Fact]
    public void A_callback_cannot_hold_a_packet_cursor_and_keeps_the_offset_comparison_if_it_ever_does()
    {
        var kernel = typeof(Nbpf.Kernel.Packet).Assembly;
        Assert.True(typeof(Nbpf.Kernel.Packet).IsByRefLike);
        var contexts = kernel.GetTypes().Where(t => t.GetCustomAttributes(false).Any(a => a.GetType().Name == "ProgramContextAttribute")).ToList();
        Assert.True(contexts.Count >= 10, $"{contexts.Count} program contexts found");
        Assert.All(contexts, context => Assert.True(context.IsByRefLike, $"{context.Name} could be stored in a callback's context"));

        // Every callback's context parameter is a type parameter constrained to unmanaged, which rules a ref struct out.
        var callbacks = kernel.GetTypes().Where(t => t.IsSubclassOf(typeof(MulticastDelegate)) && t.GetCustomAttributes(false).Any(a => a.GetType().Name == "BpfCallbackAttribute")).ToList();
        Assert.NotEmpty(callbacks);
        Assert.All(callbacks, callback => Assert.All(callback.GetGenericArguments(), argument =>
        {
            var attributes = argument.GenericParameterAttributes;
            Assert.True(attributes.HasFlag(System.Reflection.GenericParameterAttributes.NotNullableValueTypeConstraint), $"{callback.Name}<{argument.Name}> is not constrained to unmanaged");
            Assert.False(attributes.HasFlag((System.Reflection.GenericParameterAttributes)0x20), $"{callback.Name}<{argument.Name}> allows a ref struct"); // AllowByRefLike
        }));

        // No callback of any fixture checks or reads through a cursor, and the compiler marks each as what it is.
        var functions = ProgramSizes.CompileFixtures().SelectMany(m => m.Value.Functions.Select(f => f.Source)).ToList();
        var called = functions.Where(f => f.IsCallback).ToList();
        Assert.NotEmpty(called);
        Assert.All(called, callback => Assert.DoesNotContain(callback.Instructions, i => i.Op is Op.PacketHas or Op.PacketTryRead or Op.PacketRefAt or Op.PacketOf));
        Assert.All(functions.Where(f => f.Program is not null), program => Assert.False(program.IsCallback));
    }

    [Fact]
    public void A_truncation_stays_where_all_64_bits_are_read_afterwards()
    {
        // (uint) of what a kernel function returned, returned: R0 is read whole, so its upper half is cleared.
        var returned = Lines("CongestionKfuncs", "Reno.Ssthresh");
        Assert.Equal(["r1 = *(u64 *)(r1 + 0x0)", "call kfunc tcp_reno_ssthresh", "w0 = w0", "exit"], returned);
    }

    [Fact]
    public void Nothing_is_spilled_where_R0_and_R5_make_up_the_registers()
    {
        var diagnostics = new DiagnosticBag();
        var plain = BackendCompiler.Compile(Module("PacketParse", optimize: false).Functions.Single(f => f.Name == "PacketParse.Read"), diagnostics)!;
        var optimized = BackendCompiler.Compile(Module("PacketParse").Functions.Single(f => f.Name == "PacketParse.Parse"), diagnostics)!;

        // The plain translation spills the record's pointer and reloads it for every field it writes. Optimized, Read is part of the program that
        // calls it, and all the stack the two need is the eight bytes of the map's key.
        Assert.Equal(8, plain.SpillBytes);
        Assert.Equal((0, 8), (optimized.SpillBytes, optimized.FrameBytes));
        Assert.Equal(1, Disassembler.Format(optimized).Split('\n').Count(l => l.Contains("(r10 -")));
    }

    [Fact]
    public void A_spilled_value_is_not_reloaded_into_the_register_that_still_holds_it()
    {
        // Six values live across three calls and four registers a call keeps: the map value's pointer is one of the two on the stack.
        var lines = Lines("Subprograms", "KeepsValuesAcrossCalls");

        var lookup = lines.IndexOf("call 0x1");
        Assert.Equal(["*(u64 *)(r10 - 0x10) = r0", "if r0 == 0x0 goto +0x1b"], lines.Skip(lookup + 1).Take(2));
        // Every slot that is written is read somewhere: a store nothing reads is not made.
        var written = lines.Select(l => Regex.Match(l, @"^\*\(u64 \*\)\((r10 - 0x[0-9a-f]+)\) = r\d$")).Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct();
        Assert.All(written, slot => Assert.Contains(lines, l => l.EndsWith($"= *(u64 *)({slot})", StringComparison.Ordinal)));
    }

    [Fact]
    public void Optimizing_never_makes_a_program_larger_or_its_stack_deeper()
    {
        var plain = ProgramSizes.CompileFixtures(optimize: false);
        var optimized = ProgramSizes.CompileFixtures();
        var worse = new List<string>();
        var (before, after) = (0, 0);
        foreach (var (name, module) in optimized)
        {
            // A program with everything it calls, since a function may be part of its caller once optimized: a program is loaded with its own copy
            // of what it calls, so this is what each costs.
            var was = plain[name].Functions.ToDictionary(f => f.Name);
            foreach (var program in module.Functions.Where(f => f.Source.Program is not null))
            {
                var old = ProgramSizes.WithCalls(was[program.Name], plain[name]);
                var now = ProgramSizes.WithCalls(program, module);
                before += old.Slots;
                after += now.Slots;
                if (now.Slots > old.Slots || now.Stack > old.Stack)
                    worse.Add($"{program.Name}: {old} plain, {now} optimized");
                Assert.True(now.Slots <= old.Slots + LoopUnroller.MostLonger && now.Stack <= old.Stack, $"{program.Name}: {old} plain, {now} optimized");
            }
        }

        // But for a loop over a packet written as its rounds, which is instructions for time and is bounded: the twenty rounds of this one, where
        // clang's build of the same program is 115 instructions.
        Assert.Equal(["LoopOverPacket.Run: 41 slots, 16 bytes of stack plain, 116 slots, 8 bytes of stack optimized"], worse);
        Assert.True(after * 10 < before * 9, $"{before} slots plain, {after} optimized"); // and a tenth smaller over all of them, at the least
    }

    // ------------------------------------------------------------ every listing, instruction by instruction

    private const byte Call = 0x85, Exit = 0x95, LdImm64 = 0x18;

    private static int Class(byte opcode) => opcode & 0x07;

    private static bool IsJump(Nbpf.Core.Insns.BpfInsn i) => Class(i.OpCode) is 0x05 or 0x06 && i.OpCode != Call && i.OpCode != Exit;

    /// <summary>The instructions some jump goes to: where a scan along a straight line has to stop.</summary>
    private static HashSet<int> Targets(Nbpf.Core.Insns.BpfInsn[] code)
    {
        var targets = new HashSet<int>();
        for (var i = 0; i < code.Length; i++)
        {
            if (IsJump(code[i]))
                targets.Add(i + 1 + code[i].Offset);
            if (code[i].OpCode == LdImm64)
                i++;
        }

        return targets;
    }

    /// <summary>Whether an instruction writes a register, and if it does whether what it writes has its upper half clear (null: it copies another register).</summary>
    private static (bool Writes, bool? Clear) Write(Nbpf.Core.Insns.BpfInsn i, int register)
    {
        var (dst, src, op, uses) = ((int)i.Dst, (int)i.Src, i.OpCode & 0xF0, (i.OpCode & 0x08) != 0);
        switch (Class(i.OpCode))
        {
            case 0x04 when dst == register: // 32-bit arithmetic, and a byte swap
                return (true, op != 0xD0 || i.Imm != 64);
            case 0x07 when dst == register:
                if (op == 0xB0)
                    return (true, uses ? null : i.Imm >= 0);
                return (true, (op == 0x50 && !uses && i.Imm >= 0) || (op == 0x70 && !uses && i.Imm >= 32));
            case 0x01 when dst == register: // a load
                return (true, (i.OpCode & 0x18) != 0x18);
            case 0x00 when dst == register:
                return (true, false);
            case 0x03 when src == register && (i.OpCode & 0xE0) == 0xC0 && (i.Imm & 1) != 0: // a fetching atomic
                return (true, false);
            case 0x05 when i.OpCode == Call && register <= 5:
                return (true, false); // the result, and the registers a call leaves undefined
            default:
                return (false, null);
        }
    }

    /// <summary>Whether an instruction reads all 64 bits of a register (true), only its lower half (false), or does not read it (null).</summary>
    private static bool? Reads(Nbpf.Core.Insns.BpfInsn i, int register)
    {
        var (dst, src, op, uses) = ((int)i.Dst, (int)i.Src, i.OpCode & 0xF0, (i.OpCode & 0x08) != 0);
        switch (Class(i.OpCode))
        {
            case 0x04: // 32-bit arithmetic
                return (op != 0xB0 && dst == register) || (uses && src == register && op is not (0x80 or 0xD0)) ? op == 0xD0 && i.Imm == 64 : null;
            case 0x07:
                return (op != 0xB0 && dst == register) || (uses && src == register && op != 0x80) ? true : null;
            case 0x01:
                return src == register ? true : null; // an address
            case 0x02:
                return dst == register ? true : null;
            case 0x03:
                if (dst == register)
                    return true;
                return src == register ? (i.OpCode & 0x18) == 0x18 : null;
            case 0x05 when i.OpCode == Call:
                return register is >= 1 and <= 5 ? true : null; // an argument, which the callee may read whole
            case 0x05 when i.OpCode == Exit:
                return register == 0 ? true : null;
            case 0x05 or 0x06 when IsJump(i) && op != 0x00:
                return dst == register || (uses && src == register) ? Class(i.OpCode) == 0x05 : null;
            default:
                return null;
        }
    }

    private static IEnumerable<(string Name, Nbpf.Core.Insns.BpfInsn[] Code)> EveryFunction() =>
        ProgramSizes.CompileFixtures().SelectMany(m => m.Value.Functions.Select(f => ($"{m.Key}: {f.Name}", f.Instructions)));

    /// <summary>What runs just before an instruction: the one above it, unless that never falls through, and every jump to it. Empty at the function's start.</summary>
    private static List<int> Before(Nbpf.Core.Insns.BpfInsn[] code, int here)
    {
        var before = new List<int>();
        var above = here - 1;
        if (above >= 1 && code[above - 1].OpCode == LdImm64)
            above--; // the second slot of an ld_imm64
        if (above >= 0 && code[above].OpCode != Exit && !(IsJump(code[above]) && (code[above].OpCode & 0xF0) == 0x00))
            before.Add(above);
        for (var jump = 0; jump < code.Length; jump++)
        {
            if (code[jump].OpCode == LdImm64)
                jump++;
            else if (IsJump(code[jump]) && jump + 1 + code[jump].Offset == here)
                before.Add(jump);
        }

        return before;
    }

    /// <summary>What runs just after an instruction.</summary>
    private static List<int> After(Nbpf.Core.Insns.BpfInsn[] code, int here)
    {
        var inst = code[here];
        if (inst.OpCode == Exit)
            return [];
        var next = here + (inst.OpCode == LdImm64 ? 2 : 1);
        if (!IsJump(inst))
            return next < code.Length ? [next] : [];
        var target = here + 1 + inst.Offset;
        return (inst.OpCode & 0xF0) == 0x00 ? [target] : [target, next];
    }

    /// <summary>
    /// The instructions that wrote the value a register holds at <paramref name="at"/>, on every path to it, through copies to what wrote the register
    /// copied. -1 stands for the function's start, where the register holds what the caller left.
    /// </summary>
    private static HashSet<int> Writers(Nbpf.Core.Insns.BpfInsn[] code, int at, int register)
    {
        var writers = new HashSet<int>();
        var seen = new HashSet<(int, int)>();
        var work = new Stack<(int At, int Register)>([(at, register)]);
        while (work.Count > 0)
        {
            var (here, tracked) = work.Pop();
            if (!seen.Add((here, tracked)))
                continue;
            var before = Before(code, here);
            if (before.Count == 0)
                writers.Add(-1);
            foreach (var earlier in before)
            {
                var (writes, clears) = Write(code[earlier], tracked);
                if (!writes)
                    work.Push((earlier, tracked));
                else if (clears is null)
                    work.Push((earlier, (int)code[earlier].Src)); // a copy: whatever wrote its source
                else
                    writers.Add(earlier);
            }
        }

        return writers;
    }

    /// <summary>
    /// Whether, on some path from after <paramref name="at"/>, all 64 bits of the value a register holds there are read before the register is written:
    /// by a 64-bit comparison, as an address, by an 8-byte store, a shift right or a division, as an argument, at the exit. The value is followed into a
    /// copy of it, and into the result of 64-bit arithmetic whose upper half comes from it. Returns the instruction that reads it, or -1.
    /// </summary>
    private static int ReadWhole(Nbpf.Core.Insns.BpfInsn[] code, int at, int register)
    {
        var seen = new HashSet<(int, int)>();
        var work = new Stack<(int At, int Register)>(After(code, at).Select(next => (next, register)));
        while (work.Count > 0)
        {
            var (here, tracked) = work.Pop();
            if (!seen.Add((here, tracked)))
                continue;
            var inst = code[here];
            var (dst, src, op, uses) = ((int)inst.Dst, (int)inst.Src, inst.OpCode & 0xF0, (inst.OpCode & 0x08) != 0);
            if (Class(inst.OpCode) == 0x07 && op is 0xB0 or 0x00 or 0x10 or 0x20 or 0x40 or 0x50 or 0x60 or 0xA0)
            {
                // A copy, or arithmetic whose result's upper half comes from the operands' upper halves: the value goes on in the destination.
                var shiftedOut = op == 0x60 && !uses && inst.Imm >= 32;
                var feeds = (uses && src == tracked) || (op != 0xB0 && dst == tracked);
                if (feeds && !shiftedOut)
                {
                    foreach (var next in After(code, here))
                        work.Push((next, dst));
                }

                if (dst == tracked)
                    continue; // written, or carried on above
                foreach (var next in After(code, here))
                    work.Push((next, tracked));
                continue;
            }

            if (Reads(inst, tracked) == true)
                return here;
            if (Write(inst, tracked).Writes)
                continue;
            foreach (var next in After(code, here))
                work.Push((next, tracked));
        }

        return -1;
    }

    /// <summary>Whether what an instruction writes fits the low bits a mask keeps, so that the mask after it changes nothing.</summary>
    private static bool Narrow(Nbpf.Core.Insns.BpfInsn writer, int mask)
    {
        var width = writer.OpCode & 0x18;
        return (Class(writer.OpCode) == 0x01 && (width == 0x10 || (width == 0x08 && mask == 0xFFFF)))   // a load of that many bytes or fewer
            || (writer.OpCode == 0xDC && writer.Imm == 16 && mask == 0xFFFF)                               // a swap to 16 bits
            || (writer.OpCode is 0x54 or 0xB4 && writer.Imm >= 0 && writer.Imm <= mask);                   // a mask or a constant within it
    }

    /// <summary>
    /// A proof for every <c>wN = wN</c> and every <c>&amp;= 0xff</c> or <c>&amp;= 0xffff</c> the compiler writes for any fixture, over all the paths of its
    /// function. A <c>wN = wN</c> is needed when both hold: on some path to it the register was last written by something that can leave its upper half
    /// set (a call, an 8-byte load, 64-bit arithmetic, or the caller), and on some path from it all 64 bits are read before the register is written
    /// again. A mask is needed when on some path to it the register was last written by something that can set bits outside the mask. One for which
    /// that does not hold fails the test. The proofs are written to the test's output, one line each.
    /// </summary>
    [Fact]
    public void Every_move_and_mask_left_in_a_listing_is_shown_to_be_needed()
    {
        var needless = new List<string>();
        var proofs = new List<string>();
        foreach (var (name, code) in EveryFunction())
        {
            for (var at = 0; at < code.Length; at++)
            {
                var inst = code[at];
                if (inst.OpCode == LdImm64)
                {
                    at++;
                    continue;
                }

                var register = (int)inst.Dst;
                string Writer(int w) => w < 0 ? "the caller" : $"instruction {w}";
                if (inst.OpCode == 0xBC && inst.Dst == inst.Src && inst.Offset == 0)
                {
                    var dirty = Writers(code, at, register).Where(w => w < 0 || Write(code[w], register).Clear != true).ToList();
                    var reader = ReadWhole(code, at, register);
                    if (dirty.Count == 0)
                        needless.Add($"{name}, {at}: w{register} = w{register}, and every write that reaches it leaves the upper half clear");
                    else if (reader < 0)
                        needless.Add($"{name}, {at}: w{register} = w{register}, and nothing reads the upper half afterwards");
                    else
                        proofs.Add($"{name}, {at}: w{register} = w{register}: the upper half may be set by {Writer(dirty[0])}, and instruction {reader} reads all 64 bits");
                }
                else if (inst.OpCode == 0x54 && inst.Imm is 0xFF or 0xFFFF)
                {
                    var wide = Writers(code, at, register).Where(w => w < 0 || !Narrow(code[w], inst.Imm)).ToList();
                    if (wide.Count == 0)
                        needless.Add($"{name}, {at}: w{register} &= 0x{inst.Imm:x}, and every write that reaches it is that narrow already");
                    else
                        proofs.Add($"{name}, {at}: w{register} &= 0x{inst.Imm:x}: {Writer(wide[0])} can set bits outside it");
                }
            }
        }

        foreach (var proof in proofs)
            output.WriteLine(proof);
        Assert.True(needless.Count == 0, string.Join('\n', needless));
        Assert.NotEmpty(proofs);
    }

    /// <summary>
    /// Around a call: what it returned is not copied out of R0 only to be tested and dropped, and no register is moved onto itself. A copy of the result
    /// into a register a call keeps (R6 to R9), or into an argument register of the next call, is the value being put where it is needed.
    /// </summary>
    [Fact]
    public void No_listing_copies_a_call_s_result_only_to_test_it()
    {
        var needless = new List<string>();
        foreach (var (name, code) in EveryFunction())
        {
            var targets = Targets(code);
            for (var at = 0; at + 2 < code.Length; at++)
            {
                if (code[at].OpCode == LdImm64)
                {
                    at++;
                    continue;
                }

                var inst = code[at];
                if (inst.OpCode == 0xBF && inst.Dst == inst.Src && inst.Offset == 0)
                    needless.Add($"{name}, instruction {at}: r{(int)inst.Dst} = r{(int)inst.Dst}");
                // call; rN = r0 (N a register a call does not keep); a test of rN; and rN is not read again before it is written or the line ends.
                if (inst.OpCode != Call || code[at + 1].OpCode != 0xBF || (int)code[at + 1].Src != 0 || (int)code[at + 1].Dst is 0 or >= 6 || !IsJump(code[at + 2]))
                    continue;
                var copy = (int)code[at + 1].Dst;
                if ((int)code[at + 2].Dst != copy)
                    continue;
                var readAgain = false;
                for (var on = at + 3; on < code.Length && !targets.Contains(on); on++)
                {
                    if (Reads(code[on], copy) is not null)
                    {
                        readAgain = true;
                        break;
                    }

                    if (Write(code[on], copy).Writes || IsJump(code[on]) || code[on].OpCode == Exit)
                    {
                        // Where the line goes on over a jump the copy may be read there: only a line that ends settles it.
                        readAgain = IsJump(code[on]);
                        break;
                    }
                }

                if (!readAgain)
                    needless.Add($"{name}, instruction {at + 1}: r{copy} = r0, tested and not read again");
            }
        }

        Assert.True(needless.Count == 0, string.Join('\n', needless));
    }

    /// <summary>
    /// A caller drops the truncation of what a function of the program returned as 32 bits, because the callee is trusted to have cleared the upper half
    /// of R0. So every exit of every such function is reached with R0 just written by something that clears it: a 32-bit operation or move, a load of four
    /// bytes or less, a non-negative immediate, or a call of another such function.
    /// </summary>
    [Fact]
    public void A_function_that_returns_32_bits_returns_them_with_the_upper_half_clear()
    {
        var unclear = new List<string>();
        foreach (var (name, module) in ProgramSizes.CompileFixtures())
        {
            var returns32 = module.Functions.Where(f => f.Source.ReturnShape == IrShape.I32).ToDictionary(f => f.Name);
            foreach (var function in returns32.Values.Where(f => f.Source.Program is null))
            {
                var code = function.Instructions;
                var targets = Targets(code);
                var callsOf32 = function.Relocations.Where(r => r.Kind == RelocKind.Call && r.Target is IrFunction callee && returns32.ContainsKey(callee.Name)).Select(r => r.Index).ToHashSet();
                for (var at = 0; at < code.Length; at++)
                {
                    if (code[at].OpCode == LdImm64)
                    {
                        at++;
                        continue;
                    }

                    if (code[at].OpCode != Exit)
                        continue;
                    // Backward over every path to the exit, to each instruction that wrote R0 last; through a copy, to what wrote the register copied.
                    var clear = true;
                    var seen = new HashSet<(int, int)>();
                    var work = new Stack<(int At, int Register)>([(at, 0)]);
                    while (work.Count > 0 && clear)
                    {
                        var (here, register) = work.Pop();
                        if (!seen.Add((here, register)))
                            continue;
                        // What runs just before `here`: the instruction above it, unless that one never falls through, and every jump to it.
                        var before = new List<int>();
                        var above = here - 1;
                        if (above >= 1 && code[above - 1].OpCode == LdImm64)
                            above--; // the second slot of an ld_imm64
                        if (above >= 0 && code[above].OpCode != Exit && !(IsJump(code[above]) && (code[above].OpCode & 0xF0) == 0x00))
                            before.Add(above);
                        for (var jump = 0; jump < code.Length; jump++)
                        {
                            if (code[jump].OpCode == LdImm64)
                                jump++;
                            else if (IsJump(code[jump]) && jump + 1 + code[jump].Offset == here)
                                before.Add(jump);
                        }

                        if (before.Count == 0)
                            clear = false; // the function's start: R0 was never written
                        foreach (var earlier in before)
                        {
                            if (register == 0 && callsOf32.Contains(earlier))
                                continue;
                            var (writes, clears) = Write(code[earlier], register);
                            if (!writes)
                                work.Push((earlier, register));
                            else if (clears is null)
                                work.Push((earlier, (int)code[earlier].Src));
                            else if (clears == false)
                                clear = false;
                        }
                    }
                    if (!clear)
                        unclear.Add($"{name}: {function.Name}, the exit at {at}");
                }
            }
        }

        Assert.True(unclear.Count == 0, string.Join('\n', unclear));
    }

    // ------------------------------------------------------------ the same answers

    private static (long Action, string Map) Run(IrModule module, string program, string map, int valueSize, bool tc, byte[] frame)
    {
        var diagnostics = new DiagnosticBag();
        var root = module.Functions.Single(f => f.Name == program);
        var functions = Programs.Closure(root, diagnostics);
        Assert.Empty(diagnostics);
        var environment = map == "drops" ? new XdpEnvironment(blockedPort: 13132) : new XdpEnvironment { TrafficControl = tc };
        var values = map == "drops" ? environment.Drops : environment.AddMap(map, keySize: 4, valueSize: valueSize, maxEntries: 1);
        var action = environment.Run(functions[root.Name], frame, functions);
        return (action, Convert.ToHexString(values.Bytes(0)));
    }

    [Theory]
    [InlineData("XdpDrop", "Filter", "drops", 8, false)]
    [InlineData("PacketParse", "Parse", "parsed", 40, false)]
    [InlineData("PacketParse", "ParseTc", "parsed", 40, true)]
    [InlineData("PacketParse", "ParseRaw", "parsed", 40, false)]
    [InlineData("PacketParse", "ParseRawTc", "parsed", 40, true)]
    [InlineData("PacketRewrite", "Rewrite", "after", 16, false)]
    [InlineData("LoopOverPacket", "Run", "total", 8, false)]
    [InlineData("TcClassifier", "Classify", "seen", 8, true)]
    [InlineData("InlinedCalls", "CalledOnce", "seen", 16, false)]
    [InlineData("InlinedCalls", "CalledOnceHereToo", "seen", 16, false)]
    [InlineData("InlinedCalls", "ShortEverywhere", "seen", 16, false)]
    [InlineData("InlinedCalls", "LongTwice", "seen", 16, false)]
    [InlineData("InlinedCalls", "LargeFramesInTurn", "seen", 16, false)]
    [InlineData("InlinedCalls", "MarkedNotToBe", "seen", 16, false)]
    [InlineData("RepeatedReads", "FieldReadAgain", "seen", 16, false)]
    [InlineData("RepeatedReads", "PacketWrittenBetween", "seen", 16, false)]
    [InlineData("RepeatedReads", "CallBetween", "seen", 16, false)]
    [InlineData("RepeatedReads", "StoredThenRead", "seen", 16, false)]
    [InlineData("RepeatedReads", "StoredOnTwoWays", "seen", 16, false)]
    [InlineData("RepeatedReads", "StoredInALoop", "seen", 16, false)]
    [InlineData("RepeatedReads", "ComputedTwice", "seen", 16, false)]
    [InlineData("RepeatedReads", "ComputedAfterAComparison", "seen", 16, false)]
    public void An_optimized_program_gives_the_answers_of_the_plain_translation(string fixture, string program, string map, int valueSize, bool tc)
    {
        var plain = Module(fixture, optimize: false);
        var optimized = Module(fixture);
        var frames = Frames.All().Select(f => f.Frame)
            .Append(PacketBuilder.Udp()).Append(PacketBuilder.Udp(destPort: 80)).Append(PacketBuilder.Udp(ihl: 15)).ToList();
        var answers = new HashSet<(long, string)>();
        foreach (var whole in frames)
        {
            for (var length = 0; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                var expected = Run(plain, $"{fixture}.{program}", map, valueSize, tc, frame);
                var actual = Run(optimized, $"{fixture}.{program}", map, valueSize, tc, frame);
                Assert.True(expected == actual, $"{fixture}.{program}, {length} bytes of {Convert.ToHexString(whole)}: plain {expected}, optimized {actual}");
                answers.Add(expected);
            }
        }

        Assert.True(answers.Count >= 2, string.Join(" ", answers));
    }
}
