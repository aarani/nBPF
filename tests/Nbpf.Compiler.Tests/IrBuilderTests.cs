using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What the front end produces for the XDP fixture, and the invariants it keeps: the translation as it is before the optimizer rewrites any of it
/// (<see cref="HeaderReadTests"/> has what the optimizer then makes of the header reads).
/// </summary>
public class IrBuilderTests
{
    private static readonly Lazy<(IrModule Module, DiagnosticBag Diagnostics)> Compiled = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics), m => m.Name.EndsWith("XdpDrop", StringComparison.Ordinal));
        return (new IlToIr(model, diagnostics, Plain).BuildModule(), diagnostics);
    });

    /// <summary>The plain translation: no optimization.</summary>
    private static readonly Nbpf.Compiler.Helpers.CompilerOptions Plain = new() { Optimize = false };

    private static IrModule Module => Compiled.Value.Module;

    private static IrFunction Filter => Assert.Single(Module.Functions, f => f.Method.Name == "Filter");

    private static List<IrInst> Insts(Op op) => Filter.Instructions.Where(i => i.Op == op).ToList();

    [Fact]
    public void The_fixture_compiles_without_diagnostics()
    {
        Assert.Empty(Compiled.Value.Diagnostics);
    }

    [Fact]
    public void The_object_model_reads_the_maps_globals_and_programs()
    {
        var obj = Module.Object;

        Assert.Equal("GPL", obj.License);
        var map = Assert.Single(obj.Maps);
        Assert.Equal(("drops", MapKind.Array, "uint", "ulong", 1), (map.Name, map.Kind, map.Key.ToString(), map.Value.ToString(), map.MaxEntries));
        var global = Assert.Single(obj.Globals);
        Assert.Equal(("BlockedPort", true, 13132L), (global.Name, global.ReadOnly, global.Initial));
        var program = Assert.Single(obj.Programs);
        Assert.Equal((ProgramKind.Xdp, "xdp", "Filter"), (program.Kind, program.Section, program.Method.Name));
    }

    [Fact]
    public void The_program_takes_the_context_and_returns_an_int()
    {
        Assert.Equal([IrShape.Ptr], Filter.ParamShapes);
        Assert.Equal(IrShape.I32, Filter.ReturnShape);
        var param = Assert.Single(Insts(Op.Param));
        Assert.Equal(PtrKind.Ctx, param.Kind);
        Assert.Equal(ProgramKind.Xdp, Filter.Program!.Kind);
    }

    [Fact]
    public void The_three_header_reads_become_bounds_checked_packet_reads_into_stack_slots()
    {
        var reads = Insts(Op.PacketTryRead);

        Assert.Equal([14L, 20L, 8L], reads.Select(r => r.Imm));
        Assert.Equal(["Nbpf.Kernel.Structs.Ethhdr", "Nbpf.Kernel.Structs.Iphdr", "Nbpf.Kernel.Structs.Udphdr"], reads.Select(r => (string)r.Aux!));
        Assert.All(reads, r =>
        {
            Assert.Equal(IrShape.Packet, r.Operands[0].Shape);
            Assert.Equal(PtrKind.Stack, r.Operands[2].Kind); // the `out` argument is the address of a local
        });
        Assert.Equal([14, 20, 8], Filter.Slots.Select(s => s.Size));
    }

    [Fact]
    public void Header_getters_are_inlined_into_loads_and_byte_swaps()
    {
        Assert.Empty(Insts(Op.Call));
        // eth.Proto and udp.DestPort: a 16-bit load at the field's offset, then a swap.
        Assert.Equal([12L, 2L], Insts(Op.Load).Where(l => l.MemType == MemType.U16 && l.Operands[0].Kind == PtrKind.Stack).Select(l => l.Imm));
        Assert.Equal([16L, 16L], Insts(Op.Bswap).Select(b => b.Imm));
        // ip.Protocol is the byte at offset 9, ip.HeaderLength the low nibble of the byte at 0, times four.
        Assert.Contains(Insts(Op.Load), l => l.MemType == MemType.U8 && l.Imm == 9);
        Assert.Contains(Insts(Op.Binary), b => b.BinOp == BinOp.And && b.Operands[1].Imm == 15);
    }

    [Fact]
    public void The_rodata_constant_is_a_load_from_a_global()
    {
        var address = Assert.Single(Insts(Op.GlobalAddr));

        Assert.Equal("BlockedPort", ((GlobalInfo)address.Aux!).Name);
        Assert.Equal(PtrKind.Global, address.Kind);
        Assert.Contains(Insts(Op.Load), l => l.Operands[0] == address && l.MemType == MemType.U16);
    }

    [Fact]
    public void The_null_check_refines_the_lookup_and_only_the_refined_pointer_is_dereferenced()
    {
        var lookup = Assert.Single(Insts(Op.MapLookup));
        var refine = Assert.Single(Insts(Op.Refine));
        var value = Assert.Single(Insts(Op.MapValueRef));
        var atomic = Assert.Single(Insts(Op.AtomicAdd));

        Assert.Equal(PtrKind.MapValueOrNull, lookup.Kind);
        Assert.Equal("drops", ((MapInfo)lookup.Aux!).Name);
        Assert.Same(lookup, refine.Operands[0]);
        Assert.Equal(PtrKind.MapValue, refine.Kind);
        Assert.Same(refine, value.Operands[0]);
        Assert.Same(value, atomic.Operands[0]);
        Assert.Equal(MemType.U64, atomic.MemType);
        Assert.Equal(0, atomic.Imm); // Add, not FetchAdd
    }

    [Fact]
    public void A_pointer_checked_before_a_loop_and_reassigned_in_it_is_a_phi_in_the_loop()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".LoopRelookup", StringComparison.Ordinal)));
        var run = Assert.Single(new IlToIr(model, diagnostics).BuildModule().Functions);
        Assert.Empty(diagnostics);

        // What the loop writes through is either lookup, each after its own null check.
        var store = Assert.Single(run.Instructions, i => i.Op == Op.Store);
        var phi = Assert.Single(store.Operands[0].Operands); // MapValueRef
        Assert.Equal(Op.Phi, phi.Op);
        Assert.Equal(run.Instructions.Where(i => i.Op == Op.MapLookup), phi.Operands.Select(o => { Assert.Equal(Op.Refine, o.Op); return o.Operands[0]; }));
    }

    [Fact]
    public void Every_instruction_carries_its_csharp_line()
    {
        var source = File.ReadAllLines(Filter.Instructions.First(i => i.Loc is not null).Loc!.Value.File);
        var atomic = Assert.Single(Insts(Op.AtomicAdd));
        var lookup = Assert.Single(Insts(Op.MapLookup));

        Assert.All(Filter.Instructions, i => Assert.NotNull(i.Loc));
        Assert.Contains("Atomic.Add", source[atomic.Loc!.Value.Line - 1]);
        Assert.Contains("drops.Lookup", source[lookup.Loc!.Value.Line - 1]);
    }

    [Fact]
    public void The_graph_is_tidy_after_inlining()
    {
        // No block is just a jump: inlined getters leave no trampolines behind.
        Assert.DoesNotContain(Filter.Blocks, b => b.Insts.Count == 1 && b.Insts[0].Op == Op.Jump);
        Assert.Equal(Enumerable.Range(0, Filter.Blocks.Count).Select(i => "b" + i), Filter.Blocks.Select(b => b.Name));
        Assert.Equal(Enumerable.Range(0, Filter.Instructions.Count()), Filter.Instructions.Select(i => i.Id));
    }

    [Fact]
    public void The_verifier_accepts_the_function_and_catches_damage()
    {
        Assert.Empty(IrVerifier.Verify(Filter));

        // Break the invariants one at a time on a fresh copy of the function.
        var diagnostics = new DiagnosticBag();
        var broken = new IlToIr(Module.Object, diagnostics).BuildFunction(Filter.Method)!;
        broken.Blocks[1].Preds.Add(broken.Blocks[2]);
        Assert.Contains(IrVerifier.Verify(broken), p => p.Contains("predecessor list"));

        broken = new IlToIr(Module.Object, diagnostics).BuildFunction(Filter.Method)!;
        var use = broken.Instructions.First(i => i.Op == Op.Load);
        use.Operands[0] = broken.Instructions.Last(i => i.Op == Op.Const); // defined in a block that does not dominate it
        Assert.NotEmpty(IrVerifier.Verify(broken));

        broken = new IlToIr(Module.Object, diagnostics).BuildFunction(Filter.Method)!;
        broken.Blocks[0].Insts.RemoveAt(broken.Blocks[0].Insts.Count - 1);
        Assert.Contains(IrVerifier.Verify(broken), p => p.Contains("not a terminator"));
    }

    [Fact]
    public void The_printer_shows_values_blocks_kinds_and_lines()
    {
        var text = IrPrinter.Print(Filter);

        Assert.Contains("func XdpDrop.Filter(%0: ptr) -> i32  [xdp, section xdp]", text);
        Assert.Contains("%0 = param 0   : ptr<ctx>", text);
        Assert.Contains("packet.tryread", text);
        Assert.Contains("refine.nonnull", text);
        Assert.Contains("ptr<mapvalue?>", text);
        Assert.Contains("; XdpDrop.cs:", text);
        Assert.Contains("slot s0 Filter.V_1: 14 bytes", text);
    }
}

