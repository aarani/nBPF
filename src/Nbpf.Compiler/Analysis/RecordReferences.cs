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
internal static class RecordReferences
{
    internal static void Run(IrFunction function, DiagnosticBag diagnostics)
    {
        var reserves = function.Instructions.Where(i => i.Op == Op.RingbufReserve).ToList();
        if (reserves.Count == 0)
            return;

        // Forward, may-be-open: what is still open when each block is entered, joined by union over its predecessors.
        var open = function.Blocks.ToDictionary(b => b, _ => new HashSet<IrInst>());
        var order = function.Blocks.Select((b, i) => (b, i)).ToDictionary(p => p.b, p => p.i);
        var changed = true;
        var reported = new HashSet<IrInst>();
        while (changed)
        {
            changed = false;
            foreach (var block in function.Blocks)
            {
                var state = new HashSet<IrInst>();
                foreach (var pred in block.Preds)
                    state.UnionWith(Out(pred, open[pred], diagnostics, reported, report: false));

                // Entered along the edge where a checked pointer is null: that record was never handed out.
                foreach (var fact in block.EntryFacts.Where(f => f.Fact == Fact.Null))
                    state.ExceptWith(Origins(fact.Value));

                if (!state.IsSubsetOf(open[block]))
                {
                    open[block].UnionWith(state);
                    changed = true;
                }
            }
        }

        foreach (var block in function.Blocks)
            Out(block, open[block], diagnostics, reported, report: true);
    }

    /// <summary>Applies the block's instructions to the references open on entry; at a return, reports what is left (once).</summary>
    private static HashSet<IrInst> Out(IrBlock block, HashSet<IrInst> entry, DiagnosticBag diagnostics, HashSet<IrInst> reported, bool report)
    {
        var state = new HashSet<IrInst>(entry);
        foreach (var inst in block.Insts)
        {
            switch (inst.Op)
            {
                case Op.RingbufReserve:
                    state.Add(inst);
                    break;

                case Op.CallHelper when inst.Aux is "bpf_ringbuf_submit" or "bpf_ringbuf_discard":
                    if (report && Unchecked(inst.Operands[0]))
                        diagnostics.Error(DiagnosticCodes.PossibleNullDereference,
                            "this ring buffer record is submitted or discarded before it has been checked for null: Reserve returns a record that is null when the buffer is full. Add `if (record.IsNull) return ...;` first.",
                            inst.Loc);
                    state.ExceptWith(Origins(inst.Operands[0]));
                    break;

                case Op.Return when report:
                    foreach (var leaked in state.Where(reported.Add))
                        diagnostics.Error(DiagnosticCodes.UnreleasedRecord,
                            "this ring buffer record is not submitted or discarded on every path before the program returns, and the kernel would refuse the program (\"Unreleased reference\"). " +
                            "Call Submit or Discard on it before every return after the null check.",
                            leaked.Loc);
                    break;
            }
        }

        return state;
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
