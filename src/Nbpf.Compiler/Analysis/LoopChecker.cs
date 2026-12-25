using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// The verifier accepts a loop only if it can walk every iteration, which it does by running the program's
/// states one after another until the counter's range settles, with a budget of a million instructions. So a
/// loop has to be provably bounded, and its total work small. This finds the natural loops of each function,
/// proves a trip count for each from the usual shapes, and reports the rest (NBPF6001); then it estimates the
/// instructions the verifier would process, calls and nested loops included, and reports a program over the budget
/// (NBPF6002).
///
/// <para>A loop is bounded when it has an exit branch, evaluated on every iteration, that compares an induction
/// variable (a header phi that moves by a constant each iteration, from a start the analysis can range) with a
/// value whose range is known: a constant, a masked or narrow value, a value an earlier branch has checked, or an
/// outer loop's counter. Counting up or down, strictly or not, in 32 or 64 bits, signed or unsigned. Anything else is
/// refused, including loops the verifier could in fact follow, so the check has an off switch
/// (<see cref="CompilerOptions.CheckLoopBounds"/>).</para>
/// </summary>
internal static class LoopChecker
{
    /// <summary>The verifier's budget of processed instructions (BPF_COMPLEXITY_LIMIT_INSNS).</summary>
    internal const long VerifierBudget = 1_000_000;

    internal static void Run(IrModule module, CompilerOptions options, DiagnosticBag diagnostics)
    {
        if (!options.CheckLoopBounds)
            return;

        var analyses = new Dictionary<IrFunction, FunctionLoops>();
        foreach (var function in module.Functions)
            analyses[function] = new FunctionLoops(function, diagnostics);

        var costs = new Dictionary<IrFunction, long>();
        foreach (var program in module.Functions.Where(f => f.Program is not null))
        {
            var cost = Cost(program, analyses, costs);
            if (cost <= VerifierBudget)
                continue;

            var heaviest = analyses.Where(a => Reachable(program, a.Key, analyses)).SelectMany(a => a.Value.Loops).MaxBy(l => l.Trips ?? 1);
            diagnostics.Error(DiagnosticCodes.LoopTooLarge,
                $"the loops in '{program.Name}' make the verifier walk about {cost:N0} instructions, more than its budget of {VerifierBudget:N0}" +
                (heaviest?.Trips is { } trips ? $" (the biggest loop runs up to {trips:N0} times)" : "") +
                ". Lower the iteration counts, or split the work across programs or tail calls.",
                heaviest?.Where ?? program.Instructions.Select(i => i.Loc).FirstOrDefault(l => l is not null));
        }

        // Only a module that is going to be compiled is changed.
        if (!diagnostics.HasErrors)
            foreach (var function in module.Functions)
                LoopGuards.Apply(function, analyses[function].Loops);
    }

    /// <summary>What the verifier would process for a function, by instruction count weighted by how often each block runs.</summary>
    private static long Cost(IrFunction function, Dictionary<IrFunction, FunctionLoops> analyses, Dictionary<IrFunction, long> memo)
    {
        if (memo.TryGetValue(function, out var known))
            return known;

        memo[function] = 0; // recursion is refused elsewhere; this only keeps a malformed graph from looping
        var analysis = analyses[function];
        long total = 0;
        foreach (var block in function.Blocks)
        {
            long weight = block.Insts.Count(i => i.Op is not (Op.Phi or Op.Const or Op.Undef or Op.Param or Op.StackAddr or Op.GlobalAddr or Op.KsymAddr or Op.MapRef or Op.Refine or Op.InnerMap));
            foreach (var call in block.Insts.Where(i => i.Op is Op.Call or Op.FuncAddr && i.Aux is IrFunction))
                weight += Cost((IrFunction)call.Aux!, analyses, memo);

            total = Saturate(total, weight, analysis.Multiplier(block));
        }

        return memo[function] = total;
    }

    private static long Saturate(long total, long weight, long multiplier)
    {
        try
        {
            return checked(total + weight * multiplier);
        }
        catch (OverflowException)
        {
            return long.MaxValue;
        }
    }

    private static bool Reachable(IrFunction from, IrFunction to, Dictionary<IrFunction, FunctionLoops> analyses)
    {
        if (from == to)
            return true;
        return from.Instructions.Any(i => i.Op is Op.Call or Op.FuncAddr && i.Aux is IrFunction callee && callee != from && Reachable(callee, to, analyses));
    }
}

