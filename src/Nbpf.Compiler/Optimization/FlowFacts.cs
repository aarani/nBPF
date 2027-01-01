using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// What the shape of a function says of its values, for <see cref="ValueRanges"/>: the comparisons with a constant that were decided on the way to a block,
/// and how many times a loop can go round. Only what every supported verifier finds too, in the same instructions:
/// <list type="bullet">
/// <item>A branch on <c>value op constant</c>, both of 32 bits, where the comparison is the branch's own instruction (it is in the branch's block and nothing
/// else reads it, so the selector makes one conditional jump of the two, on the register the value lives in). The verifier narrows that register on each side
/// of the jump. It does not narrow a copy made before the jump, which is why a fact is about the compared value alone and never about what was computed from
/// it earlier; nor the slot of a value that is kept on the stack, which the caller has to rule out (<see cref="ValueRanges.Relied"/>).</item>
/// <item>A loop that an exit test on every iteration ends, where the test compares with a constant a counter that starts at a constant and moves by a
/// constant. The verifier walks such a loop with the counter's exact value in every round, so it leaves when the program would, and a value that grows by
/// a bounded amount a round has grown by at most that many amounts. Not in a loop that calls a kernel function: round an iterator's <c>next</c> a verifier
/// forgets what it knew of the values that changed.</item>
/// </list>
/// </summary>
internal sealed class FlowFacts
{
    /// <summary>The most rounds a loop is walked for: past it a loop is too long for the verifier anyway.</summary>
    private const int MostRounds = 1 << 20;

    private readonly Dictionary<IrBlock, (int In, int Out)> _span = [];
    private readonly Dictionary<IrInst, List<(IrBlock Where, CmpOp Op, IrInst Constant, IrInst Compare)>> _decided = [];
    private readonly Dictionary<IrBlock, Loop> _loops = [];
    private readonly Dictionary<IrInst, int> _uses = [];

    /// <summary>A natural loop and the most times its back edges are taken, or null when no exit test says.</summary>
    internal sealed class Loop(IrBlock header)
    {
        internal IrBlock Header { get; } = header;
        internal HashSet<IrBlock> Blocks { get; } = [header];
        internal List<IrBlock> Latches { get; } = [];
        internal int? Rounds { get; set; }

        /// <summary>The branch that ends the loop after <see cref="Rounds"/> rounds, and whether it stays in the loop when its condition holds.</summary>
        internal IrInst? Test { get; set; }
        internal bool StaysOnTrue { get; set; }
    }

    internal FlowFacts(IrFunction function)
    {
        var blocks = function.Blocks;
        var idom = IrVerifier.Dominators(blocks);
        var children = new Dictionary<IrBlock, List<IrBlock>>();
        foreach (var (block, parent) in idom)
        {
            if (block == parent)
                continue;
            if (!children.TryGetValue(parent, out var list))
                children[parent] = list = [];
            list.Add(block);
        }

        // Numbers that say whether one block dominates another without walking up the tree: a block's span holds the spans of all it dominates.
        var clock = 0;
        var pending = new Stack<(IrBlock Block, int Next)>();
        pending.Push((blocks[0], 0));
        _span[blocks[0]] = (clock++, 0);
        while (pending.Count > 0)
        {
            var (block, next) = pending.Pop();
            if (children.TryGetValue(block, out var below) && next < below.Count)
            {
                pending.Push((block, next + 1));
                _span[below[next]] = (clock++, 0);
                pending.Push((below[next], 0));
            }
            else
            {
                _span[block] = (_span[block].In, clock++);
            }
        }

        foreach (var inst in function.Instructions)
            foreach (var operand in inst.Operands)
                _uses[operand] = _uses.GetValueOrDefault(operand) + 1;

        foreach (var block in blocks)
        {
            if (!_span.ContainsKey(block))
                continue;
            foreach (var target in block.Successors.Distinct())
            {
                // A back edge: into a block that dominates where it comes from.
                if (Dominates(target, block))
                {
                    if (!_loops.TryGetValue(target, out var loop))
                        _loops[target] = loop = new Loop(target);
                    loop.Latches.Add(block);
                }
            }

            if (Decided(block) is not { } branch)
                continue;
            for (var side = 0; side < 2; side++)
            {
                var where = branch.Branch.Targets[side];
                if (where.Preds.Count != 1)
                    continue; // something else comes in there too
                if (!_decided.TryGetValue(branch.Value, out var facts))
                    _decided[branch.Value] = facts = [];
                facts.Add((where, side == 0 ? branch.Op : Negate(branch.Op), branch.Constant, branch.Compare));
            }
        }

        foreach (var loop in _loops.Values)
        {
            var work = new Stack<IrBlock>(loop.Latches);
            while (work.Count > 0)
            {
                var block = work.Pop();
                if (loop.Blocks.Add(block))
                    foreach (var pred in block.Preds)
                        work.Push(pred);
            }
        }

        foreach (var loop in _loops.Values)
            loop.Rounds = Rounds(loop);
    }

