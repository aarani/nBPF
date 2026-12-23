using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// Gives a loop whose exit test is against a range, not a constant, a second exit that is against a constant.
/// <para>A loop such as <c>for (i = 0; i &lt; (n &amp; 31); i++)</c> compares the counter with a register that holds a range. The 6.x
/// verifiers decide that branch from the ranges, so they see the loop end. The 5.15 verifier decides a branch only when one side is a
/// constant: it keeps exploring "stay in the loop" while the counter climbs (its log showed 12,203) until it gives up at the limit
/// of 8,192 jumps (<c>The sequence of 8193 jumps is too complex</c>). The loop analysis has already proved the most the limit can be,
/// so the loop also leaves when the counter reaches that constant, which any verifier can decide. A counter that starts from a signed value
/// which can be negative gets the same kind of exit on the end of the start's range.</para>
/// <para>It cannot change what the program does: the new exit is taken only where the original test, which the loop has just passed,
/// is already false for every value the limit can have. It is emitted whatever the target, since a program that verifies on the
/// oldest kernel should not depend on the newest one being smarter.</para>
/// </summary>
internal static class LoopGuards
{
    internal static void Apply(IrFunction function, IReadOnlyList<LoopInfo> loops)
    {
        var changed = false;
        foreach (var loop in loops)
        {
            foreach (var plan in loop.Guards)
            {
                Insert(function, plan);
                changed = true;
            }
        }

        if (!changed)
            return;

        // The new blocks go in reverse postorder with the rest, and everything is named and numbered afresh.
        var ordered = ReversePostorder(function.Blocks[0]);
        function.Blocks = ordered;
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].Name = "b" + i;
        var id = 0;
        foreach (var inst in function.Instructions)
            inst.Id = id++;

        if (IrVerifier.Verify(function) is { Count: > 0 } problems)
            throw new InvalidOperationException($"loop guards made '{function.Name}' malformed (a compiler bug):\n{string.Join("\n", problems)}");
    }

    /// <summary>
    /// <c>b: br c, stay, exit</c> becomes <c>b: br c, guard, exit</c> and <c>guard: br (counter keeps-going-op constant), stay, exit</c>.
    /// The guard's block has only <c>b</c> before it, so the values <c>stay</c> and <c>exit</c> take in over it are the ones they took from <c>b</c>.
    /// </summary>
    private static void Insert(IrFunction function, GuardPlan plan)
    {
        var branch = plan.Branch;
        var block = plan.Block;
        var stayIndex = plan.StaysOnTrue ? 0 : 1;
        var stay = branch.Targets[stayIndex];
        var exit = branch.Targets[1 - stayIndex];

        var guard = new IrBlock(function.Blocks.Max(b => b.Id) + 1) { Sealed = true };
        var constant = new IrInst(Op.Const, plan.Counter.Shape) { Imm = plan.Constant, Loc = branch.Loc, Block = guard };
        var compare = new IrInst(Op.Compare, IrShape.I32) { Sub = (int)plan.Op, Loc = branch.Loc, Block = guard };
        compare.Operands.Add(plan.Counter);
        compare.Operands.Add(constant);
        var jump = new IrInst(Op.Branch, IrShape.Void) { Loc = branch.Loc, Block = guard };
        jump.Operands.Add(compare);
        jump.Targets.Add(stay);  // still going: the loop's own side
        jump.Targets.Add(exit);  // the counter is past what the limit can be: out
        guard.Insts.AddRange([constant, compare, jump]);
        guard.Preds.Add(block);

        branch.Targets[stayIndex] = guard;

        // `stay` is now entered from the guard where it was entered from `block`: the same slot, so its phis keep their operands.
        var stayPred = stay.Preds.IndexOf(block);
        stay.Preds[stayPred] = guard;

        // `exit` has a new way in, carrying what it was given from `block`. What its single-edge entry facts said held only for
        // the original edge.
        var exitPred = exit.Preds.IndexOf(block);
        exit.Preds.Add(guard);
        foreach (var phi in exit.Insts.Where(i => i.Op == Op.Phi))
            phi.Operands.Add(phi.Operands[exitPred]);
        exit.EntryFacts.Clear();
    }

    private static List<IrBlock> ReversePostorder(IrBlock entry)
    {
        var visited = new HashSet<IrBlock> { entry };
        var postorder = new List<IrBlock>();
        var stack = new Stack<(IrBlock Block, int Next)>();
        stack.Push((entry, 0));
        while (stack.Count > 0)
        {
            var (block, next) = stack.Pop();
            var successors = block.Terminator?.Targets ?? [];
            if (next < successors.Count)
            {
                stack.Push((block, next + 1));
                if (visited.Add(successors[next]))
                    stack.Push((successors[next], 0));
            }
            else
                postorder.Add(block);
        }

        postorder.Reverse();
        return postorder;
    }
}