/// <summary>One natural loop: the blocks that can reach a back edge to the header without leaving through it.</summary>
internal sealed class LoopInfo(IrBlock header, HashSet<IrBlock> blocks, List<IrBlock> latches)
{
    internal IrBlock Header { get; } = header;
    internal HashSet<IrBlock> Blocks { get; } = blocks;
    internal List<IrBlock> Latches { get; } = latches;

    /// <summary>The most iterations of the body, once proved.</summary>
    internal long? Trips { get; set; }

    /// <summary>The redundant constant exits to add (see <see cref="LoopGuards"/>), when the bound the analysis found is not itself a constant.</summary>
    internal List<GuardPlan> Guards { get; } = [];

    /// <summary>
    /// Where the loop is written: the earliest line of its header's first statement and of the jumps back to it. A
    /// <c>while (true)</c> has nothing in its header, so the jump back is what names it.
    /// </summary>
    internal SourceLocation? Where
    {
        get
        {
            var candidates = new List<SourceLocation>();
            if (Header.Insts.Select(i => i.Loc).FirstOrDefault(l => l is not null) is { } first)
                candidates.Add(first);
            candidates.AddRange(Latches.Select(l => l.Terminator?.Loc).OfType<SourceLocation>());
            if (candidates.Count == 0 && Blocks.SelectMany(b => b.Insts).Select(i => i.Loc).FirstOrDefault(l => l is not null) is { } any)
                candidates.Add(any);
            return candidates.Count == 0 ? null : candidates.MinBy(c => (c.File, c.Line, c.Column));
        }
    }
}

/// <summary>
/// A constant exit for a loop whose exit test compares the counter with a value the analysis only has a range for, or
/// whose counter starts from a signed value that can be negative.
/// <paramref name="Block"/> ends in <paramref name="Branch"/>, which stays in the loop on its <paramref name="StaysOnTrue"/> side;
/// <paramref name="Counter"/> is what that compare tests, and <paramref name="Op"/> the comparison that keeps the loop going
/// (the counter on the left). <paramref name="Constant"/> is the end of the limit's or the start's range the loop is bounded by.
/// </summary>
internal sealed record GuardPlan(IrBlock Block, IrInst Branch, bool StaysOnTrue, IrInst Counter, CmpOp Op, long Constant);

/// <summary>The loops of one function, with a bound proved for each or a diagnostic reported.</summary>
internal sealed class FunctionLoops
{
    private readonly IrFunction _function;
    private readonly Dictionary<IrBlock, IrBlock> _idom;
    private readonly Dictionary<IrBlock, int> _order;
    private readonly Dictionary<IrInst, (long Lo, long Hi)> _inductionRanges = [];

    /// <summary>
    /// What <see cref="BaseRange"/> found for a value once the depth for looking at branches is used up, where it no longer depends on the depth. Without it a
    /// chain of values that each use the one before twice (<c>h ^= h >> 7</c>, over and over) is walked once for every way down it.
    /// </summary>
    private readonly Dictionary<IrInst, (long Lo, long Hi)> _ranges = [];

    internal List<LoopInfo> Loops { get; } = [];

