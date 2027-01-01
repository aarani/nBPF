using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// Reads the fields of a header from the packet where it lies, when the copy <c>TryRead</c> makes of it is not needed.
/// <para><c>p.TryRead(out Iphdr ip)</c> says: check that the header is there and copy it to <c>ip</c>. A program that then only reads fields of <c>ip</c>
/// does not need the copy, as long as each field it reads is still in the packet what it was when the copy would have been made. This pass proves that, local
/// by local, and where it holds makes the <c>TryRead</c> the check alone (a <c>Has</c>) and each read of the local a read of the packet, through the pointer
/// the check compared (a <c>RefAt</c> the check covers). The local then has no use and takes no stack.</para>
/// <para>A local qualifies when its address goes nowhere: every use of it is the destination of a whole <c>TryRead</c>, or a load of some of its bytes. For
/// such a local the pass follows, along every path, what it holds: nothing known; the zeroes a failed <c>TryRead</c> left; the result of one <c>TryRead</c>
/// whose outcome has not been branched on; or the bytes one <c>TryRead</c> copied, with nothing since that may have changed or moved the packet
/// (<see cref="PacketWrites"/>). A load that finds the last reads the packet, and one that finds the zeroes is the constant 0. Where every load of the local
/// is one of these, the local is gone.</para>
/// <para>A load that finds neither is one the packet may have changed under: it has to read what the header was when it was read. For those, the fields they
/// read are saved when the header is read, each in a local of its own size, and the header itself is still not copied (<c>RewriteInPart</c>). Where that
/// cannot be done the local keeps its copy and all of its loads. Either way the program sees what the copy held, whatever was written to the packet
/// afterwards.</para>
/// <para>The values the moved read uses (the cursor and the offset of the <c>TryRead</c>) are the ones the <c>TryRead</c> used: it is on every path to the
/// read, so nothing it was computed from can have been computed again in between.</para>
/// </summary>
internal static class HeaderReads
{
    /// <summary>Runs over every function; <paramref name="callersFirst"/> is in call order, callers before what they call.</summary>
    internal static void Run(IReadOnlyList<IrFunction> callersFirst)
    {
        var writes = new PacketWrites(callersFirst);
        foreach (var function in callersFirst)
            new Pass(function, writes).Run();
    }

    private enum Holds
    {
        /// <summary>Not looked at yet: the identity of the meet.</summary>
        Unvisited,

        /// <summary>Nothing that lets a read be moved.</summary>
        Unknown,

        /// <summary>Zeroes: the <c>TryRead</c> failed.</summary>
        Zero,

        /// <summary>What a <c>TryRead</c> left, succeeded or not: its result has not been branched on yet.</summary>
        Pending,

        /// <summary>The bytes a <c>TryRead</c> that succeeded copied, which the packet still has there.</summary>
        Copied,
    }

    private readonly record struct Fact(Holds Holds, IrInst? Read = null)
    {
        internal static readonly Fact Unknown = new(Holds.Unknown);

        internal Fact Meet(Fact other) =>
            Holds == Holds.Unvisited ? other
            : other.Holds == Holds.Unvisited || this == other ? this
            : Unknown;
    }

    private sealed class Pass(IrFunction function, PacketWrites writes)
    {
        private readonly List<IrSlot> _slots = [];
        private readonly Dictionary<IrSlot, int> _index = [];
        private readonly Dictionary<IrBlock, Fact[]> _out = [];

        /// <summary>What each load of a candidate local finds there.</summary>
        private readonly Dictionary<IrInst, Fact> _loads = [];
        private bool _blocksAdded;

        internal void Run()
        {
            FindCandidates();
            if (_slots.Count == 0)
                return;

            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var block in function.Blocks)
                {
                    var state = In(block);
                    foreach (var inst in block.Insts)
                        Transfer(inst, state, record: false);
                    if (!_out.TryGetValue(block, out var before) || !before.SequenceEqual(state))
                    {
                        _out[block] = state;
                        changed = true;
                    }
                }
            }

            foreach (var block in function.Blocks)
            {
                var state = In(block);
                foreach (var inst in block.Insts)
                    Transfer(inst, state, record: true);
            }

