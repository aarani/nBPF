using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// A branch on what is known is a jump. Where a loop is written as its rounds, its counter is a constant in each, and <c>if (i == 0)</c> is decided: the
/// side that is not taken goes, with everything only it led to. The same for a branch on a value that a stored constant was read back as.
/// </summary>
internal static class Branches
{
    /// <returns>Whether a branch was decided.</returns>
    internal static bool Fold(IrFunction function)
    {
        var any = false;
        foreach (var block in function.Blocks)
        {
            if (block.Terminator is not { Op: Op.Branch } branch || Decided(branch.Operands[0]) is not { } holds)
                continue;
            var (to, dropped) = holds ? (branch.Targets[0], branch.Targets[1]) : (branch.Targets[1], branch.Targets[0]);
            branch.Op = Op.Jump;
            branch.Operands.Clear();
            branch.Targets.Clear();
            branch.Targets.Add(to);
            // The place among the other side's predecessors goes, and what each phi there took from here. (Both sides the same block: it had two places.)
            var at = dropped.Preds.LastIndexOf(block);
            dropped.Preds.RemoveAt(at);
            foreach (var phi in dropped.Insts.Where(i => i.Op == Op.Phi))
                phi.Operands.RemoveAt(at);
            any = true;
        }

        if (any)
        {
            Inliner.Finish(function);
            LoopUnroller.Trivial(function);
        }

        return any;
    }

    /// <summary>Whether a condition holds, when it is a constant or a comparison of two.</summary>
    private static bool? Decided(IrInst condition)
    {
        static long? Constant(IrInst value) => value switch
        {
            { Op: Op.Const, Shape: IrShape.I32 } => (int)value.Imm,
            { Op: Op.Const, Shape: IrShape.I64 } => value.Imm,
            _ => null,
        };

        if (Constant(condition) is { } known)
            return known != 0;
        if (condition.Op != Op.Compare || condition.Operands[0].Shape != condition.Operands[1].Shape
            || Constant(condition.Operands[0]) is not { } a || Constant(condition.Operands[1]) is not { } b)
            return null;
        var wide = condition.Operands[0].Shape == IrShape.I64;
        var (ua, ub) = wide ? ((ulong)a, (ulong)b) : ((uint)a, (uint)b);
        return condition.CmpOp switch
        {
            CmpOp.Eq => a == b,
            CmpOp.Ne => a != b,
            CmpOp.Slt => a < b,
            CmpOp.Sle => a <= b,
            CmpOp.Sgt => a > b,
            CmpOp.Sge => a >= b,
            CmpOp.Ult => ua < ub,
            CmpOp.Ule => ua <= ub,
            CmpOp.Ugt => ua > ub,
            _ => ua >= ub,
        };
    }
}
