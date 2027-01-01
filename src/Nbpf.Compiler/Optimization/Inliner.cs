using System.Reflection;
using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// Puts the body of a function of the program where it is called, so that the call, the moves of its arguments and the registers kept across it are not paid
/// for, and so that the passes after this one see across what was a call (a header read in the caller and used in the callee, a local of the caller the
/// callee fills through a reference).
/// <list type="bullet">
/// <item><b>Which.</b> A function that no program calls from more than one place, whatever its size; and a short one wherever it is called. The places are
/// counted for each program by itself, along every chain of calls from it, because a program is loaded with its own copy of each function it calls:
/// <c>Read</c> called once from each of two programs is in both of them either way, and inlined it is in neither a second time.</item>
/// <item><b>Only where it is measured not to cost.</b> The caller is compiled as it is and with the call inlined, and the call is inlined if the caller is
/// then no more instructions than it was (with the callee's added, where the callee is no longer in the program), and no chain of calls from it needs more
/// stack. Nothing smaller than the backend itself says this: what an inlined body costs is mostly how the registers then fall, since more values are alive
/// at once in one function than in either of two.</item>
/// <item><b>The stack.</b> A callee's locals become locals of the caller, for as long as the caller runs: two functions called one after the other took
/// turns on the stack, and inlined they lie side by side. That is part of what is measured. The pass runs after the passes that take locals away (a header
/// that is only read needs none), so that what those leave is what is counted.</item>
/// <item><b>Which not.</b> A function the kernel calls back (its address is taken); one marked <c>[MethodImpl(MethodImplOptions.NoInlining)]</c>, which says
/// in C# what it says here; and any function where the caller would grow past <see cref="Largest"/> instructions.</item>
/// <item><b>When.</b> After every check has judged the program as it was written, so a program is accepted or refused the same with the optimizer and without,
/// and a diagnostic names the line in the function it is about. The callee's instructions keep their lines, which is what the verifier's log is read by.</item>
/// <item><b>The callee's locals</b> that it reads before writing all of them are zero when it starts, as C# says a local is: that was the fresh frame of a
/// call, and is now a zeroing where the body starts, since the body may be in a loop.</item>
/// </list>
/// A function nothing calls any more is dropped from the module.
/// </summary>
internal static class Inliner
{

    /// <summary>No caller is grown past this many instructions.</summary>
    internal const int Largest = 8192;

    /// <param name="functions">The functions of the object, from which those nothing calls any more are taken out.</param>
    /// <param name="programs">The functions that are entered from outside; the programs of the object when null.</param>
    /// <returns>The functions that are left, callers before what they call, and whether anything was inlined.</returns>
    internal static (IReadOnlyList<IrFunction> Left, bool Changed) Run(List<IrFunction> functions, IReadOnlyList<IrFunction> callersFirst, IReadOnlyList<IrFunction>? programs = null)
    {
        programs ??= [.. functions.Where(f => f.Program is not null)];
        var any = false;
        var addressTaken = new HashSet<IrFunction>(functions.SelectMany(f => f.Instructions).Where(i => i.Op == Op.FuncAddr).Select(i => (IrFunction)i.Aux!));
        // For each function, the most places one program calls it from, a function called from two places counting twice for what it calls. Inlining
        // changes none of these numbers: the places move up into the caller and stay as many.
        var sites = new Dictionary<IrFunction, long>();
        foreach (var program in programs)
        {
            var times = new Dictionary<IrFunction, long> { [program] = 1 };
            foreach (var function in callersFirst)
            {
                if (!times.TryGetValue(function, out var runs))
                    continue;
                foreach (var reference in function.Instructions.Where(i => i.Op is Op.Call or Op.FuncAddr))
                {
                    var target = (IrFunction)reference.Aux!;
                    times[target] = Math.Min(times.GetValueOrDefault(target) + runs, int.MaxValue);
                }
            }

            foreach (var (function, count) in times)
                sites[function] = Math.Max(sites.GetValueOrDefault(function), count);
        }

        // The called before their callers: what is put into a caller has already had put into it what it calls.
        var measured = new Dictionary<IrFunction, (int Slots, int Frame)>();
        foreach (var caller in callersFirst.Reverse())
        {
            var changed = false;
            foreach (var call in caller.Instructions.Where(i => i.Op == Op.Call).ToList())
            {
                var callee = (IrFunction)call.Aux!;
                if (callee == caller || addressTaken.Contains(callee) || programs.Contains(callee) || callee.IsCallback
                    || callee.FirstParameterRegister != 0 || callee.NodeOffset != 0
                    || callee.Method.ImplAttributes.HasFlag(MethodImplAttributes.NoInlining))
                    continue;
                // A function called from several places of a program is tried only if it is short: a body of about what two calls cost.
                var size = Weight(callee);
                var once = sites.GetValueOrDefault(callee) <= 1;
                if ((!once && size > 2 * (call.Operands.Count + 2)) || Weight(caller) + size > Largest || !Pays(caller, call, once, measured))
                    continue;

                Inline(caller, call);
                Finish(caller);
                measured.Remove(caller);
                changed = true;

            }

            any |= changed;
        }

        // What nothing calls any more, and what only such functions called.
        var left = new HashSet<IrFunction>();
        void Keep(IrFunction function)
        {
            if (!left.Add(function))
                return;
            foreach (var reference in function.Instructions.Where(i => i.Op is Op.Call or Op.FuncAddr))
                Keep((IrFunction)reference.Aux!);
        }

        foreach (var program in programs)
            Keep(program);
        functions.RemoveAll(f => !left.Contains(f));
        return ([.. callersFirst.Where(left.Contains)], any);
    }