    internal bool Dominates(IrBlock a, IrBlock b) =>
        _span.TryGetValue(a, out var outer) && _span.TryGetValue(b, out var inner) && outer.In <= inner.In && inner.Out <= outer.Out;

    /// <summary>The loop <paramref name="block"/> is the header of.</summary>
    internal Loop? LoopAt(IrBlock block) => _loops.GetValueOrDefault(block);

    internal IEnumerable<Loop> Loops => _loops.Values;

    /// <summary>
    /// The comparison a block's branch jumps on, as <c>value op constant</c> for its first target, when it is one the verifier learns from: the branch's own
    /// comparison, of a 32-bit value with a 32-bit constant, going two different ways.
    /// </summary>
    private (IrInst Branch, IrInst Compare, IrInst Value, CmpOp Op, IrInst Constant)? Decided(IrBlock block)
    {
        if (block.Terminator is not { Op: Op.Branch } branch || branch.Targets[0] == branch.Targets[1]
            || branch.Operands[0] is not { Op: Op.Compare } compare || compare.Block != block || _uses.GetValueOrDefault(compare) != 1)
            return null;

        var (left, right) = (compare.Operands[0], compare.Operands[1]);
        if (left.Shape != IrShape.I32 || right.Shape != IrShape.I32)
            return null;
        if (right.Op == Op.Const && left.Op != Op.Const)
            return (branch, compare, left, compare.CmpOp, right);
        if (left.Op == Op.Const && right.Op != Op.Const)
            return (branch, compare, right, Swap(compare.CmpOp), left);
        return null;
    }

    /// <summary>
    /// The most <paramref name="value"/> can be where <paramref name="at"/> runs, given that it is at most <paramref name="max"/> there, from the comparisons
    /// of it with a constant that were decided on every way there. <paramref name="relied"/> gets each comparison that said something.
    /// </summary>
    internal uint Narrow(IrInst value, IrBlock at, uint max, HashSet<IrInst> relied, IReadOnlySet<IrInst>? distrusted)
    {
        if (!_decided.TryGetValue(value, out var facts))
            return max;

        // The unsigned ones first: a signed one says something only of a value already known not to be negative.
        foreach (var signed in (ReadOnlySpan<bool>)[false, true])
        {
            foreach (var (where, op, constant, compare) in facts)
            {
                if (IsSigned(op) != signed || distrusted?.Contains(compare) == true || !Dominates(where, at))
                    continue;
                var narrowed = Narrow(max, op, constant);
                if (narrowed < max)
                {
                    max = narrowed;
                    relied.Add(compare);
                }
            }
        }

        return max;
    }

    /// <summary>The same for the value a phi takes from <paramref name="from"/>, whose branch may have compared it on its way to <paramref name="phiBlock"/>.</summary>
    internal uint NarrowOnEdge(IrInst value, IrBlock from, IrBlock phiBlock, uint max, HashSet<IrInst> relied, IReadOnlySet<IrInst>? distrusted)
    {
        if (Decided(from) is not { } branch || branch.Value != value || distrusted?.Contains(branch.Compare) == true)
            return max;
        var narrowed = Narrow(max, branch.Branch.Targets[0] == phiBlock ? branch.Op : Negate(branch.Op), branch.Constant);
        if (narrowed < max)
            relied.Add(branch.Compare);
        return Math.Min(max, narrowed);
    }

    private static uint Narrow(uint max, CmpOp op, IrInst constant)
    {
        var limit = (uint)(int)constant.Imm;
        switch (op)
        {
            case CmpOp.Ult:
                return limit == 0 ? 0 : Math.Min(max, limit - 1);
            case CmpOp.Ule or CmpOp.Eq:
                return Math.Min(max, limit);
            // The verifier keeps signed bounds of their own and carries them over to the unsigned ones when the value cannot be negative.
            case CmpOp.Slt when max <= int.MaxValue && (int)limit > 0:
                return Math.Min(max, limit - 1);
            case CmpOp.Sle when max <= int.MaxValue && (int)limit >= 0:
                return Math.Min(max, limit);
            default:
                return max;
        }
    }

    // ------------------------------------------------------------------ loops

    /// <summary>A header phi that starts at one constant and moves by one constant on every back edge: what the verifier knows exactly in every round.</summary>
    internal (uint Start, uint Step, IrInst Next)? Counter(IrInst phi, Loop loop)
    {
        if (phi.Op != Op.Phi || phi.Block != loop.Header || phi.Shape != IrShape.I32)
            return null;

        uint? start = null, step = null;
        IrInst? next = null;
        for (var i = 0; i < phi.Operands.Count; i++)
        {
            var operand = phi.Operands[i];
            if (!loop.Blocks.Contains(loop.Header.Preds[i]))
            {
                if (operand.Op != Op.Const || (start is not null && start != (uint)(int)operand.Imm))
                    return null;
                start = (uint)(int)operand.Imm;
                continue;
            }

            if (operand.Op != Op.Binary || operand.Shape != IrShape.I32 || (next is not null && next != operand))
                return null;
            uint by;
            if (operand.BinOp == BinOp.Add && operand.Operands[0] == phi && operand.Operands[1].Op == Op.Const)
                by = (uint)(int)operand.Operands[1].Imm;
            else if (operand.BinOp == BinOp.Add && operand.Operands[1] == phi && operand.Operands[0].Op == Op.Const)
                by = (uint)(int)operand.Operands[0].Imm;
            else if (operand.BinOp == BinOp.Sub && operand.Operands[0] == phi && operand.Operands[1].Op == Op.Const)
                by = (uint)-(int)operand.Operands[1].Imm;
            else
                return null;
            (next, step) = (operand, by);
        }

        return start is { } s && step is { } t && t != 0 && next is not null ? (s, t, next) : null;
    }

