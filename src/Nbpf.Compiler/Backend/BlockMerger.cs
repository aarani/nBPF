namespace Nbpf.Compiler.Backend;

/// <summary>
/// Makes one block of the blocks that are the same instructions, after registers are allocated. A program that returns the same value from four places
/// (<c>return XdpAction.Pass</c> after each check that fails) has <c>w0 = 2; exit</c> four times; one is enough, and the jumps go to it. The same holds for any
/// two blocks that do the same and go on to the same place, and for a block that ends as a whole other block reads: it jumps there for its end. A block
/// that is only a jump is skipped by what jumps to it, and what nothing reaches any more is dropped.
/// </summary>
internal static class BlockMerger
{
    internal static void Run(MFunction function)
    {
        bool changed;
        do
        {
            changed = Thread(function) | Merge(function) | ShareEnds(function);
            changed |= DropUnreached(function);
        }
        while (changed);
    }

    private static void Redirect(MFunction function, MBlock from, MBlock to)
    {
        foreach (var inst in function.Blocks.SelectMany(b => b.Insts))
        {
            if (inst.Target == from)
                inst.Target = to;
        }
    }

    /// <summary>A block that is one unconditional jump to another block: whoever jumps to it can jump there.</summary>
    private static bool Thread(MFunction function)
    {
        var changed = false;
        foreach (var block in function.Blocks.Skip(1).ToList())
        {
            if (block.Insts is [{ IsUnconditionalJump: true, Target: { } target }] && target != block
                && function.Blocks.SelectMany(b => b.Insts).Any(i => i.Target == block))
            {
                Redirect(function, block, target);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>What a block does, as text: two blocks with the same text are the same instructions, going to the same blocks.</summary>
    private static string? Signature(MBlock block, Dictionary<MBlock, int> number)
    {
        var text = new System.Text.StringBuilder();
        foreach (var inst in block.Insts)
        {
            // A label is a place in this block alone, and a pseudo instruction is expanded by now.
            if (inst.Kind != MKind.Insn || inst.LabelId >= 0)
                return null;
            text.Append(inst.Opcode).Append(' ').Append(inst.Dst).Append(' ').Append(inst.Src).Append(' ').Append(inst.Off).Append(' ').Append(inst.Imm)
                .Append(' ').Append(inst.Imm64).Append(' ').Append(inst.Target is null ? -1 : number[inst.Target]).Append(' ').Append((int?)inst.RelocKind ?? -1)
                .Append(' ').Append(inst.RelocTarget is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(inst.RelocTarget)).Append('\n');
        }

        return text.ToString();
    }

    private static bool SameRelocations(MBlock a, MBlock b) =>
        a.Insts.Zip(b.Insts).All(pair => ReferenceEquals(pair.First.RelocTarget, pair.Second.RelocTarget) || Equals(pair.First.RelocTarget, pair.Second.RelocTarget));

    private static bool Merge(MFunction function)
    {
        // A jump reaches 32,767 instructions either way, and one to a block shared by the whole function can be as long as the function.
        if (function.Blocks.Sum(b => b.Insts.Sum(i => i.Opcode == Isa.LdImm64 ? 2 : 1)) > short.MaxValue)
            return false;

        var number = function.Blocks.Select((b, i) => (b, i)).ToDictionary(p => p.b, p => p.i);
        var last = new Dictionary<string, MBlock>();
        var changed = false;
        // From the end: the block that stays is the last of its kind, so the jumps to it go forward, as a compiler's shared exit is at the end. The entry
        // block is where the function starts and is never the one to go.
        foreach (var block in Enumerable.Reverse(function.Blocks).ToList())
        {
            if (block.Insts.Count == 0 || Signature(block, number) is not { } signature)
                continue;
            if (!last.TryGetValue(signature, out var kept))
            {
                last[signature] = block;
                continue;
            }

            if (block == function.Blocks[0] || !SameRelocations(kept, block))
                continue;
            Redirect(function, block, kept);
            function.Blocks.Remove(block);
            changed = true;
        }

        return changed;
    }

    private static string Line(MInst inst, Dictionary<MBlock, int> number) =>
        $"{inst.Opcode} {inst.Dst} {inst.Src} {inst.Off} {inst.Imm} {inst.Imm64} {(inst.Target is null ? -1 : number[inst.Target])}";

    /// <summary>
    /// A block whose last instructions are the whole of another block that leaves the function (<c>w0 = 0; exit</c> after a store, beside a block that is
    /// <c>w0 = 0; exit</c>): the first jumps to the second where the common part starts. Nothing with a relocation is shared this way.
    /// </summary>
    private static bool ShareEnds(MFunction function)
    {
        if (function.Blocks.Sum(b => b.Insts.Sum(i => i.Opcode == Isa.LdImm64 ? 2 : 1)) > short.MaxValue)
            return false;

        var number = function.Blocks.Select((b, i) => (b, i)).ToDictionary(p => p.b, p => p.i);
        bool Plain(MInst inst) => inst.Kind == MKind.Insn && inst.LabelId < 0 && inst.RelocKind is null && inst.RelocTarget is null;
        bool Leaves(MBlock block) => block.Insts.Count >= 2 && block.Insts.All(Plain) && block.Insts[^1].Opcode == (Isa.JMP | Isa.EXIT);

        var changed = false;
        foreach (var exit in function.Blocks.Where(Leaves).ToList())
        {
            var length = exit.Insts.Count;
            foreach (var block in function.Blocks)
            {
                if (block == exit || block.Insts.Count <= length)
                    continue;
                var end = block.Insts.Skip(block.Insts.Count - length).ToList();
                if (!end.All(Plain) || !end.Zip(exit.Insts).All(pair => Line(pair.First, number) == Line(pair.Second, number)))
                    continue;

                block.Insts.RemoveRange(block.Insts.Count - length, length);
                block.Insts.Add(new MInst { Kind = MKind.Insn, Opcode = Isa.Jmp(Isa.JA, Isa.K, false), Target = exit, Loc = end[0].Loc });
                changed = true;
            }
        }

        return changed;
    }

    private static bool DropUnreached(MFunction function)
    {
        var reached = new HashSet<MBlock> { function.Blocks[0] };
        var work = new Stack<MBlock>([function.Blocks[0]]);
        while (work.Count > 0)
        {
            foreach (var successor in work.Pop().Successors)
            {
                if (reached.Add(successor))
                    work.Push(successor);
            }
        }

        return function.Blocks.RemoveAll(b => !reached.Contains(b)) > 0;
    }
}