    /// <summary>
    /// Whether the caller, compiled with this call inlined, is no larger and no deeper than compiled as it is. Where the callee is called from nowhere else in
    /// any program (<paramref name="once"/>), its own instructions are no longer in the program and count for the caller as it is.
    /// </summary>
    private static bool Pays(IrFunction caller, IrInst call, bool once, Dictionary<IrFunction, (int Slots, int Frame)> measured)
    {
        var callee = (IrFunction)call.Aux!;
        var (trial, values) = Clone(caller);
        Inline(trial, values[call]);
        Finish(trial);

        if (Measure(trial) is not { } after || Measured(caller, measured) is not { } before || Measured(callee, measured) is not { } body)
            return false;
        if (after.Slots > before.Slots + (once ? body.Slots : 0))
            return false;

        // The deepest chain of calls, in the frames the backend gives: the caller's own and the deepest below any call it makes.
        int? Below(IrFunction function) =>
            function.Instructions.Where(i => i.Op is Op.Call or Op.FuncAddr).Select(i => (IrFunction)i.Aux!).Distinct()
                .Select(f => Measured(f, measured) is { } own && Below(f) is { } below ? own.Frame + below : (int?)null)
                .Aggregate((int?)0, (most, chain) => most is null || chain is null ? null : Math.Max(most.Value, chain.Value));

        return Below(caller) is { } was && Below(trial) is { } now && after.Frame + now <= before.Frame + was;
    }

    private static (int Slots, int Frame)? Measured(IrFunction function, Dictionary<IrFunction, (int Slots, int Frame)> measured)
    {
        if (measured.TryGetValue(function, out var known))
            return known;
        if (Measure(Clone(function).Copy) is not { } size)
            return null;
        return measured[function] = size;
    }

    /// <summary>The instructions and the stack a function compiles to, once the passes that work on one function have been over it. It is changed by this.</summary>
    internal static (int Slots, int Frame)? Measure(IrFunction function, PacketWrites? packets = null)
    {
        DeadStores.Run(function);
        Simplify.Run(function);
        if (packets is not null && CommonValues.Run(function, packets))
        {
            DeadStores.Run(function);
            Simplify.Run(function);
        }

        if (Branches.Fold(function))
            Simplify.Run(function);
        StackAccounting.Frame(function);
        return BackendCompiler.Compile(function, new DiagnosticBag()) is { } compiled ? (compiled.Instructions.Length, compiled.FrameBytes) : null;
    }

    /// <summary>A copy of a function to try something on, with what each of its instructions is in the copy.</summary>
    internal static (IrFunction Copy, Dictionary<IrInst, IrInst> Values) Clone(IrFunction function)
    {
        var copy = new IrFunction(function.Name, function.Method)
        {
            Program = function.Program, Optimize = function.Optimize, FirstParameterRegister = function.FirstParameterRegister, NodeOffset = function.NodeOffset,
            IsCallback = function.IsCallback, ReturnShape = function.ReturnShape, ReadsReturnSlot = function.ReadsReturnSlot,
        };
        copy.ParamShapes.AddRange(function.ParamShapes);
        var (blocks, values) = CopyBody(function, copy, null, 0);
        copy.Blocks = [.. function.Blocks.Select(b => blocks[b])];
        foreach (var (original, block) in blocks)
            block.Name = original.Name;
        return (copy, values);
    }