    internal FunctionLoops(IrFunction function, DiagnosticBag diagnostics)
    {
        _function = function;
        var blocks = function.Blocks;
        _idom = IrVerifier.Dominators(blocks);
        _idom[blocks[0]] = blocks[0]; // the verifier leaves the root out; here it is its own parent
        _order = blocks.Select((b, i) => (b, i)).ToDictionary(p => p.b, p => p.i);

        // A retreating edge into a block that dominates its source is a back edge; any other is a loop with two entrances.
        var latchesOf = new Dictionary<IrBlock, List<IrBlock>>();
        foreach (var block in blocks)
            foreach (var target in block.Successors.Distinct())
            {
                if (_order[target] > _order[block])
                    continue;
                if (!Dominates(target, block))
                {
                    diagnostics.Error(DiagnosticCodes.UnboundedLoop,
                        "this code loops in a way the compiler cannot analyse (a jump into the middle of a loop). Use for and while loops.",
                        block.Terminator?.Loc ?? target.Insts.Select(i => i.Loc).FirstOrDefault(l => l is not null));
                    continue;
                }

                if (!latchesOf.TryGetValue(target, out var latches))
                    latchesOf[target] = latches = [];
                latches.Add(block);
            }

        foreach (var (header, latches) in latchesOf.OrderBy(p => _order[p.Key]))
        {
            var body = new HashSet<IrBlock> { header };
            var pending = new Stack<IrBlock>(latches);
            while (pending.Count > 0)
            {
                var block = pending.Pop();
                if (body.Add(block))
                    foreach (var pred in block.Preds)
                        pending.Push(pred);
            }

            Loops.Add(new LoopInfo(header, body, latches));
        }

        // Outer loops first, so an inner loop can use the range of the outer one's counter.
        foreach (var loop in Loops)
        {
            loop.Trips = Bound(loop);
            if (loop.Trips is null)
                diagnostics.Error(DiagnosticCodes.UnboundedLoop,
                    "this loop has no bound the compiler can prove, so the verifier would have to walk it until it gave up. " +
                    "Count with a variable that moves by a constant and stop at a value that is bounded: " +
                    "a constant (`i < 64`), a clamped value (`i < (n & 63)`), a value checked before the loop (`if (n > 64) return ...;`, with a signed counter if `n` can be negative: compared as unsigned, a negative value is a huge one), or add a counter to the condition (`while (cond && steps < 64)`).",
                    loop.Where);
        }
    }

    /// <summary>How many times the block runs, at most: the product of the bounds of the loops around it.</summary>
    internal long Multiplier(IrBlock block)
    {
        long product = 1;
        foreach (var loop in Loops.Where(l => l.Blocks.Contains(block) && l.Trips is not null))
        {
            try { product = checked(product * Math.Max(1, loop.Trips!.Value)); }
            catch (OverflowException) { return long.MaxValue; }
        }

        return product;
    }

    private bool Dominates(IrBlock a, IrBlock b)
    {
        for (var x = b; ; x = _idom[x])
        {
            if (x == a)
                return true;
            if (_idom[x] == x)
                return false;
        }
    }

    // ------------------------------------------------------------------ the bound

    private long? Bound(LoopInfo loop)
    {
        long? best = null;
        List<GuardPlan> plans = [];
        void Consider(long? trips, CmpOp keepGoing, InductionVariable iv, IrInst counter, (long Lo, long Hi) limit, IrBlock block, IrInst branch, bool staysOnTrue)
        {
            if (trips is not { } t || (best is not null && t >= best.Value))
                return;
            best = t;
            // A limit that is a constant needs no help. One that is a range in a register is what some kernels cannot decide a
            // branch against, so the loop gets an exit on the end of that range, which they can.
            // That exit must never be taken by a state the program can reach: `limit` must hold every value the limit can have.
            plans.Clear();
            if (limit.Lo != limit.Hi && keepGoing is not (CmpOp.Eq or CmpOp.Ne))
                plans.Add(new GuardPlan(block, branch, staysOnTrue, counter, keepGoing, keepGoing is CmpOp.Ugt or CmpOp.Sgt or CmpOp.Uge or CmpOp.Sge ? limit.Lo : limit.Hi));

            // A start that can be negative gets one too. Its bound may have come from a check made after the value was copied
            // to the stack, which some kernels do not carry over to the copy the counter starts from.
            var start = iv.SignedStart;
            if (IsSigned(keepGoing) && start.Lo < 0 && start.Lo != start.Hi)
                plans.Add(new GuardPlan(block, branch, staysOnTrue, counter, iv.Step > 0 ? CmpOp.Sge : CmpOp.Sle, iv.Step > 0 ? start.Lo : start.Hi));
        }

        foreach (var block in loop.Blocks)
        {
            if (block.Terminator is not { Op: Op.Branch } branch || branch.Operands[0] is not { Op: Op.Compare } condition)
                continue;

            // An exit: one way stays in the loop and the other leaves it; and it runs on every iteration.
            var staysOnTrue = loop.Blocks.Contains(branch.Targets[0]);
            if (staysOnTrue == loop.Blocks.Contains(branch.Targets[1]) || !loop.Latches.All(l => Dominates(block, l)))
                continue;

            var op = (CmpOp)condition.Sub;
            if (!staysOnTrue)
                op = Negate(op);

            var (left, right) = (condition.Operands[0], condition.Operands[1]);
            if (CounterIn(left, loop) is { } induction)
            {
                var limit = LimitRange(op, right, block);
                Consider(TripsFor(op, induction, limit, left, right), op, induction, left, limit, block, branch, staysOnTrue);
            }
            else if (CounterIn(right, loop) is { } swapped)
            {
                var limit = LimitRange(Swap(op), left, block);
                Consider(TripsFor(Swap(op), swapped, limit, right, left), Swap(op), swapped, right, limit, block, branch, staysOnTrue);
            }
        }

        loop.Guards.AddRange(plans);
        return best;
    }

