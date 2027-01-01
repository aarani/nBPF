namespace Nbpf.Compiler.Backend;

/// <summary>
/// Writes a loop with its test at the bottom, after registers are allocated. A <c>for</c> or a <c>while</c> is translated with its test at the top: the
/// test jumps out when it fails, and the end of the body jumps back to it, two jumps for every round. With the test written after the body, the body's end
/// falls into it and it jumps back to the body while it holds: one jump a round.
/// <para><b>Which loops.</b> One whose test holds the first time it is made (a counter that starts at a constant below its constant limit), and whose test
/// is all its block does. Such a loop is entered at its body: what led to the test leads there, and the test is made for the first time after the first
/// round. That is one instruction fewer than the loop had, and it is the shape the verifiers of Linux 5.15 and 6.1 need: their check of the control flow
/// takes a loop only where the edge that closes it is a jump, and a body that fell into a test which had been jumped to from before the loop closed it
/// by falling. (A loop whose first test is not known would need the test written twice, once before the loop: it stays as it is.)</para>
/// <para>The blocks of the loop are written together, the test last, and the blocks written among them that are not of the loop (where a <c>break</c> goes,
/// which the order the blocks come in puts before the end of the body) after it.</para>
/// <para>An order is taken only if it is no more instructions than the one it replaces, counted as the emitter will write them: a jump to the block
/// written next is not written, and a branch over one jump is turned round.</para>
/// </summary>
internal static class LoopLayout
{
    internal static void Run(MFunction function)
    {
        // Where the longest jump of a function this long might no longer reach, nothing is moved.
        if (function.Blocks.Sum(b => b.Insts.Sum(i => i.Opcode == Isa.LdImm64 ? 2 : 1)) > short.MaxValue)
            return;

        var tried = new HashSet<MBlock>();
        for (var again = true; again;)
        {
            again = false;
            var blocks = function.Blocks;
            for (var h = 1; h < blocks.Count - 1 && !again; h++)
            {
                var test = blocks[h];
                // A block that is only a test that holds at first, going one of two ways, and that a block written later jumps back to.
                if (!test.HoldsAtFirst || test.Insts is not [{ IsJump: true, IsUnconditionalJump: false, Target: { } taken }, { IsUnconditionalJump: true, Target: { } other }]
                    || !tried.Add(test))
                    continue;
                var back = blocks.Skip(h + 1).Where(b => b.Successors.Contains(test)).ToList();
                if (back.Count == 0)
                    continue;

                // The loop: the test, and every block that gets to a jump back without going through the test.
                var loop = new HashSet<MBlock> { test };
                var work = new Stack<MBlock>(back);
                while (work.Count > 0)
                {
                    var block = work.Pop();
                    if (loop.Add(block))
                        foreach (var before in blocks.Where(b => b.Successors.Contains(block)))
                            work.Push(before);
                }

                // It has to be entered at the test only, and be written from the test on; its last block ends with the jump back, to fall into the test.
                if (loop.Any(b => blocks.IndexOf(b) < h) || blocks.Any(b => !loop.Contains(b) && b.Successors.Any(s => s != test && loop.Contains(s))))
                    continue;
                var last = blocks.Last(loop.Contains);
                if (last == test || last.Insts[^1] is not { IsUnconditionalJump: true, Target: { } target } || target != test)
                    continue;
                // One way of the test goes on in the loop, and that is where the loop starts.
                if (loop.Contains(taken) == loop.Contains(other))
                    continue;
                var body = loop.Contains(taken) ? taken : other;

                var l = blocks.IndexOf(last);
                var order = blocks.Take(h).Concat(blocks.Skip(h + 1).Take(l - h).Where(loop.Contains)).Append(test)
                    .Concat(blocks.Skip(h + 1).Take(l - h).Where(b => !loop.Contains(b))).Concat(blocks.Skip(l + 1)).ToList();
                var entries = blocks.Where(b => !loop.Contains(b)).SelectMany(b => b.Insts).Where(i => i.Target == test).ToList();
                foreach (var entry in entries)
                    entry.Target = body;
                if (Written(order) > Written(blocks))
                {
                    foreach (var entry in entries)
                        entry.Target = test;
                    continue;
                }

                blocks.Clear();
                blocks.AddRange(order);
                again = true;
            }
        }
    }
    /// <summary>The instructions an order of the blocks is written as: a jump to the next block is not written, and a branch to it over a jump is one branch.</summary>
    private static int Written(List<MBlock> blocks)
    {
        var count = 0;
        for (var b = 0; b < blocks.Count; b++)
        {
            var insts = blocks[b].Insts;
            count += insts.Sum(i => i.Kind != MKind.Insn ? 0 : i.Opcode == Isa.LdImm64 ? 2 : 1);
            var next = b + 1 < blocks.Count ? blocks[b + 1] : null;
            if (next is null || insts.Count == 0)
                continue;
            if (insts[^1] is { IsUnconditionalJump: true, Target: { } target } && target == next)
                count--;
            else if (insts.Count >= 2 && insts[^1] is { IsUnconditionalJump: true } && insts[^2] is { IsJump: true, IsUnconditionalJump: false, Target: { } taken } branch
                     && taken == next && Isa.Invert(branch.Opcode) is not null)
                count--;
        }

        return count;
    }
}