            var loadsOf = _loads.Keys.GroupBy(l => Slot(l.Operands[0])!.Value.Slot).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var slot in _slots)
            {
                var loads = loadsOf.GetValueOrDefault(slot) ?? [];
                if (loads.All(l => _loads[l].Holds is Holds.Copied or Holds.Zero))
                    Rewrite(slot, loads);
                else
                    RewriteInPart(slot, loads);
            }

            if (_blocksAdded)
                Inliner.Finish(function);
        }

        // ------------------------------------------------------------------ which locals

        private static (IrSlot Slot, long Offset)? Slot(IrInst pointer) => SlotAddress.Of(pointer);

        private static bool IsStep(IrInst inst) => SlotAddress.IsStep(inst);

        private static int SizeOf(MemType type) => SlotAddress.SizeOf(type);

        /// <summary>The locals whose address is only ever the destination of a whole <c>TryRead</c> or what a load reads from.</summary>
        private void FindCandidates()
        {
            var read = new HashSet<IrSlot>();
            var escaped = new HashSet<IrSlot>();
            foreach (var inst in function.Instructions)
            {
                for (var i = 0; i < inst.Operands.Count; i++)
                {
                    if (Slot(inst.Operands[i]) is not var (slot, offset))
                        continue;

                    var fine = inst.Op switch
                    {
                        Op.PacketTryRead when i == 2 => offset == 0 && inst.Imm == slot.Size,
                        Op.Load when i == 0 => inst.Aux is null && offset + inst.Imm >= 0 && offset + inst.Imm + SizeOf(inst.MemType) <= slot.Size,
                        Op.Binary => i == 0 && IsStep(inst), // an address on the way to one of the two
                        _ => false,
                    };
                    if (!fine)
                        escaped.Add(slot);
                    else if (inst.Op == Op.PacketTryRead)
                        read.Add(slot);
                }
            }

            foreach (var slot in function.Slots.Where(s => read.Contains(s) && !escaped.Contains(s)))
            {
                _index[slot] = _slots.Count;
                _slots.Add(slot);
            }
        }

        // ------------------------------------------------------------------ what a local holds

        private Fact[] In(IrBlock block)
        {
            var state = new Fact[_slots.Count];
            if (block == function.Entry)
            {
                Array.Fill(state, Fact.Unknown);
                return state;
            }

            foreach (var pred in block.Preds.Distinct())
            {
                if (!_out.TryGetValue(pred, out var left))
                    continue;
                // Every edge from the predecessor: a switch may reach the block more than once, and a branch both ways.
                var edges = pred.Terminator!.Targets.Select((target, position) => (target, position)).Where(e => e.target == block);
                foreach (var (_, position) in edges)
                {
                    for (var i = 0; i < state.Length; i++)
                        state[i] = state[i].Meet(Along(pred, position, left[i]));
                }
            }

            return state;
        }

        /// <summary>What a fact becomes along one edge out of a block: a branch on a pending read's result says whether the copy was made.</summary>
        private static Fact Along(IrBlock pred, int target, Fact fact)
        {
            if (fact.Holds != Holds.Pending)
                return fact;
            if (pred.Terminator is not { Op: Op.Branch } branch || branch.Targets[0] == branch.Targets[1] || Succeeded(branch.Operands[0], fact.Read!) is not { } whenTrue)
                return fact;
            return (target == 0) == whenTrue ? new Fact(Holds.Copied, fact.Read) : new Fact(Holds.Zero);
        }

        /// <summary>Whether <paramref name="condition"/> being true says the read succeeded (true) or failed (false); null when it says neither.</summary>
        private static bool? Succeeded(IrInst condition, IrInst read)
        {
            if (condition == read)
                return true;
            if (condition is { Op: Op.Compare } compare && compare.CmpOp is CmpOp.Eq or CmpOp.Ne && compare.Operands[1] is { Op: Op.Const, Imm: 0 }
                && Succeeded(compare.Operands[0], read) is { } inner)
                return compare.CmpOp == CmpOp.Ne ? inner : !inner;
            return null;
        }

        private void Transfer(IrInst inst, Fact[] state, bool record)
        {
            if (inst.Op == Op.Load && Slot(inst.Operands[0]) is var (read, _) && _index.TryGetValue(read, out var from))
            {
                if (record)
                    _loads[inst] = state[from];
                return;
            }

            if (writes.Changes(function, inst))
            {
                // The packet may no longer hold what was copied. Zeroes stay zeroes.
                for (var i = 0; i < state.Length; i++)
                {
                    if (state[i].Holds is Holds.Copied or Holds.Pending)
                        state[i] = Fact.Unknown;
                }
            }

            if (inst.Op == Op.PacketTryRead && Slot(inst.Operands[2]) is var (written, _) && _index.TryGetValue(written, out var into))
                state[into] = new Fact(Holds.Pending, inst);
        }

        // ------------------------------------------------------------------ rewriting

        private void Rewrite(IrSlot slot, List<IrInst> loads)
        {
            foreach (var load in loads)
                ReadWhereItLies(load);
            // The reads are checks now, and nothing refers to the local.
            foreach (var inst in function.Instructions)
            {
                if (inst.Op == Op.PacketTryRead && Slot(inst.Operands[2]) is var (into, _) && into == slot)
                {
                    inst.Op = Op.PacketHas;
                    inst.Operands.RemoveAt(2);
                    inst.Aux = null;
                }
            }

            Forget(slot);
        }

        /// <summary>A load that finds the packet as the read left it reads the packet, and one on the path where the read failed is zero.</summary>
        private void ReadWhereItLies(IrInst load)
        {
            var fact = _loads[load];
            var offset = Slot(load.Operands[0])!.Value.Offset + load.Imm;
            if (fact.Holds == Holds.Zero)
            {
                // default(T): the field is 0.
                load.Op = Op.Const;
                load.Operands.Clear();
                (load.Imm, load.Sub, load.Aux) = (0, 0, null);
                return;
            }

            var at = Place(fact.Read!, load);
            load.Block.Insts.Insert(load.Block.Insts.IndexOf(load), at);
            load.Operands[0] = at;
            load.Imm = offset;
        }

        /// <summary>The place in the packet a read checked, for an instruction to read through.</summary>
        private static IrInst Place(IrInst check, IrInst forWhat)
        {
            var at = new IrInst(Op.PacketRefAt, IrShape.Ptr)
            {
                Imm = check.Imm,
                Kind = PtrKind.Packet,
                Loc = forWhat.Loc,
                Block = forWhat.Block,
                // The check this is inside, which for an offset that is not a constant is whose pointer it has to use.
                Aux = new PacketCover(check, 0),
            };
            at.Operands.Add(check.Operands[0]);
            at.Operands.Add(check.Operands[1]);
            return at;
        }

        /// <summary>Takes away the addresses of a local that nothing uses any more, and the local.</summary>
        private void Forget(IrSlot slot)
        {
            var used = new HashSet<IrInst>(function.Instructions.SelectMany(i => i.Operands));
            bool removed;
            do
            {
                removed = false;
                foreach (var block in function.Blocks)
                {
                    var before = block.Insts.Count;
                    block.Insts.RemoveAll(i => !used.Contains(i) && Slot(i) is var (of, _) && of == slot);
                    removed |= block.Insts.Count != before;
                }

                if (removed)
                    used = new HashSet<IrInst>(function.Instructions.SelectMany(i => i.Operands));
            }
            while (removed);

            function.Slots.Remove(slot);
        }

        /// <summary>
        /// A local that is read after the packet may have changed. The reads before that still find the packet as it was and read it where it lies; for the
        /// others, only the fields they read are saved when the header is read, each in a local of its own size (which a later pass keeps in a register
        /// where nothing is in the way), and are zero where the read failed. The header itself is not copied.
        /// <para>For that the read has to be branched on where it is made, so that there is a place that is reached only when it succeeded and one only
        /// when it failed: <c>if (!p.TryRead(out ip)) ...</c>. A read whose result is kept for later keeps its copy, and so does a local of which two
        /// fields that are read late share some bytes and not all.</para>
        /// </summary>
        private void RewriteInPart(IrSlot slot, List<IrInst> loads)
        {
            var late = loads.Where(l => _loads[l].Holds is not (Holds.Copied or Holds.Zero)).ToList();
            var fields = late.Select(l => (Offset: Slot(l.Operands[0])!.Value.Offset + l.Imm, Size: SizeOf(l.MemType))).Distinct().ToList();
            if (fields.Any(a => fields.Any(b => a != b && a.Offset < b.Offset + b.Size && b.Offset < a.Offset + a.Size)))
                return;

            // Each read into the local: where it succeeded and where it failed.
            var reads = new List<(IrInst Read, IrInst Branch, int Succeeded, int Failed)>();
            foreach (var read in function.Instructions.Where(i => i.Op == Op.PacketTryRead && Slot(i.Operands[2]) is var (into, _) && into == slot).ToList())
            {
                var block = read.Block;
                if (block.Terminator is not { Op: Op.Branch } branch || branch.Targets[0] == branch.Targets[1] || Succeeded(branch.Operands[0], read) is not { } whenTrue)
                    return;
                // Nothing between the read and the branch but the comparison of its result, and nothing else is made of the result.
                var after = block.Insts.Skip(block.Insts.IndexOf(read) + 1).ToList();
                if (after.Any(i => i != branch && i.Op is not (Op.Compare or Op.Const))
                    || function.Instructions.Any(i => i.Operands.Contains(read) && (i.Block != block || i.Op is not (Op.Compare or Op.Branch))))
                    return;
                reads.Add((read, branch, whenTrue ? 0 : 1, whenTrue ? 1 : 0));
            }

            var saved = fields.ToDictionary(f => f, f => new IrSlot(function.Slots.Count + fields.IndexOf(f), $"{slot.Name}+{f.Offset}", f.Size, f.Size, null));
            function.Slots.AddRange(saved.Values);
            static MemType Sized(int size) => size switch { 1 => MemType.U8, 2 => MemType.U16, 4 => MemType.U32, _ => MemType.U64 };
            IrInst AddressOf(IrSlot field, IrInst forWhat) => new(Op.StackAddr, IrShape.Ptr) { Aux = field, Kind = PtrKind.Stack, Loc = forWhat.Loc, Block = forWhat.Block };

            foreach (var (read, branch, succeeded, failed) in reads)
            {
                var copied = new List<IrInst>();
                var zeroed = new List<IrInst>();
                var place = Place(read, read);
                copied.Add(place);
                foreach (var (field, local) in saved)
                {
                    var shape = field.Size == 8 ? IrShape.I64 : IrShape.I32;
                    var value = new IrInst(Op.Load, shape) { Sub = (int)Sized(field.Size), Imm = field.Offset, Loc = read.Loc };
                    value.Operands.Add(place);
                    var keep = new IrInst(Op.Store, IrShape.Void) { Sub = (int)Sized(field.Size), Loc = read.Loc };
                    var address = AddressOf(local, read);
                    keep.Operands.AddRange([address, value]);
                    copied.AddRange([value, address, keep]);

                    var zero = new IrInst(Op.Const, shape) { Loc = read.Loc };
                    var clear = new IrInst(Op.Store, IrShape.Void) { Sub = (int)Sized(field.Size), Loc = read.Loc };
                    var cleared = AddressOf(local, read);
                    clear.Operands.AddRange([cleared, zero]);
                    zeroed.AddRange([zero, cleared, clear]);
                }

                // The check alone, with what it copied now said after it.
                read.Op = Op.PacketHas;
                read.Operands.RemoveAt(2);
                read.Aux = null;
                Put(copied, read.Block, branch, succeeded);
                Put(zeroed, read.Block, branch, failed);
            }

            foreach (var load in loads)
            {
                if (_loads[load].Holds is Holds.Copied or Holds.Zero)
                {
                    ReadWhereItLies(load);
                    continue;
                }

                var field = (Slot(load.Operands[0])!.Value.Offset + load.Imm, SizeOf(load.MemType));
                var address = AddressOf(saved[field], load);
                load.Block.Insts.Insert(load.Block.Insts.IndexOf(load), address);
                load.Operands[0] = address;
                load.Imm = 0;
            }

            Forget(slot);
        }

        /// <summary>Puts instructions where one side of a branch leads and nothing else does: at the start of that block, or in a block of their own on the way.</summary>
        private void Put(List<IrInst> insts, IrBlock from, IrInst branch, int side)
        {
            var to = branch.Targets[side];
            if (to.Preds.Count != 1)
            {
                var between = new IrBlock(function.Blocks.Max(b => b.Id) + 1);
                var on = new IrInst(Op.Jump, IrShape.Void) { Loc = branch.Loc, Block = between };
                on.Targets.Add(to);
                between.Insts.Add(on);
                between.Preds.Add(from);
                to.Preds[to.Preds.IndexOf(from)] = between;
                branch.Targets[side] = between;
                function.Blocks.Add(between);
                _blocksAdded = true;
                to = between;
            }

            foreach (var inst in insts)
                inst.Block = to;
            to.Insts.InsertRange(to.Insts.TakeWhile(i => i.Op == Op.Phi).Count(), insts);
        }    }
}