    /// <param name="Advanced">The compare sees the counter after this iteration's step (a do/while), not the phi.</param>
    private sealed record InductionVariable(IrInst Phi, (long Lo, long Hi) Start, (long Lo, long Hi) SignedStart, long Step, long Wrap, bool Advanced = false);

    /// <summary>A header phi that starts outside the loop and moves by the same constant on every back edge.</summary>
    private InductionVariable? Induction(IrInst value, LoopInfo loop)
    {
        if (value.Op != Op.Phi || value.Block != loop.Header || value.Shape is not (IrShape.I32 or IrShape.I64))
            return null;

        long? step = null;
        long wrap = 0;
        (long Lo, long Hi)? start = null;
        (long Lo, long Hi) signedStart = (long.MaxValue, long.MinValue);
        for (var i = 0; i < value.Operands.Count; i++)
        {
            var from = loop.Header.Preds[i];
            var operand = value.Operands[i];
            if (!loop.Blocks.Contains(from))
            {
                var range = RangeAt(operand, from, 3);
                start = start is null ? range : (Math.Min(start.Value.Lo, range.Lo), Math.Max(start.Value.Hi, range.Hi));
                var signed = SignedRangeAt(operand, from, 3);
                signedStart = (Math.Min(signedStart.Lo, signed.Lo), Math.Max(signedStart.Hi, signed.Hi));
                continue;
            }

            // The back edge: phi + c or phi - c, possibly truncated to a byte or a short.
            var next = operand;
            long limit = 0;
            if (next.Op == Op.Convert && (ConvKind)next.Sub is ConvKind.ZExt8 or ConvKind.ZExt16)
            {
                limit = (ConvKind)next.Sub == ConvKind.ZExt8 ? 255 : 65535;
                next = next.Operands[0];
            }

            if (next.Op != Op.Binary)
                return null;
            var bin = (BinOp)next.Sub;
            long delta;
            if (bin == BinOp.Add && next.Operands[0] == value && ConstantOf(next.Operands[1]) is { } plus)
                delta = plus;
            else if (bin == BinOp.Add && next.Operands[1] == value && ConstantOf(next.Operands[0]) is { } plusFirst)
                delta = plusFirst;
            else if (bin == BinOp.Sub && next.Operands[0] == value && ConstantOf(next.Operands[1]) is { } minus)
                delta = -minus;
            else
                return null;

            if (value.Shape == IrShape.I32)
                delta = (int)delta; // a 32-bit constant is a signed step
            if (delta == 0 || (step is not null && step != delta) || (wrap != 0 && limit != wrap && limit != 0))
                return null;
            step = delta;
            wrap = Math.Max(wrap, limit);
        }

        return step is { } s && start is { } range0 ? new InductionVariable(value, range0, signedStart, s, wrap) : null;
    }

    /// <summary>The counter as a compare sees it: the header phi, or the value it takes on the back edge (a do/while tests that one).</summary>
    private InductionVariable? CounterIn(IrInst value, LoopInfo loop)
    {
        if (Induction(value, loop) is { } direct)
            return direct;
        foreach (var phi in loop.Header.Insts.Where(i => i.Op == Op.Phi))
        {
            if (Induction(phi, loop) is not { } iv)
                continue;
            for (var i = 0; i < phi.Operands.Count; i++)
                if (loop.Blocks.Contains(loop.Header.Preds[i]) && phi.Operands[i] == value)
                    return iv with
                    {
                        Start = (iv.Start.Lo + iv.Step, iv.Start.Hi + iv.Step),
                        SignedStart = (iv.SignedStart.Lo + iv.Step, iv.SignedStart.Hi + iv.Step),
                        Advanced = true,
                    };
        }

        return null;
    }

