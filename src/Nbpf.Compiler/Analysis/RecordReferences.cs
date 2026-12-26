using System.Numerics;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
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
/// Before 6.4 the verifier forgets that a record it has seen checked is not null (<c>PTR_TO_MEM</c> is not among the types it knows of as such), so a second
/// test of one sends it down the null side too, with the record still held: for a target before 6.4 that side is followed, and reported.
/// </remarks>
internal static class RecordReferences
{
    /// <summary>
    /// What one path to a point knows of one reservation: whether it is open, whether it has been found not to be null, and which of the merged variables
    /// (a bit each) stand for it.
    /// </summary>
    private readonly record struct Held(bool Open, bool NotNull, BigInteger By);

    /// <summary>6.4 put <c>PTR_TO_MEM</c>, a record, among the types a test against null is decided for.</summary>
    private static readonly KernelVersion RemembersRecords = new(6, 4);

    internal static void Run(IrFunction function, KernelVersion target, DiagnosticBag diagnostics)
    {
        var reserves = function.Instructions.Where(i => i.Op == Op.RingbufReserve).ToList();
        if (reserves.Count == 0)
            return;

        foreach (var submit in function.Instructions.Where(IsRelease).Where(i => Unchecked(i.Operands[0])))
            diagnostics.Error(DiagnosticCodes.PossibleNullDereference,
                "this ring buffer record is submitted or discarded before it has been checked for null: Reserve returns a record that is null when the buffer is full. Add `if (record.IsNull) return ...;` first.",
                submit.Loc);

        var remembers = target >= RemembersRecords;
        foreach (var reserve in reserves)
        {
            if (!Leaks(function, reserve, remembers))
                continue;

            // Released on every path that can be taken, and held only down the side of a second test that the older verifier walks all the same?
            diagnostics.Error(DiagnosticCodes.UnreleasedRecord,
                !remembers && !Leaks(function, reserve, remembers: true)
                    ? $"this ring buffer record is tested for null again after it was found not to be, and a kernel before {RemembersRecords} (--target-kernel {target}) " +
                      "takes it that it may be null there too: the path where it is leaves it held, and the program is refused (\"Unreleased reference\"). " +
                      "Test each record once, right after Reserve."
                    : "this ring buffer record is not submitted or discarded on every path before the program returns, and the kernel would refuse the program (\"Unreleased reference\"). " +
                      "Call Submit or Discard on it before every return after the null check.",
                reserve.Loc);
        }
    }

    private static bool IsRelease(IrInst inst) => inst is { Op: Op.CallHelper, Aux: "bpf_ringbuf_submit" or "bpf_ringbuf_discard" };

    /// <summary>Whether some path the verifier walks reaches a return with <paramref name="reserve"/> open.</summary>
    private static bool Leaks(IrFunction function, IrInst reserve, bool remembers)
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
                            held = new Held(true, false, BigInteger.Zero); // a new record: the variables of an earlier one do not stand for it
                        else if (IsRelease(inst) && StandsFor(held, inst.Operands[0], reserve, merges))
                            held = held with { Open = false };
                        else if (inst.Op == Op.Return)
                            leaks |= held.Open;
                    }

                    foreach (var successor in block.Successors.Distinct())
                        if (Along(held, block, successor, reserve, merges, remembers) is { } there)
                            changed |= entries[successor].Add(there);
                }
            }
        }

        return leaks;
    }

    /// <summary>What a path knows after going from <paramref name="from"/> to <paramref name="to"/>, or null when the verifier does not go that way.</summary>
    private static Held? Along(Held held, IrBlock from, IrBlock to, IrInst reserve, Dictionary<IrInst, BigInteger> merges, bool remembers)
    {
        if (from.Terminator is { Op: Op.Branch } branch && branch.Targets[0] != branch.Targets[1])
        {
            var facts = new List<EdgeFact>();
            FunctionBuilder.CollectFacts(branch.Operands[0], branch.Targets[0] == to, facts);
            foreach (var fact in facts.Where(f => StandsFor(held, f.Value, reserve, merges)))
            {
                if (fact.Fact == Fact.NonNull)
                    held = held with { NotNull = true };
                else if (!held.NotNull)
                    held = held with { Open = false }; // entered along the edge where the record is null: it was never handed out
                else if (remembers)
                    return null;
            }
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
