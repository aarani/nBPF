using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// Removes the writes to a local that nothing reads afterwards.
/// <para>A local is read by the loads of it, and by whatever its address was handed to: a helper, a map, a store of the address, arithmetic the compiler does
/// not follow. So a local is live at a point where, going forward, a load of it or such a use of its address is still to come before all of it is
/// overwritten; and once its address has been handed on, on some path to the point, it is taken to be live from there on, since what holds the address may
/// read it at any time. A store or a zeroing where the local is not live is removed. A <c>TryRead</c> is marked when its local is not live on the path
/// where the read failed (<see cref="IrInst.DeadOnFailure"/>), which is where the backend would zero it: most programs return there. A local left with
/// no use at all is dropped, and takes no stack.</para>
/// </summary>
internal static class DeadStores
{
    internal static void Run(IrFunction function)
    {
        if (function.Slots.Count == 0)
            return;

        // Forward: the locals whose address may have been handed on before each block starts.
        var escapedIn = function.Blocks.ToDictionary(b => b, _ => new HashSet<IrSlot>());
        bool changed;
        do
        {
            changed = false;
            foreach (var block in function.Blocks)
            {
                var escaped = new HashSet<IrSlot>(escapedIn[block]);
                foreach (var inst in block.Insts)
                    escaped.UnionWith(Escapes(inst));
                foreach (var successor in block.Successors)
                {
                    var before = escapedIn[successor].Count;
                    escapedIn[successor].UnionWith(escaped);
                    changed |= escapedIn[successor].Count != before;
                }
            }
        }
        while (changed);

        // Backward: the locals live where each block starts, to a fixed point.
        var liveIn = function.Blocks.ToDictionary(b => b, _ => new HashSet<IrSlot>());
        do
        {
            changed = false;
            foreach (var block in Enumerable.Reverse(function.Blocks))
            {
                var live = Walk(block, liveIn, null);
                if (live.Count != liveIn[block].Count)
                {
                    liveIn[block] = live;
                    changed = true;
                }
            }
        }
        while (changed);

        var dead = new HashSet<IrInst>();
        foreach (var block in function.Blocks)
        {
            // Which locals have escaped by the time each write of the block runs.
            var escapedAt = new Dictionary<IrInst, bool>();
            var escaped = new HashSet<IrSlot>(escapedIn[block]);
            foreach (var inst in block.Insts)
            {
                if (Written(inst) is var (slot, _))
                    escapedAt[inst] = escaped.Contains(slot);
                escaped.UnionWith(Escapes(inst));
            }

            Walk(block, liveIn, (inst, slot, live) =>
            {
                if (escapedAt[inst])
                    return; // something holds its address and may read it
                if (inst.Op == Op.PacketTryRead)
                {
                    // Where the read failed: the branch's other side when the branch is on this read, and otherwise wherever control goes next.
                    var failed = block.Terminator is { Op: Op.Branch } branch && branch.Operands[0] == inst && block.Insts[^2] == inst && branch.Targets[0] != branch.Targets[1]
                        ? liveIn[branch.Targets[1]]
                        : live;
                    inst.DeadOnFailure = !failed.Contains(slot);
                }
                else if (!live.Contains(slot))
                {
                    dead.Add(inst);
                }
            });
        }

        if (dead.Count > 0)
        {
            foreach (var block in function.Blocks)
                block.Insts.RemoveAll(dead.Contains);
        }

        // The addresses nothing uses any more, and then the locals nothing refers to.
        bool removed;
        do
        {
            var used = new HashSet<IrInst>(function.Instructions.SelectMany(i => i.Operands));
            removed = false;
            foreach (var block in function.Blocks)
                removed |= block.Insts.RemoveAll(i => !used.Contains(i) && SlotAddress.Of(i) is not null) > 0;
        }
        while (removed);

        var referenced = new HashSet<IrSlot>(function.Instructions.Where(i => i.Op == Op.StackAddr).Select(i => (IrSlot)i.Aux!));
        function.Slots.RemoveAll(s => !referenced.Contains(s));
    }