    /// <summary>The value of a constant, looking through the extension that widens a 32-bit one to 64 bits.</summary>
    private static long? ConstantOf(IrInst value) => value switch
    {
        { Op: Op.Const } => value.Shape == IrShape.I32 ? (int)value.Imm : value.Imm,
        { Op: Op.Convert } when (ConvKind)value.Sub is ConvKind.SExt64 => ConstantOf(value.Operands[0]),
        { Op: Op.Convert } when (ConvKind)value.Sub is ConvKind.ZExt64 => ConstantOf(value.Operands[0]) is { } inner ? (uint)inner : null,
        _ => null,
    };

    /// <summary>The limit as the comparison reads it: a signed one can be negative.</summary>
    private (long Lo, long Hi) LimitRange(CmpOp op, IrInst limit, IrBlock block) =>
        IsSigned(op) ? SignedRangeAt(limit, block, 3) : RangeAt(limit, block, 3);

    private static bool IsSigned(CmpOp op) => op is CmpOp.Slt or CmpOp.Sle or CmpOp.Sgt or CmpOp.Sge;

    /// <summary>The most iterations of a loop that continues while <c>iv op limit</c>, or null when that cannot be shown.</summary>
    private long? TripsFor(CmpOp op, InductionVariable iv, (long Lo, long Hi) limit, IrInst counter, IrInst limitValue)
    {
        var phi = iv.Phi;
        var wide = counter.Shape == IrShape.I64 || limitValue.Shape == IrShape.I64;
        var domainMax = wide ? long.MaxValue / 2 : uint.MaxValue;
        var signedMax = wide ? long.MaxValue / 2 : int.MaxValue;
        var signedMin = wide ? long.MinValue / 2 : int.MinValue;
        var signed = IsSigned(op);
        var (start, step) = (signed ? iv.SignedStart : iv.Start, iv.Step);
        // A do/while's compare sees the counter a step on, but the body starts from where the phi does.
        var first = iv.Advanced ? (Lo: start.Lo - step, Hi: start.Hi - step) : start;
        if (iv.Advanced && iv.Wrap != 0 && (start.Lo < 0 || start.Hi > iv.Wrap))
            return null; // the first step wraps
        long Div(long a, long b) => a <= 0 ? 0 : (a + b - 1) / b;

        // A limit that is only as large as its type allows is no bound: the loop is as long as the counter can count.
        if (limit.Hi >= (wide ? 1L << 62 : uint.MaxValue) && op is not (CmpOp.Ugt or CmpOp.Sgt or CmpOp.Uge or CmpOp.Sge))
            return null;
        if (signed && step > 0 && limit.Hi == int.MaxValue)
            return null; // the same for a signed one: an int nothing has checked from above

        // Both ends must sit where signed and unsigned order agree, so neither a wrap nor a sign flip can fool the compare.
        if (start.Lo < 0 || start.Hi > signedMax || limit.Lo < 0 || limit.Hi > signedMax)
        {
            // Signed, a negative value is only a loop that may not run at all, so it runs at most (high end - low end) / step times:
            // the limit minus the start counting up, the start minus the limit counting down. Both ends must be real bounds, inside
            // int and not just the type's own, and the counter must not wrap (checked here for its start, below for its steps).
            var (low, high) = step > 0 ? (start.Lo, limit.Hi) : (limit.Lo, start.Hi);
            var bounded = signed
                ? low > int.MinValue && high < int.MaxValue && start.Lo >= signedMin && start.Hi <= signedMax
                : start.Lo >= 0 && start.Hi <= domainMax && limit.Lo >= 0 && limit.Hi <= domainMax && op is CmpOp.Ult or CmpOp.Ule or CmpOp.Ugt or CmpOp.Uge;
            if (!bounded)
                return null;
        }

        long? trips = null;
        switch (op)
        {
            case CmpOp.Ult or CmpOp.Slt or CmpOp.Ule or CmpOp.Sle when step > 0:
            {
                var inclusive = op is CmpOp.Ule or CmpOp.Sle ? 1 : 0;
                var top = limit.Hi + inclusive; // the largest value i can hold at the check, plus one
                if (top > (iv.Wrap != 0 ? iv.Wrap : signed ? signedMax : domainMax) + 1 - step)
                    return null; // the increment could wrap past the limit
                trips = Div(Math.Max(top, start.Lo) - start.Lo, step);
                break;
            }

            case CmpOp.Ugt or CmpOp.Sgt or CmpOp.Uge or CmpOp.Sge when step < 0:
            {
                var inclusive = op is CmpOp.Uge or CmpOp.Sge ? 1 : 0;
                var down = -step;
                // An unsigned counter must not wrap below zero: while the loop runs i is at least limit (+1 when strict),
                // and the next i, |step| lower, has to stay at or above zero. A signed one may go negative and simply fail the
                // test, as long as it does not wrap below its type's minimum; a byte or a short is unsigned whatever the compare.
                if (limit.Lo + (1 - inclusive) < (signed && iv.Wrap == 0 ? signedMin + down : down))
                    return null;
                trips = Div(start.Hi - limit.Lo + inclusive, down);
                break;
            }

            case CmpOp.Ne when Math.Abs(step) == 1 && start.Lo == start.Hi && limit.Lo == limit.Hi:
            {
                var distance = (limit.Lo - start.Lo) * step;
                if (distance < 0)
                    return null;
                trips = distance;
                break;
            }
        }

        if (trips is { } t)
        {
            _ranges.Clear(); // what was found before this counter had a range may be found closer now
            // What the counter can hold, for a loop nested inside this one to use. A signed counter that counts down ends below zero.
            // A negative 32-bit value has no place in these ranges, which read one as unsigned: such a counter gets none.
            if (step > 0)
            {
                if (wide || first.Lo >= 0)
                    _inductionRanges[phi] = (Math.Min(first.Lo, first.Hi), Math.Max(first.Hi, limit.Hi + step));
            }
            else if (!signed)
                _inductionRanges[phi] = (0, Math.Max(first.Hi, limit.Hi));
            return iv.Advanced ? t + 1 : t; // a do/while runs its body once before the first test
        }

        return null;
    }

