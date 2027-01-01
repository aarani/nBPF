using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// Writes a short loop over a packet as its rounds, one after the other. A loop that reads the packet at an offset its counter gives checks a variable
/// offset in every round: the pointer has to be made, and compared, before anything is read. Round by round the counter is a constant, so each offset is
/// one, each check is the cheap one of a constant offset, and the counter, its step and the loop's test are gone.
/// <list type="bullet">
/// <item><b>Which.</b> A loop with no loop inside it, that the verifier walks with an exact counter for a known number of rounds (<see cref="FlowFacts"/>),
/// at most <see cref="MostRounds"/> of them, and in which a packet check or a place in the packet takes its offset from such a counter. Other loops are
/// left as loops: unrolled they would only be longer.</item>
/// <item><b>How much longer.</b> This trades instructions for time, so it is bounded: the function is compiled with the loop and with its rounds, and the
/// rounds are kept if they are at most <see cref="MostLonger"/> instructions more and the stack no deeper.</item>
/// <item><b>How.</b> The loop's blocks are copied once for each round. In a copy the counters are their constants, the loop's test is a jump (on, or out in
/// the copy after the last round), and what a round left for the next is what the copy before it computed. A value of the loop that is used after it is,
/// there, the value of whichever copy was left: a phi where more than one can have been.</item>
/// </list>
/// </summary>
internal static class LoopUnroller
{
    /// <summary>A loop of more rounds than this is left a loop.</summary>
    internal const int MostRounds = 32;

    /// <summary>The most instructions a function may grow by for one loop's rounds.</summary>
    internal const int MostLonger = 96;

    /// <param name="every">For tests: every loop that can be written as its rounds is, whatever it reads and however long the function gets.</param>
    /// <returns>Whether a loop was unrolled.</returns>
    internal static bool Run(IrFunction function, PacketWrites packets, bool every = false)
    {
        var any = false;
        // One loop at a time: the function is another function afterwards.
        for (var again = true; again;)
        {
            again = false;
            var flow = new FlowFacts(function);
            foreach (var loop in flow.Loops.OrderBy(l => function.Blocks.IndexOf(l.Header)))
            {
                if (!Worth(function, loop, flow, every))
                    continue;
                if (!every)
                {
                    if (Inliner.Measure(Inliner.Clone(function).Copy, packets) is not { } before)
                        continue;
                    var (trial, _) = Inliner.Clone(function);
                    var there = new FlowFacts(trial);
                    Unroll(trial, there.LoopAt(trial.Blocks[function.Blocks.IndexOf(loop.Header)])!, there);
                    if (Inliner.Measure(trial, packets) is not { } after || after.Slots > before.Slots + MostLonger || after.Frame > before.Frame)
                        continue;
                }

                Unroll(function, loop, flow);
                any = again = true;
                break;
            }
        }

        return any;
    }

    /// <summary>Whether a loop is one to write out: short, exactly counted, with no loop inside, and reading the packet at an offset its counter gives.</summary>
    private static bool Worth(IrFunction function, FlowFacts.Loop loop, FlowFacts flow, bool every)
    {
        if (loop.Rounds is not (>= 1 and <= MostRounds) || loop.Test is null)
            return false;
        if (flow.Loops.Any(inner => inner != loop && loop.Blocks.Contains(inner.Header)))
            return false;
        // Every way round has to end in one of the loop's own blocks, and the loop to be entered at its header only.
        if (loop.Blocks.Any(b => b != loop.Header && b.Preds.Any(p => !loop.Blocks.Contains(p))))
            return false;

        // What is after the loop may not name one instruction of it as the check that covers it, or as the load to take again: there will be several.
        var ofTheLoop = loop.Blocks.SelectMany(b => b.Insts).ToHashSet();
        if (function.Instructions.Any(i => !loop.Blocks.Contains(i.Block)
                && ((i.Reuses is { } reused && ofTheLoop.Contains(reused)) || (i.Aux is Analysis.PacketCover cover && ofTheLoop.Contains(cover.Check)))))
            return false;

        if (every)
            return function.Instructions.Count() * (loop.Rounds.Value + 1) < 20_000;

        var counters = loop.Header.Insts.Where(i => i.Op == Op.Phi && flow.Counter(i, loop) is not null).ToHashSet();
        bool FromACounter(IrInst value, int depth) =>
            counters.Contains(value)
            || (depth > 0 && value.Op is Op.Binary or Op.Convert && loop.Blocks.Contains(value.Block) && value.Operands.Any(o => FromACounter(o, depth - 1)));
        return loop.Blocks.SelectMany(b => b.Insts).Any(i => i.Op is Op.PacketHas or Op.PacketTryRead or Op.PacketRefAt && FromACounter(i.Operands[1], 4));
    }

