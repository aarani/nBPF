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
/// (<see cref="PacketWrites"/>). Every load of the local has to find the last, or the zeroes (and is then the constant 0). One load that does not, and the
/// local keeps its copy and all of its loads: the program sees what the copy held, whatever was written to the packet afterwards.</para>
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
            }
        }

        // ------------------------------------------------------------------ which locals

        /// <summary>The slot and offset an address is, through constant additions.</summary>
        private static (IrSlot Slot, long Offset)? Slot(IrInst pointer) => pointer.Op switch
        {
            Op.StackAddr => ((IrSlot)pointer.Aux!, pointer.Imm),
            Op.Binary when IsStep(pointer) => Slot(pointer.Operands[0]) is { } inner ? (inner.Slot, inner.Offset + pointer.Operands[1].Imm) : null,
            _ => null,
        };

        /// <summary>A pointer moved forward by a constant.</summary>
        private static bool IsStep(IrInst inst) =>
            inst is { Op: Op.Binary, Shape: IrShape.Ptr, BinOp: BinOp.Add } && inst.Operands[0].Shape == IrShape.Ptr && inst.Operands[1].Op == Op.Const;

        private static int SizeOf(MemType type) => type switch
        {
            MemType.U8 or MemType.S8 => 1,
            MemType.U16 or MemType.S16 => 2,
            MemType.U32 or MemType.S32 => 4,
            _ => 8,
        };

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
            {
                var fact = _loads[load];
                var offset = Slot(load.Operands[0])!.Value.Offset + load.Imm;
                if (fact.Holds == Holds.Zero)
                {
                    // default(T): the field is 0.
                    load.Op = Op.Const;
                    load.Operands.Clear();
                    (load.Imm, load.Sub, load.Aux) = (0, 0, null);
                    continue;
                }

                var check = fact.Read!;
                var at = new IrInst(Op.PacketRefAt, IrShape.Ptr)
                {
                    Imm = check.Imm,
                    Kind = PtrKind.Packet,
                    Loc = load.Loc,
                    Block = load.Block,
                    // The check this is inside, which for an offset that is not a constant is whose pointer it has to use.
                    Aux = new PacketCover(check, 0),
                };
                at.Operands.Add(check.Operands[0]);
                at.Operands.Add(check.Operands[1]);
                load.Block.Insts.Insert(load.Block.Insts.IndexOf(load), at);
                load.Operands[0] = at;
                load.Imm = offset;
            }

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
    }
}