    // ------------------------------------------------------------------ ranges

    private static (long Lo, long Hi) Full(IrShape shape) => shape == IrShape.I32 ? (0, uint.MaxValue) : (long.MinValue, long.MaxValue);

    /// <summary>The values <paramref name="value"/> can hold where <paramref name="block"/> runs, from how it was made and from the branches that lead there.</summary>
    internal (long Lo, long Hi) RangeAt(IrInst value, IrBlock block, int depth)
    {
        if (depth <= 0)
        {
            if (!_ranges.TryGetValue(value, out var found))
                _ranges[value] = found = BaseRange(value, 0);
            return found;
        }

        var range = BaseRange(value, depth);

        foreach (var (op, other, at) in Conditions(value, block))
            range = Refine(range, op, RangeAt(other, at, depth - 1));

        return range;
    }

    /// <summary>
    /// What <see cref="RangeAt"/> says, read as signed numbers and narrowed by signed comparisons, which hold whatever the value's
    /// sign: after <c>if (n > 64) return</c> an <c>int n</c> is in [int.MinValue, 64]. The verifier tracks the same signed bounds.
    /// </summary>
    private (long Lo, long Hi) SignedRangeAt(IrInst value, IrBlock block, int depth)
    {
        (long Lo, long Hi) range;
        if (value.Op == Op.Convert && (ConvKind)value.Sub == ConvKind.SExt64)
            range = SignedRangeAt(value.Operands[0], block, depth);
        else
        {
            range = RangeAt(value, block, depth);
            if (value.Shape == IrShape.I32 && range.Hi > int.MaxValue)
                range = range.Lo > int.MaxValue ? (range.Lo - (1L << 32), range.Hi - (1L << 32)) : (int.MinValue, int.MaxValue);
        }

        if (depth <= 0)
            return range;

        foreach (var (op, other, at) in Conditions(value, block))
        {
            if (!IsSigned(op) && op != CmpOp.Eq)
                continue;
            var (lo, hi) = SignedRangeAt(other, at, depth - 1);
            range = op switch
            {
                CmpOp.Slt => (range.Lo, Math.Min(range.Hi, hi - 1)),
                CmpOp.Sle => (range.Lo, Math.Min(range.Hi, hi)),
                CmpOp.Sgt => (Math.Max(range.Lo, lo + 1), range.Hi),
                CmpOp.Sge => (Math.Max(range.Lo, lo), range.Hi),
                _ => (Math.Max(range.Lo, lo), Math.Min(range.Hi, hi)),
            };
        }

        return range;
    }

