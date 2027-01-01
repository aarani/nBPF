using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// What a loop computes the same in every round is computed once, before it. A value is the same in every round when what it is made from is: a
/// computation on values from outside the loop, the packet's ends where nothing in the loop can move the packet, a field read through a pointer from
/// outside where nothing in the loop can write it.
/// <list type="bullet">
/// <item><b>Where to.</b> The end of the one block that leads into the loop from outside, when it does nothing else than lead there. A loop entered any
/// other way is left alone.</item>
/// <item><b>What may run early.</b> The value is then computed even when the loop would not have computed it (no round at all, or a round that left before
/// it), so only what cannot fail is moved: arithmetic, which in BPF cannot; a load through the context pointer or a map value that was checked, or from
/// a local. A load from the packet needs its check first, and the check is in the loop.</item>
/// <item><b>What the verifier knows.</b> A computation on a value that a branch in the loop compares is left where it is: after the comparison the verifier
/// knows more of that value than before the loop.</item>
/// <item><b>What it costs.</b> Nothing in instructions, but a value kept for the whole loop takes a register for the whole loop. The function is compiled
/// both ways, and the values are moved if it is then no more instructions and no more stack.</item>
/// </list>
/// </summary>
internal static class LoopInvariants
{
    /// <returns>Whether anything was moved.</returns>
    internal static bool Run(IrFunction function, PacketWrites packets)
    {
        var any = false;
        var left = new HashSet<IrBlock>();
        for (var again = true; again;)
        {
            again = false;
            var flow = new FlowFacts(function);
            // Inner loops first: what leaves an inner loop may leave the outer one next.
            foreach (var loop in flow.Loops.OrderByDescending(l => function.Blocks.IndexOf(l.Header)))
            {
                if (left.Contains(loop.Header) || Entry(loop) is null || Movable(function, loop, packets).Count == 0)
                    continue;
                if (Inliner.Measure(Inliner.Clone(function).Copy, packets) is not { } before)
                    return any;

                var (trial, _) = Inliner.Clone(function);
                var there = new FlowFacts(trial).LoopAt(trial.Blocks[function.Blocks.IndexOf(loop.Header)])!;
                Move(trial, there, packets);
                if (Inliner.Measure(trial, packets) is not { } after || after.Slots > before.Slots || after.Frame > before.Frame)
                {
                    left.Add(loop.Header);
                    continue;
                }

                Move(function, loop, packets);
                left.Add(loop.Header);
                any = again = true;
                break;
            }
        }

        return any;
    }

    /// <summary>The block that leads into the loop from outside, if there is one and it only leads there.</summary>
    private static IrBlock? Entry(FlowFacts.Loop loop)
    {
        var outside = loop.Header.Preds.Where(p => !loop.Blocks.Contains(p)).Distinct().ToList();
        return outside.Count == 1 && outside[0].Terminator is { Op: Op.Jump } ? outside[0] : null;
    }

    private static void Move(IrFunction function, FlowFacts.Loop loop, PacketWrites packets)
    {
        var entry = Entry(loop)!;
        foreach (var inst in Movable(function, loop, packets))
        {
            inst.Block.Insts.Remove(inst);
            inst.Block = entry;
            entry.Insts.Insert(entry.Insts.Count - 1, inst);
        }
    }

    /// <summary>The instructions of a loop that give the same in every round and may run before it, in an order that has each after what it is made from.</summary>
    private static List<IrInst> Movable(IrFunction function, FlowFacts.Loop loop, PacketWrites packets)
    {
        var insts = function.Blocks.Where(loop.Blocks.Contains).SelectMany(b => b.Insts).ToList();
        var calls = insts.Any(i => i.Op is Op.CallHelper or Op.Call or Op.CallKfunc or Op.MapLookup or Op.MapUpdate or Op.MapDelete or Op.RingbufReserve or Op.KernelLoad
            or Op.KernelFieldValue or Op.ArenaCast);
        // What the loop writes: through which pointers, and which locals.
        var writes = insts.Where(i => i.Op is Op.Store or Op.MemZero or Op.AtomicAdd).Select(i => i.Operands[0])
            .Concat(insts.Where(i => i.Op == Op.PacketTryRead).Select(i => i.Operands[2])).ToList();
        var writtenLocals = writes.Select(w => SlotAddress.Of(w)?.Slot).OfType<IrSlot>().ToHashSet();
        var writesElsewhere = writes.Any(w => SlotAddress.Of(w) is null);
        var escaped = function.Instructions.SelectMany(DeadStores.Escapes).ToHashSet();
        var compared = new HashSet<IrInst>();
        foreach (var block in loop.Blocks)
        {
            if (block.Terminator is not { Op: Op.Branch or Op.Switch } jump)
                continue;
            compared.Add(jump.Operands[0]);
            if (jump.Operands[0].Op == Op.Compare)
                compared.UnionWith(jump.Operands[0].Operands);
        }

        var moved = new List<IrInst>();
        var outside = new HashSet<IrInst>();
        bool Outside(IrInst value) => !loop.Blocks.Contains(value.Block) || outside.Contains(value);
        bool IsScalar(IrInst value) => value.Shape is IrShape.I32 or IrShape.I64;

        for (var again = true; again;)
        {
            again = false;
            foreach (var inst in insts)
            {
                if (outside.Contains(inst) || !inst.Operands.All(Outside))
                    continue;
                var movable = inst.Op switch
                {
                    // An address made from one that is outside.
                    Op.StackAddr => true,
                    Op.Binary when SlotAddress.IsStep(inst) => true,
                    // Not what is made of constants alone, which is a constant.
                    Op.Binary or Op.Unary or Op.Convert or Op.Bswap => inst.Aux is null && IsScalar(inst) && inst.Operands.All(IsScalar) && inst.Operands.Any(o => o.Op != Op.Const)
                        && !inst.Operands.Any(compared.Contains),
                    Op.PacketOf or Op.PacketData or Op.PacketDataEnd => !calls && inst.Reuses is null && inst.Aux is null,
                    Op.Load => inst.Aux is null && IsScalar(inst) && !calls && MayRunEarly(inst.Operands[0]),
                    _ => false,
                };
                if (!movable)
                    continue;
                outside.Add(inst);
                moved.Add(inst);
                again = true;
            }
        }

        // An address by itself is nothing to move: only with what is read through it.
        bool Wanted(IrInst inst) => inst.Op is not (Op.StackAddr or Op.Binary) || IsScalar(inst) || moved.Any(m => m != inst && m.Operands.Contains(inst) && Wanted(m));
        return [.. moved.Where(Wanted)];

        // A load that cannot fail where the loop starts, from memory the loop does not write.
        bool MayRunEarly(IrInst pointer)
        {
            if (SlotAddress.Of(pointer) is var (slot, _))
                return !writtenLocals.Contains(slot) && !(escaped.Contains(slot) && writesElsewhere);
            var root = pointer;
            while (SlotAddress.IsStep(root) || root.Op is Op.Refine or Op.MapValueRef or Op.InnerMap)
                root = root.Operands[0];
            // The context, or a map value that was checked: never the packet, whose check is in the loop, and nothing the loop may write.
            return root.Kind is PtrKind.Ctx or PtrKind.MapValue && !packets.MayPointIntoPacket(function, root) && !writesElsewhere
                && !writtenLocals.Any(escaped.Contains);
        }
    }
}