/// <summary>The IL control-flow graph and its stack depths.</summary>
public class IlCfgTests
{
    private static IlCfg Cfg(string method) =>
        IlCfg.Build(IlCorpus.Method(IlCorpus.Fixtures, "Nbpf.Compiler.Fixtures.ControlFlow", method));

    [Fact]
    public void A_ternary_whose_result_is_used_joins_with_one_value_on_the_stack()
    {
        // `n = (n & 1) == 0 ? n >> 1 : 3 * n + 1` leaves the chosen arm on the stack at the join.
        var cfg = Cfg("Collatz");

        Assert.Contains(cfg.Blocks, b => b.EntryDepth == 1 && b.Predecessors.Count == 2);
        Assert.Equal(0, cfg.Entry.EntryDepth);
    }

    [Fact]
    public void Reverse_postorder_puts_every_block_after_its_forward_predecessors_and_loops_have_back_edges()
    {
        var cfg = Cfg("SumTo");
        var position = cfg.ReversePostorder.Select((b, i) => (b, i)).ToDictionary(p => p.b, p => p.i);

        Assert.Same(cfg.Entry, cfg.ReversePostorder[0]);
        var backEdges = cfg.ReversePostorder.SelectMany(b => b.Successors.Where(s => position[s] <= position[b]).Select(s => (b, s))).ToList();
        Assert.Single(backEdges);
    }

    [Fact]
    public void Switch_blocks_have_one_successor_per_case_and_a_default()
    {
        var cfg = Cfg("Switch");
        var switchBlock = cfg.Blocks.Single(b => b.Last.OpCode.Name == "switch");

        // IL switch has a jump table for a dense 0..2 and falls through for the rest.
        Assert.True(switchBlock.Successors.Count >= 4);
    }

    [Fact]
    public void Unreachable_blocks_are_left_out_of_the_order()
    {
        var cfg = Cfg("WhileTrue");

        Assert.All(cfg.ReversePostorder, b => Assert.True(cfg.IsReachable(b)));
    }
}