    /// <summary>
    /// Copies a function's blocks, instructions and locals for another function to have. With <paramref name="arguments"/>, a parameter is the argument in
    /// its place and is not copied.
    /// </summary>
    private static (Dictionary<IrBlock, IrBlock> Blocks, Dictionary<IrInst, IrInst> Values) CopyBody(IrFunction source, IrFunction into, IReadOnlyList<IrInst>? arguments, int firstBlock)
    {
        var slots = new Dictionary<IrSlot, IrSlot>();
        foreach (var slot in source.Slots)
        {
            slots[slot] = new IrSlot(into.Slots.Count, arguments is null ? slot.Name : $"{source.Name}.{slot.Name}", slot.Size, slot.Align, slot.Type);
            into.Slots.Add(slots[slot]);
        }

        var blocks = source.Blocks.ToDictionary(b => b, _ => new IrBlock(firstBlock++));
        var values = new Dictionary<IrInst, IrInst>();
        foreach (var inst in source.Instructions)
        {
            if (inst.Op == Op.Param && arguments is not null)
            {
                values[inst] = arguments[(int)inst.Imm];
                continue;
            }

            var copy = new IrInst(inst.Op, inst.Shape)
            {
                Imm = inst.Imm, Sub = inst.Sub, Aux = inst.Aux, Loc = inst.Loc, Kind = inst.Kind, DeadOnFailure = inst.DeadOnFailure, Buffers = inst.Buffers,
                TakesNull = inst.TakesNull, Block = blocks[inst.Block], Id = inst.Id,
            };
            values[inst] = copy;
            copy.Block.Insts.Add(copy);
        }

        IrInst Mapped(IrInst value) => values.GetValueOrDefault(value, value);
        foreach (var inst in source.Instructions.Where(i => !(i.Op == Op.Param && arguments is not null)))
        {
            var copy = values[inst];
            copy.Operands.AddRange(inst.Operands.Select(Mapped));
            copy.Targets.AddRange(inst.Targets.Select(t => blocks[t]));
            copy.Reuses = inst.Reuses is { } reused ? Mapped(reused) : null;
            copy.Aux = inst.Aux switch
            {
                IrSlot slot => slots[slot],
                PacketCover cover => cover with { Check = Mapped(cover.Check) },
                _ => inst.Aux,
            };
        }

        foreach (var (original, copy) in blocks)
            copy.Preds.AddRange(original.Preds.Select(p => blocks[p]));
        return (blocks, values);
    }
    /// <summary>
    /// About how many machine instructions a function's body is: one for most instructions, none for what is an immediate, an address or a name for
    /// another value, two for a branch (the jump taken and the jump past), and a move for each value a phi takes.
    /// </summary>
    private static int Weight(IrFunction function) => function.Instructions.Sum(i => i.Op switch
    {
        Op.Const or Op.Undef or Op.Param or Op.StackAddr or Op.GlobalAddr or Op.KsymAddr or Op.MapRef or Op.Refine or Op.InnerMap or Op.MapValueRef or Op.Jump or Op.Return
            or Op.Compare => 0,
        Op.Phi => i.Operands.Count,
        Op.Branch or Op.Switch => 2,
        _ => 1,
    });
    private static void Inline(IrFunction caller, IrInst call)
    {
        var callee = (IrFunction)call.Aux!;
        var block = call.Block;
        var nextBlock = caller.Blocks.Max(b => b.Id) + 1;

        // The block is cut at the call: what came after it is a block of its own, which the body's returns jump to.
        var after = new IrBlock(nextBlock++);
        var at = block.Insts.IndexOf(call);
        foreach (var inst in block.Insts.Skip(at + 1))
        {
            inst.Block = after;
            after.Insts.Add(inst);
        }

        block.Insts.RemoveRange(at, block.Insts.Count - at);
        foreach (var successor in after.Successors.Distinct())
            for (var i = 0; i < successor.Preds.Count; i++)
                if (successor.Preds[i] == block)
                    successor.Preds[i] = after;

        var firstOfItsLocals = caller.Slots.Count;
        var (blocks, values) = CopyBody(callee, caller, call.Operands, nextBlock);
        var returns = new List<(IrBlock From, IrInst? Value)>();
        foreach (var copy in blocks.Values.SelectMany(c => c.Insts).Where(i => i.Op == Op.Return))
        {
            returns.Add((copy.Block, copy.Operands.Count > 0 ? copy.Operands[0] : null));
            copy.Op = Op.Jump;
            copy.Shape = IrShape.Void;
            copy.Operands.Clear();
            copy.Targets.Add(after);
        }
        // A local the callee reads before writing all of it starts at zero, each time the body runs.
        var entry = blocks[callee.Blocks[0]];
        var index = 0;
        foreach (var slot in SlotInitialization.SlotsNeedingZero(callee))
        {
            var address = new IrInst(Op.StackAddr, IrShape.Ptr) { Aux = caller.Slots[firstOfItsLocals + callee.Slots.IndexOf(slot)], Kind = PtrKind.Stack, Loc = call.Loc, Block = entry };
            var zero = new IrInst(Op.MemZero, IrShape.Void) { Imm = slot.Size, Loc = call.Loc, Block = entry };
            zero.Operands.Add(address);
            entry.Insts.InsertRange(index, [address, zero]);
            index += 2;
        }

        var enter = new IrInst(Op.Jump, IrShape.Void) { Loc = call.Loc, Block = block };
        enter.Targets.Add(entry);
        block.Insts.Add(enter);
        entry.Preds.Add(block);

        // What the call gave is what the return that was taken gave.
        IrInst? result = null;
        after.Preds.AddRange(returns.Select(r => r.From));
        if (call.Shape != IrShape.Void && returns.Count == 1)
        {
            result = returns[0].Value;
        }
        else if (call.Shape != IrShape.Void && returns.Count > 1)
        {
            result = new IrInst(Op.Phi, call.Shape) { Kind = call.Kind, Loc = call.Loc, Block = after };
            result.Operands.AddRange(returns.Select(r => r.Value!));
            after.Insts.Insert(0, result);
        }

        caller.Blocks.AddRange(blocks.Values);
        caller.Blocks.Add(after);
        if (result is null)
            return;
        foreach (var inst in caller.Instructions)
        {
            for (var i = 0; i < inst.Operands.Count; i++)
                if (inst.Operands[i] == call)
                    inst.Operands[i] = result;
            if (inst.Reuses == call)
                inst.Reuses = result;
            if (inst.Aux is PacketCover cover && cover.Check == call)
                inst.Aux = cover with { Check = result };
        }
    }