    /// <summary>The most a counter is at the loop's header: it is walked as the verifier walks it, in 32 bits, for as many rounds as the loop has.</summary>
    internal static uint MostOf(uint start, uint step, int rounds)
    {
        var (value, most) = (start, start);
        for (var round = 0; round < rounds; round++)
        {
            value += step;
            most = Math.Max(most, value);
        }

        return most;
    }

    private int? Rounds(Loop loop)
    {
        // An iterator's next, and whatever else a kernel function is, may make the verifier forget the counter.
        if (loop.Blocks.Any(b => b.Insts.Any(i => i.Op == Op.CallKfunc)))
            return null;

        int? best = null;
        foreach (var block in loop.Blocks)
        {
            // An exit test: one way stays and the other leaves, and no round gets past it.
            if (block.Terminator is not { Op: Op.Branch } branch || branch.Operands[0] is not { Op: Op.Compare } compare)
                continue;
            var staysOnTrue = loop.Blocks.Contains(branch.Targets[0]);
            if (staysOnTrue == loop.Blocks.Contains(branch.Targets[1]) || !loop.Latches.All(l => Dominates(block, l)))
                continue;

            var (left, right, op) = (compare.Operands[0], compare.Operands[1], compare.CmpOp);
            if (left.Op == Op.Const)
                (left, right, op) = (right, left, Swap(op));
            if (right.Op != Op.Const || left.Shape != IrShape.I32 || right.Shape != IrShape.I32)
                continue;
            if (!staysOnTrue)
                op = Negate(op);

            foreach (var phi in loop.Header.Insts.Where(i => i.Op == Op.Phi))
            {
                if (Counter(phi, loop) is not { } counter || (left != phi && left != counter.Next))
                    continue;

                // Round by round, with the arithmetic of the machine: a wrap is what it is there too.
                var value = counter.Start;
                var limit = (uint)(int)right.Imm;
                int? rounds = null;
                for (var round = 0; round <= MostRounds; round++)
                {
                    if (!Holds(op, left == phi ? value : value + counter.Step, limit))
                    {
                        rounds = round;
                        break;
                    }

                    value += counter.Step;
                }

                if (rounds is { } found && (best is null || found < best))
                {
                    best = found;
                    (loop.Test, loop.StaysOnTrue) = (branch, staysOnTrue);
                }
            }
        }

        return best;
    }

    private static bool Holds(CmpOp op, uint a, uint b) => op switch
    {
        CmpOp.Eq => a == b,
        CmpOp.Ne => a != b,
        CmpOp.Slt => (int)a < (int)b,
        CmpOp.Sle => (int)a <= (int)b,
        CmpOp.Sgt => (int)a > (int)b,
        CmpOp.Sge => (int)a >= (int)b,
        CmpOp.Ult => a < b,
        CmpOp.Ule => a <= b,
        CmpOp.Ugt => a > b,
        _ => a >= b,
    };

    private static bool IsSigned(CmpOp op) => op is CmpOp.Slt or CmpOp.Sle or CmpOp.Sgt or CmpOp.Sge;

    private static CmpOp Negate(CmpOp op) => op switch
    {
        CmpOp.Eq => CmpOp.Ne, CmpOp.Ne => CmpOp.Eq,
        CmpOp.Slt => CmpOp.Sge, CmpOp.Sge => CmpOp.Slt, CmpOp.Sle => CmpOp.Sgt, CmpOp.Sgt => CmpOp.Sle,
        CmpOp.Ult => CmpOp.Uge, CmpOp.Uge => CmpOp.Ult, CmpOp.Ule => CmpOp.Ugt,
        _ => CmpOp.Ule,
    };

    private static CmpOp Swap(CmpOp op) => op switch
    {
        CmpOp.Slt => CmpOp.Sgt, CmpOp.Sgt => CmpOp.Slt, CmpOp.Sle => CmpOp.Sge, CmpOp.Sge => CmpOp.Sle,
        CmpOp.Ult => CmpOp.Ugt, CmpOp.Ugt => CmpOp.Ult, CmpOp.Ule => CmpOp.Uge, CmpOp.Uge => CmpOp.Ule,
        _ => op,
    };
}