    /// <summary>The local a store, a zeroing or a <c>TryRead</c> writes, with the offset its address is at, when the address is one that is followed.</summary>
    private static (IrSlot Slot, long Offset)? Written(IrInst inst) => inst.Op switch
    {
        Op.Store or Op.MemZero when inst.Aux is null => SlotAddress.Of(inst.Operands[0]),
        Op.PacketTryRead => SlotAddress.Of(inst.Operands[2]),
        _ => null,
    };

    /// <summary>The locals whose address an instruction hands on: every use of an address that is not a load from it, a write to it, or a step to a field's.</summary>
    internal static IEnumerable<IrSlot> Escapes(IrInst inst)
    {
        for (var i = 0; i < inst.Operands.Count; i++)
        {
            if (SlotAddress.Of(inst.Operands[i]) is not var (slot, _))
                continue;
            var followed = inst.Op switch
            {
                Op.Load or Op.Store or Op.MemZero => i == 0 && inst.Aux is null,
                Op.PacketTryRead => i == 2,
                Op.Binary => i == 0 && SlotAddress.IsStep(inst),
                _ => false,
            };
            if (!followed)
                yield return slot;
        }
    }

    /// <summary>
    /// Walks a block backward and returns what is live at its start. <paramref name="write"/> is given each store, zeroing and <c>TryRead</c> of a local,
    /// with what is live after it.
    /// </summary>
    private static HashSet<IrSlot> Walk(IrBlock block, Dictionary<IrBlock, HashSet<IrSlot>> liveIn, Action<IrInst, IrSlot, HashSet<IrSlot>>? write)
    {
        var live = new HashSet<IrSlot>();
        foreach (var successor in block.Successors)
            live.UnionWith(liveIn[successor]);

        for (var i = block.Insts.Count - 1; i >= 0; i--)
        {
            var inst = block.Insts[i];
            if (Written(inst) is var (slot, offset))
            {
                write?.Invoke(inst, slot, live);
                // A write of the whole local ends what was live of it; a write of part of it leaves the rest as it was.
                var size = inst.Op == Op.Store ? SlotAddress.SizeOf(inst.MemType) : inst.Imm;
                var from = offset + (inst.Op == Op.Store ? inst.Imm : 0);
                if (from <= 0 && from + size >= slot.Size)
                    live.Remove(slot);
            }

            // What the instruction reads: a load, and any handing on of an address (the value a store stores may be one).
            if (inst.Op == Op.Load && inst.Aux is null && SlotAddress.Of(inst.Operands[0]) is var (read, _))
                live.Add(read);
            live.UnionWith(Escapes(inst));
        }

        return live;
    }
}

/// <summary>The address of a local, followed through the constant steps a field's address is made with.</summary>
internal static class SlotAddress
{
    /// <summary>The slot and offset an address is, or null.</summary>
    internal static (IrSlot Slot, long Offset)? Of(IrInst pointer) => pointer.Op switch
    {
        Op.StackAddr => ((IrSlot)pointer.Aux!, pointer.Imm),
        Op.Binary when IsStep(pointer) => Of(pointer.Operands[0]) is { } inner ? (inner.Slot, inner.Offset + pointer.Operands[1].Imm) : null,
        _ => null,
    };

    /// <summary>A pointer moved forward by a constant.</summary>
    internal static bool IsStep(IrInst inst) =>
        inst is { Op: Op.Binary, Shape: IrShape.Ptr, BinOp: BinOp.Add } && inst.Operands[0].Shape == IrShape.Ptr && inst.Operands[1].Op == Op.Const;

    internal static int SizeOf(MemType type) => type switch
    {
        MemType.U8 or MemType.S8 => 1,
        MemType.U16 or MemType.S16 => 2,
        MemType.U32 or MemType.S32 => 4,
        _ => 8,
    };
}