    /// <summary>Orders the blocks again, drops what cannot be reached (what followed a call that never returns), and names and numbers everything afresh.</summary>
    internal static void Finish(IrFunction function)
    {
        var reachable = new HashSet<IrBlock> { function.Blocks[0] };
        var postorder = new List<IrBlock>();
        var stack = new Stack<(IrBlock Block, int Next)>();
        stack.Push((function.Blocks[0], 0));
        while (stack.Count > 0)
        {
            var (block, next) = stack.Pop();
            var successors = block.Terminator?.Targets ?? [];
            if (next < successors.Count)
            {
                stack.Push((block, next + 1));
                if (reachable.Add(successors[next]))
                    stack.Push((successors[next], 0));
            }
            else
            {
                postorder.Add(block);
            }
        }

        postorder.Reverse();
        foreach (var block in postorder)
        {
            for (var i = block.Preds.Count - 1; i >= 0; i--)
            {
                if (reachable.Contains(block.Preds[i]))
                    continue;
                block.Preds.RemoveAt(i);
                foreach (var phi in block.Insts.Where(p => p.Op == Op.Phi))
                    phi.Operands.RemoveAt(i);
            }
        }

        function.Blocks = postorder;
        for (var i = 0; i < postorder.Count; i++)
            postorder[i].Name = "b" + i;

        // A pointer the callee was handed was of any kind there; here it is the kind of what was handed. What is made from it follows.
        bool changed;
        do
        {
            changed = false;
            foreach (var inst in function.Instructions.Where(i => i.Shape == IrShape.Ptr && i.Kind == PtrKind.Mixed))
            {
                var from = inst.Op switch
                {
                    Op.Binary => inst.Operands.Where(o => o.Shape == IrShape.Ptr).ToList(),
                    Op.Phi => inst.Operands.ToList(),
                    _ => [],
                };
                if (from.Count == 0 || (inst.Op == Op.Binary && from.Count != 1))
                    continue;
                var kind = from[0].Kind;
                if (kind is PtrKind.Mixed or PtrKind.None || from.Any(o => o.Kind != kind))
                    continue;
                inst.Kind = kind;
                changed = true;
            }
        }
        while (changed);

        var id = 0;
        foreach (var inst in function.Instructions)
            inst.Id = id++;
        if (IrVerifier.Verify(function) is { Count: > 0 } problems)
            throw new InvalidOperationException($"internal compiler error: inlining left '{function.Name}' malformed:\n  " + string.Join("\n  ", problems) + "\n" + IrPrinter.Print(function));
    }
}
