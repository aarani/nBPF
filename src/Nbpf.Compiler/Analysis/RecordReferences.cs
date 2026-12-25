using System.Numerics;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// A ring buffer record reserved with <c>Reserve</c> is a reference the kernel holds until the program submits or
/// discards it: a program that returns with one still open is refused ("Unreleased reference") with a message
/// that names an instruction, not a line. This follows each reservation along every path of a function and
/// reports, at the <c>Reserve</c> call, a path that reaches a return with it still open (<see cref="DiagnosticCodes.UnreleasedRecord"/>).
/// The path where the buffer was full holds no reference, so a record on the edge where it is known to be null
/// is not open. It also reports submitting a record before checking it for null.
/// </summary>
/// <remarks>
/// What an edge proves holds for the paths that take it, so paths that differ are not merged: a block can be entered with the record open and, along
/// another edge, closed. Where records meet in one variable (<c>c ? a : b</c>), each path remembers which reservation the variable stands for on it, so
/// submitting or testing the variable says nothing about the other one. One reservation is followed at a time, which keeps the paths apart few.
/// </remarks>
internal static class RecordReferences
{
    /// <summary>What one path to a point knows of one reservation: whether it is open, and which of the merged variables (a bit each) stand for it.</summary>
    private readonly record struct Held(bool Open, BigInteger By);

    internal static void Run(IrFunction function, DiagnosticBag diagnostics)
    {
        var reserves = function.Instructions.Where(i => i.Op == Op.RingbufReserve).ToList();
        if (reserves.Count == 0)
            return;

        foreach (var submit in function.Instructions.Where(IsRelease).Where(i => Unchecked(i.Operands[0])))
            diagnostics.Error(DiagnosticCodes.PossibleNullDereference,
                "this ring buffer record is submitted or discarded before it has been checked for null: Reserve returns a record that is null when the buffer is full. Add `if (record.IsNull) return ...;` first.",
                submit.Loc);

        foreach (var reserve in reserves)
        {
            if (Leaks(function, reserve))
                diagnostics.Error(DiagnosticCodes.UnreleasedRecord,
                    "this ring buffer record is not submitted or discarded on every path before the program returns, and the kernel would refuse the program (\"Unreleased reference\"). " +
                    "Call Submit or Discard on it before every return after the null check.",
                    reserve.Loc);
        }
    }

    private static bool IsRelease(IrInst inst) => inst is { Op: Op.CallHelper, Aux: "bpf_ringbuf_submit" or "bpf_ringbuf_discard" };

    /// <summary>Whether some path reaches a return with <paramref name="reserve"/> open.</summary>
    private static bool Leaks(IrFunction function, IrInst reserve)
    {
        // The variables that can stand for this reservation: the merges it reaches.
        var merges = new Dictionary<IrInst, BigInteger>();
        foreach (var phi in function.Instructions.Where(i => i.Op == Op.Phi && Origins(i).Contains(reserve)))
            merges[phi] = BigInteger.One << merges.Count;

        // Forward, over the set of what different paths know on entry to each block: it only grows, so this ends.
        var entries = function.Blocks.ToDictionary(b => b, _ => new HashSet<Held>());
        entries[function.Blocks[0]].Add(default);
        var changed = true;
        var leaks = false;
        while (changed)
        {
            changed = false;
            foreach (var block in function.Blocks)
            {
                foreach (var path in entries[block].ToList())
                {
                    var held = path;
                    foreach (var inst in block.Insts)
                    {
                        if (inst == reserve)
                            held = new Held(true, BigInteger.Zero); // a new record: the variables of an earlier one do not stand for it
                        else if (IsRelease(inst) && StandsFor(held, inst.Operands[0], reserve, merges))
                            held = held with { Open = false };
                        else if (inst.Op == Op.Return)
                            leaks |= held.Open;
                    }

                    foreach (var successor in block.Successors.Distinct())
                        changed |= entries[successor].Add(Along(held, block, successor, reserve, merges));
                }
            }
        }

        return leaks;
    }

    /// <summary>What a path knows after going from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static Held Along(Held held, IrBlock from, IrBlock to, IrInst reserve, Dictionary<IrInst, BigInteger> merges)
    {
        // Entered along the edge where a checked pointer is null: that record was never handed out.
        if (from.Terminator is { Op: Op.Branch } branch && branch.Targets[0] != branch.Targets[1])
        {
            var facts = new List<EdgeFact>();
            FunctionBuilder.CollectFacts(branch.Operands[0], branch.Targets[0] == to, facts);
            if (facts.Any(f => f.Fact == Fact.Null && StandsFor(held, f.Value, reserve, merges)))
                held = held with { Open = false };
        }

        // The merges of the block take what they are given on this edge, all at once.
        var by = held.By;
        var index = to.Preds.IndexOf(from);
        foreach (var phi in to.Insts.TakeWhile(i => i.Op == Op.Phi))
        {
            if (!merges.TryGetValue(phi, out var bit))
                continue;
            by = StandsFor(held, phi.Operands[index], reserve, merges) ? by | bit : by & ~bit;
        }

        return held with { By = by };
    }

    /// <summary>Whether a value is this reservation's record on the path.</summary>
    private static bool StandsFor(Held held, IrInst value, IrInst reserve, Dictionary<IrInst, BigInteger> merges)
    {
        while (value.Op == Op.Refine)
            value = value.Operands[0];
        return value == reserve || merges.TryGetValue(value, out var bit) && !(held.By & bit).IsZero;
    }

    /// <summary>Whether some path brings a reservation here with no null check on it: one is reached through merges alone.</summary>
    private static bool Unchecked(IrInst value)
    {
        var seen = new HashSet<IrInst>();
        var work = new Stack<IrInst>([value]);
        while (work.Count > 0)
        {
            var next = work.Pop();
            if (!seen.Add(next))
                continue;
            if (next.Op == Op.RingbufReserve)
                return true;
            if (next.Op == Op.Phi)
                foreach (var operand in next.Operands)
                    work.Push(operand);
        }

        return false;
    }

    /// <summary>The reservations a pointer can be, through the copies that null checks make and the merges of paths.</summary>
    private static HashSet<IrInst> Origins(IrInst value)
    {
        var found = new HashSet<IrInst>();
        var seen = new HashSet<IrInst>();
        var work = new Stack<IrInst>([value]);
        while (work.Count > 0)
        {
            var next = work.Pop();
            if (!seen.Add(next))
                continue;
            if (next.Op == Op.RingbufReserve)
                found.Add(next);
            else if (next.Op is Op.Refine or Op.Phi)
                foreach (var operand in next.Operands)
                    work.Push(operand);
        }

        return found;
    }
}