    private static void Unroll(IrFunction function, FlowFacts.Loop loop, FlowFacts flow)
    {
        var rounds = loop.Rounds!.Value;
        var header = loop.Header;
        var body = function.Blocks.Where(loop.Blocks.Contains).ToList();
        var ofTheLoop = body.SelectMany(b => b.Insts).ToHashSet();
        var headerPhis = header.Insts.Where(i => i.Op == Op.Phi).ToList();
        var cameFrom = header.Preds.ToList();
        var took = headerPhis.ToDictionary(phi => phi, phi => phi.Operands.ToList());
        var counters = headerPhis.Select(phi => (Phi: phi, Counter: flow.Counter(phi, loop))).Where(c => c.Counter is not null).ToDictionary(c => c.Phi, c => c.Counter!.Value);
        var test = loop.Test!;
        var (stay, leave) = loop.StaysOnTrue ? (test.Targets[0], test.Targets[1]) : (test.Targets[1], test.Targets[0]);

        // What leaves the loop, as it is now: from which block to which, and what each phi there takes from it.
        var exits = new List<(IrBlock From, IrBlock To, List<IrInst> Taken)>();
        foreach (var to in body.SelectMany(b => b.Successors).Distinct().Where(t => !loop.Blocks.Contains(t)).ToList())
        {
            var phis = to.Insts.Where(i => i.Op == Op.Phi).ToList();
            for (var i = to.Preds.Count - 1; i >= 0; i--)
            {
                if (!loop.Blocks.Contains(to.Preds[i]))
                    continue;
                exits.Add((to.Preds[i], to, [.. phis.Select(phi => phi.Operands[i])]));
                to.Preds.RemoveAt(i);
                foreach (var phi in phis)
                    phi.Operands.RemoveAt(i);
            }
        }

        // A copy for each round after the first, which is the loop's own blocks. The copy after the last round is reached only to find the test failing.
        var nextBlock = function.Blocks.Max(b => b.Id) + 1;
        var blocks = new List<Dictionary<IrBlock, IrBlock>> { body.ToDictionary(b => b, b => b) };
        var values = new List<Dictionary<IrInst, IrInst>> { new() };
        for (var round = 1; round <= rounds; round++)
        {
            var copies = body.ToDictionary(b => b, _ => new IrBlock(nextBlock++));
            var map = new Dictionary<IrInst, IrInst>();
            foreach (var inst in ofTheLoop)
            {
                map[inst] = new IrInst(inst.Op, inst.Shape)
                {
                    Imm = inst.Imm, Sub = inst.Sub, Aux = inst.Aux, Loc = inst.Loc, Kind = inst.Kind, DeadOnFailure = inst.DeadOnFailure, Buffers = inst.Buffers,
                    TakesNull = inst.TakesNull, Block = copies[inst.Block],
                };
            }

            foreach (var block in body)
            {
                foreach (var inst in block.Insts)
                {
                    var copy = map[inst];
                    copies[block].Insts.Add(copy);
                    copy.Operands.AddRange(inst.Operands.Select(o => map.GetValueOrDefault(o, o)));
                    copy.Targets.AddRange(inst.Targets.Select(t => copies.GetValueOrDefault(t, t)));
                    copy.Reuses = inst.Reuses is { } reused ? map.GetValueOrDefault(reused, reused) : null;
                    if (inst.Aux is Analysis.PacketCover cover)
                        copy.Aux = cover with { Check = map.GetValueOrDefault(cover.Check, cover.Check) };
                }

                if (block != header)
                    copies[block].Preds.AddRange(block.Preds.Select(p => copies[p]));
            }

            blocks.Add(copies);
            values.Add(map);
        }

        IrInst In(int round, IrInst value) => values[round].GetValueOrDefault(value, value);

        // Each round is entered from the one before: its header takes what the ways round left there, and the ways round go on to it.
        for (var round = 1; round <= rounds; round++)
        {
            var head = blocks[round][header];
            foreach (var phi in headerPhis)
                In(round, phi).Operands.Clear();
            for (var i = 0; i < cameFrom.Count; i++)
            {
                if (!loop.Blocks.Contains(cameFrom[i]))
                    continue;
                var from = blocks[round - 1][cameFrom[i]];
                head.Preds.Add(from);
                foreach (var phi in headerPhis)
                    In(round, phi).Operands.Add(In(round - 1, took[phi][i]));
                var jump = from.Insts[^1];
                for (var t = 0; t < jump.Targets.Count; t++)
                    if (jump.Targets[t] == blocks[round - 1][header])
                        jump.Targets[t] = head;
            }
        }

        // The first round is entered from outside only.
        for (var i = cameFrom.Count - 1; i >= 0; i--)
        {
            if (!loop.Blocks.Contains(cameFrom[i]))
                continue;
            header.Preds.RemoveAt(i);
            foreach (var phi in headerPhis)
                phi.Operands.RemoveAt(i);
        }

        // The counters are what they are in each round.
        for (var round = 0; round <= rounds; round++)
        {
            var head = blocks[round][header];
            foreach (var (phi, counter) in counters)
            {
                var was = In(round, phi);
                var now = new IrInst(Op.Const, IrShape.I32) { Imm = (int)(counter.Start + unchecked((uint)round * counter.Step)), Loc = phi.Loc, Block = head };
                head.Insts[head.Insts.IndexOf(was)] = now;
                foreach (var user in blocks.SelectMany(c => c.Values).SelectMany(block => block.Insts))
                    for (var i = 0; i < user.Operands.Count; i++)
                        if (user.Operands[i] == was)
                            user.Operands[i] = now;
                values[round][phi] = now;
            }

            // Constants first in the block, where a phi may not come after them.
            var constants = head.Insts.Where(i => i.Op == Op.Const && counters.Keys.Any(phi => values[round][phi] == i)).ToList();
            head.Insts.RemoveAll(constants.Contains);
            head.Insts.InsertRange(head.Insts.TakeWhile(i => i.Op == Op.Phi).Count(), constants);
        }

        // The test goes on in every round but the copy after the last, where it leaves.
        for (var round = 0; round <= rounds; round++)
        {
            var branch = In(round, test);
            // Going on is into this round's next block, or, where the test is the last thing in a round (a do/while), into the next round.
            var on = stay != header ? blocks[round][stay] : round < rounds ? blocks[round + 1][header] : null;
            var (to, dropped) = round < rounds ? (on!, (IrBlock?)null) : (leave, on);
            branch.Op = Op.Jump;
            branch.Operands.Clear();
            branch.Targets.Clear();
            branch.Targets.Add(to);
            if (dropped is not null)
                Forget(dropped, branch.Block);
        }

        // What left the loop leaves each round: the blocks after it are reached from every copy that still goes there, and take from it what they took.
        foreach (var (from, to, taken) in Enumerable.Reverse(exits))
        {
            var phis = to.Insts.Where(i => i.Op == Op.Phi).ToList();
            for (var round = 0; round <= rounds; round++)
            {
                var copy = blocks[round][from];
                if (!copy.Insts[^1].Targets.Contains(to))
                    continue;
                to.Preds.Add(copy);
                for (var p = 0; p < phis.Count; p++)
                    phis[p].Operands.Add(In(round, taken[p]));
            }
        }

        function.Blocks.AddRange(blocks.Skip(1).SelectMany(c => c.Values));

        // A value of the loop that is used after it is, there, the value of the copy that was left.
        var copyOf = new Dictionary<IrBlock, int>();
        for (var round = 0; round <= rounds; round++)
            foreach (var block in blocks[round].Values)
                copyOf[block] = round;
        var reachable = Reachable(function);
        var atStart = new Dictionary<(IrInst Value, IrBlock Block), IrInst>();
        IrInst AtEnd(IrInst value, IrBlock block) => copyOf.TryGetValue(block, out var round) ? In(round, value) : AtStart(value, block);
        IrInst AtStart(IrInst value, IrBlock block)
        {
            if (atStart.TryGetValue((value, block), out var known))
                return known;
            var preds = block.Preds.Where(reachable.Contains).ToList();
            if (preds.Count == 1)
                return atStart[(value, block)] = AtEnd(value, preds[0]);

            // Ways meet: a phi, which is there before they are asked, in case one of them comes round to here.
            var phi = new IrInst(Op.Phi, value.Shape) { Kind = value.Kind, Loc = value.Loc, Block = block };
            atStart[(value, block)] = phi;
            block.Insts.Insert(0, phi);
            phi.Operands.AddRange(block.Preds.Select(p => reachable.Contains(p) ? AtEnd(value, p) : phi));
            return phi;
        }

        foreach (var user in function.Blocks.Where(b => reachable.Contains(b) && !copyOf.ContainsKey(b)).SelectMany(b => b.Insts).ToList())
        {
            for (var i = 0; i < user.Operands.Count; i++)
            {
                if (!ofTheLoop.Contains(user.Operands[i]))
                    continue;
                var from = user.Op == Op.Phi ? user.Block.Preds[i] : null;
                if (from is not null && !reachable.Contains(from))
                    continue;
                user.Operands[i] = from is not null ? AtEnd(user.Operands[i], from) : AtStart(user.Operands[i], user.Block);
            }
        }

        Inliner.Finish(function);
        Trivial(function);
    }
    /// <summary>Takes a block out of the blocks one leads to: the place among its predecessors goes, and the value each phi took from there.</summary>
    private static void Forget(IrBlock block, IrBlock from)
    {
        var at = block.Preds.IndexOf(from);
        if (at < 0)
            return;
        block.Preds.RemoveAt(at);
        foreach (var phi in block.Insts.Where(i => i.Op == Op.Phi))
            phi.Operands.RemoveAt(at);
    }