    /// <summary>
    /// The comparisons decided on the way to <paramref name="block"/>, with <paramref name="value"/> on the left: a branch whose one side
    /// has only that branch before it, and whose side dominates the block, decided its condition.
    /// </summary>
    private IEnumerable<(CmpOp Op, IrInst Other, IrBlock At)> Conditions(IrInst value, IrBlock block)
    {
        for (var x = block; ; x = _idom[x])
        {
            if (x.Preds.Count == 1 && x.Preds[0].Terminator is { Op: Op.Branch } branch && branch.Targets[0] != branch.Targets[1]
                && branch.Operands[0] is { Op: Op.Compare } compare && Dominates(x, block))
            {
                var op = (CmpOp)compare.Sub;
                if (branch.Targets[0] != x)
                    op = Negate(op);
                if (compare.Operands[0] == value)
                    yield return (op, compare.Operands[1], x.Preds[0]);
                else if (compare.Operands[1] == value)
                    yield return (Swap(op), compare.Operands[0], x.Preds[0]);
            }

            if (_idom[x] == x)
                break;
        }
    }

    private static (long Lo, long Hi) Refine((long Lo, long Hi) range, CmpOp op, (long Lo, long Hi) other)
    {
        var signed = op is CmpOp.Slt or CmpOp.Sle or CmpOp.Sgt or CmpOp.Sge;
        // An upper bound from a signed compare only holds for a value known not to be negative.
        if (signed && (range.Lo < 0 || range.Hi > int.MaxValue))
            return range;
        // The other side bounds only if its range orders as the comparison does: unsigned, a negative is huge; signed, so may
        // be a 32-bit value above int.MaxValue. A negative `range` likewise gets no lower bound from an unsigned compare.
        if (op is CmpOp.Ult or CmpOp.Ule && other.Lo < 0
            || op is CmpOp.Ugt or CmpOp.Uge && range.Lo < 0
            || op is CmpOp.Sgt or CmpOp.Sge && other.Hi > int.MaxValue)
            return range;
        return op switch
        {
            CmpOp.Ult or CmpOp.Slt => (range.Lo, Math.Min(range.Hi, other.Hi - 1)),
            CmpOp.Ule or CmpOp.Sle => (range.Lo, Math.Min(range.Hi, other.Hi)),
            CmpOp.Ugt or CmpOp.Sgt => (Math.Max(range.Lo, other.Lo + 1), range.Hi),
            CmpOp.Uge or CmpOp.Sge => (Math.Max(range.Lo, other.Lo), range.Hi),
            CmpOp.Eq => (Math.Max(range.Lo, other.Lo), Math.Min(range.Hi, other.Hi)),
            _ => range,
        };
    }

