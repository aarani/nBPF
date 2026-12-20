namespace Nbpf.Compiler.Ir;

/// <summary>
/// Checks that a function is well-formed SSA: what the builder promises and every later
/// stage assumes. A failure here is a bug in the compiler, never in the program being
/// compiled, so <c>IlToIr</c> runs it on everything it produces.
/// </summary>
public static class IrVerifier
{
    public static List<string> Verify(IrFunction function)
    {
        var problems = new List<string>();
        var blocks = function.Blocks;
        if (blocks.Count == 0)
        {
            problems.Add("function has no blocks");
            return problems;
        }

        var all = new HashSet<IrInst>(function.Instructions);
        var inFunction = new HashSet<IrBlock>(blocks);
        var index = new Dictionary<IrInst, int>();
        foreach (var block in blocks)
        {
            for (var i = 0; i < block.Insts.Count; i++)
                index[block.Insts[i]] = i;
        }

        if (blocks[0].Preds.Count != 0)
            problems.Add($"entry block {blocks[0].Name} has predecessors");

        foreach (var block in blocks)
        {
            // Shape: phis, then ordinary instructions, then exactly one terminator.
            var seenNonPhi = false;
            for (var i = 0; i < block.Insts.Count; i++)
            {
                var inst = block.Insts[i];
                if (inst.Block != block)
                    problems.Add($"{block.Name}: {inst} claims to be in {inst.Block?.Name}");
                if (inst.Op == Op.Phi && seenNonPhi)
                    problems.Add($"{block.Name}: phi {inst} after a non-phi");
                if (inst.Op != Op.Phi)
                    seenNonPhi = true;
                if (inst.IsTerminator != (i == block.Insts.Count - 1))
                    problems.Add($"{block.Name}: {inst} is {(inst.IsTerminator ? "a terminator before the end" : "the last instruction but not a terminator")}");
            }

            // Edges: the predecessor lists are exactly the terminators' targets, edge for edge.
            foreach (var target in block.Successors)
            {
                if (!inFunction.Contains(target))
                    problems.Add($"{block.Name} jumps to {target.Name}, which is not in the function");
            }

            var expected = blocks.SelectMany(p => p.Successors.Where(s => s == block).Select(_ => p)).GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count());
            var actual = block.Preds.GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count());
            if (!expected.OrderBy(p => p.Key.Name).SequenceEqual(actual.OrderBy(p => p.Key.Name)))
                problems.Add($"{block.Name}: predecessor list [{string.Join(", ", block.Preds.Select(p => p.Name))}] does not match the edges into it");

            foreach (var inst in block.Insts)
            {
                if (inst.Op == Op.Phi && inst.Operands.Count != block.Preds.Count)
                    problems.Add($"{block.Name}: phi {inst} has {inst.Operands.Count} operands for {block.Preds.Count} predecessors");
                foreach (var operand in inst.Operands)
                {
                    if (!all.Contains(operand))
                        problems.Add($"{block.Name}: {inst} uses {operand}, which is not in the function");
                }
            }
        }

        // Dominance: every use is dominated by its definition.
        var idom = Dominators(blocks);
        bool Dominates(IrBlock a, IrBlock b)
        {
            for (IrBlock? at = b; at is not null; at = idom.GetValueOrDefault(at))
            {
                if (at == a)
                    return true;
                if (at == blocks[0])
                    break;
            }

            return false;
        }

        foreach (var block in blocks)
        {
            foreach (var inst in block.Insts)
            {
                for (var k = 0; k < inst.Operands.Count; k++)
                {
                    var definition = inst.Operands[k];
                    if (!all.Contains(definition))
                        continue;

                    if (inst.Op == Op.Phi)
                    {
                        // A phi's operand must be available at the end of the matching predecessor.
                        if (k < block.Preds.Count && !Dominates(definition.Block, block.Preds[k]))
                            problems.Add($"{block.Name}: phi {inst} operand {k} ({definition}) does not dominate predecessor {block.Preds[k].Name}");
                    }
                    else if (definition.Block == block)
                    {
                        if (index[definition] >= index[inst])
                            problems.Add($"{block.Name}: {inst} uses {definition} before it is defined");
                    }
                    else if (!Dominates(definition.Block, block))
                    {
                        problems.Add($"{block.Name}: {inst} uses {definition} from {definition.Block.Name}, which does not dominate it");
                    }
                }
            }
        }

        return problems;
    }

    /// <summary>Immediate dominators by the Cooper-Harvey-Kennedy iteration; <paramref name="blocks"/> is in reverse postorder.</summary>
    internal static Dictionary<IrBlock, IrBlock> Dominators(List<IrBlock> blocks)
    {
        var order = blocks.Select((b, i) => (b, i)).ToDictionary(p => p.b, p => p.i);
        var idom = new Dictionary<IrBlock, IrBlock> { [blocks[0]] = blocks[0] };
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var block in blocks.Skip(1))
            {
                IrBlock? candidate = null;
                foreach (var pred in block.Preds.Where(idom.ContainsKey))
                    candidate = candidate is null ? pred : Intersect(pred, candidate, idom, order);

                if (candidate is not null && (!idom.TryGetValue(block, out var current) || current != candidate))
                {
                    idom[block] = candidate;
                    changed = true;
                }
            }
        }

        idom.Remove(blocks[0]);
        return idom;
    }

    private static IrBlock Intersect(IrBlock a, IrBlock b, Dictionary<IrBlock, IrBlock> idom, Dictionary<IrBlock, int> order)
    {
        while (a != b)
        {
            while (order[a] > order[b])
                a = idom[a];
            while (order[b] > order[a])
                b = idom[b];
        }

        return a;
    }
}