    private static HashSet<IrBlock> Reachable(IrFunction function)
    {
        var seen = new HashSet<IrBlock> { function.Blocks[0] };
        var work = new Stack<IrBlock>([function.Blocks[0]]);
        while (work.Count > 0)
            foreach (var next in work.Pop().Successors)
                if (seen.Add(next))
                    work.Push(next);
        return seen;
    }

    /// <summary>A phi that takes the same value whichever way it is reached is that value.</summary>
    internal static void Trivial(IrFunction function)
    {
        for (var again = true; again;)
        {
            again = false;
            foreach (var phi in function.Instructions.Where(i => i.Op == Op.Phi).ToList())
            {
                var taken = phi.Operands.Where(o => o != phi).Distinct().ToList();
                if (taken.Count != 1)
                    continue;
                foreach (var user in function.Instructions)
                {
                    for (var i = 0; i < user.Operands.Count; i++)
                        if (user.Operands[i] == phi)
                            user.Operands[i] = taken[0];
                    if (user.Reuses == phi)
                        user.Reuses = taken[0];
                    if (user.Aux is Analysis.PacketCover cover && cover.Check == phi)
                        user.Aux = cover with { Check = taken[0] };
                }

                phi.Block.Insts.Remove(phi);
                again = true;
            }
        }
    }
}