    private (long Lo, long Hi) BaseRange(IrInst value, int depth)
    {
        var full = Full(value.Shape);
        if (value.Shape is not (IrShape.I32 or IrShape.I64))
            return full;

        switch (value.Op)
        {
            case Op.Const:
                var constant = value.Shape == IrShape.I32 ? (long)(uint)value.Imm : value.Imm;
                return (constant, constant);

            case Op.Compare:
                return (0, 1);

            case Op.Load:
                return (MemType)value.Sub switch
                {
                    MemType.U8 => (0, 255),
                    MemType.U16 => (0, 65535),
                    _ => full,
                };

            case Op.Convert:
            {
                var input = RangeAt(value.Operands[0], value.Block, depth - 1);
                switch ((ConvKind)value.Sub)
                {
                    case ConvKind.ZExt8: return input.Hi <= 255 ? input : (0, 255);
                    case ConvKind.ZExt16: return input.Hi <= 65535 ? input : (0, 65535);
                    case ConvKind.ZExt64: return input.Lo >= 0 && input.Hi <= uint.MaxValue ? input : (0, uint.MaxValue);
                    case ConvKind.ToI32: return input.Lo >= 0 && input.Hi <= uint.MaxValue ? input : full;
                    case ConvKind.SExt64: return input.Hi <= int.MaxValue ? input : full;
                    default: return full;
                }
            }

            case Op.Bswap when value.Imm == 16:
                return (0, 65535);

            case Op.Binary:
            {
                var a = RangeAt(value.Operands[0], value.Block, depth - 1);
                var b = RangeAt(value.Operands[1], value.Block, depth - 1);
                var max = value.Shape == IrShape.I32 ? (long)uint.MaxValue : long.MaxValue;
                // A mask is a bound whatever it masks: the bits of a value that is not negative, as the mask is, are within it.
                if ((BinOp)value.Sub == BinOp.And && (a.Lo >= 0 || b.Lo >= 0))
                    return (0, a.Lo >= 0 && b.Lo >= 0 ? Math.Min(a.Hi, b.Hi) : a.Lo >= 0 ? a.Hi : b.Hi);
                if (a.Lo < 0 || b.Lo < 0)
                    return full; // a negative 64-bit range: leave it alone
                try
                {
                    switch ((BinOp)value.Sub)
                    {

                        case BinOp.Add: return checked(a.Hi + b.Hi) <= max ? (a.Lo + b.Lo, a.Hi + b.Hi) : full;
                        case BinOp.Mul: return checked(a.Hi * b.Hi) <= max ? (a.Lo * b.Lo, a.Hi * b.Hi) : full;
                        case BinOp.Sub: return a.Lo >= b.Hi ? (a.Lo - b.Hi, a.Hi - b.Lo) : full;
                        case BinOp.UShr when b.Lo == b.Hi && b.Lo is >= 0 and < 63: return (a.Lo >> (int)b.Lo, a.Hi >> (int)b.Lo);
                        // A shift never throws, checked or not: the bound is compared before shifting, so that what would wrap is no bound.
                        case BinOp.Shl when b.Lo == b.Hi && b.Lo is >= 0 and < 31 && a.Hi <= max >> (int)b.Lo: return (a.Lo << (int)b.Lo, a.Hi << (int)b.Lo);
                        case BinOp.URem when b.Lo == b.Hi && b.Lo > 0: return (0, Math.Min(a.Hi, b.Lo - 1));
                        case BinOp.UDiv when b.Lo == b.Hi && b.Lo > 0: return (a.Lo / b.Lo, a.Hi / b.Lo);
                        case BinOp.Or or BinOp.Xor:
                            var top = Math.Max(a.Hi, b.Hi);
                            return (0, top >= (1L << 62) ? full.Hi : (1L << (64 - System.Numerics.BitOperations.LeadingZeroCount((ulong)top))) - 1);
                    }
                }
                catch (OverflowException)
                {
                }

                return full;
            }

            case Op.Phi:
            {
                if (_inductionRanges.TryGetValue(value, out var known))
                    return known;
                if (depth <= 0 || value.Block.Preds.Any(p => _order[p] >= _order[value.Block]))
                    return full; // a header phi that is not an analysed induction variable
                var range = RangeAt(value.Operands[0], value.Block.Preds[0], depth - 1);
                for (var i = 1; i < value.Operands.Count; i++)
                {
                    var next = RangeAt(value.Operands[i], value.Block.Preds[i], depth - 1);
                    range = (Math.Min(range.Lo, next.Lo), Math.Max(range.Hi, next.Hi));
                }

                return range;
            }

            default:
                return full;
        }
    }

    private static CmpOp Negate(CmpOp op) => op switch
    {
        CmpOp.Eq => CmpOp.Ne, CmpOp.Ne => CmpOp.Eq,
        CmpOp.Slt => CmpOp.Sge, CmpOp.Sge => CmpOp.Slt, CmpOp.Sle => CmpOp.Sgt, CmpOp.Sgt => CmpOp.Sle,
        CmpOp.Ult => CmpOp.Uge, CmpOp.Uge => CmpOp.Ult, CmpOp.Ule => CmpOp.Ugt, CmpOp.Ugt => CmpOp.Ule,
        _ => op,
    };

    /// <summary>The same comparison with its operands exchanged.</summary>
    private static CmpOp Swap(CmpOp op) => op switch
    {
        CmpOp.Slt => CmpOp.Sgt, CmpOp.Sgt => CmpOp.Slt, CmpOp.Sle => CmpOp.Sge, CmpOp.Sge => CmpOp.Sle,
        CmpOp.Ult => CmpOp.Ugt, CmpOp.Ugt => CmpOp.Ult, CmpOp.Ule => CmpOp.Uge, CmpOp.Uge => CmpOp.Ule,
        _ => op,
    };
}
