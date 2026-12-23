using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Backend;

/// <summary>
/// Finds the stack slots something may read before anything has written all of them. The verifier
/// rejects reading uninitialized stack, and C# says a local starts at zero, so those slots are zeroed at
/// entry. A slot that is fully written first (a struct filled by a packet read) costs nothing.
/// </summary>
internal static class SlotInitialization
{
    internal static HashSet<IrSlot> SlotsNeedingZero(IrFunction function)
    {
        var slots = function.Slots;
        var needZero = new HashSet<IrSlot>();
        if (slots.Count == 0)
            return needZero;

        var index = slots.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => p.i);
        var exit = new Dictionary<IrBlock, bool[]>();
        foreach (var block in function.Blocks)
            exit[block] = Enumerable.Repeat(true, slots.Count).ToArray(); // optimistic until a path says otherwise

        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var block in function.Blocks)
            {
                var state = block.Preds.Count == 0
                    ? new bool[slots.Count]
                    : Enumerable.Range(0, slots.Count).Select(i => block.Preds.All(p => exit[p][i])).ToArray();

                Transfer(block, state, index, needZero);
                if (!state.SequenceEqual(exit[block]))
                {
                    exit[block] = state;
                    changed = true;
                }
            }
        }

        return needZero;
    }

    private static void Transfer(IrBlock block, bool[] initialized, Dictionary<IrSlot, int> index, HashSet<IrSlot> needZero)
    {
        void Read(IrInst pointer)
        {
            if (SlotOf(pointer) is { } slot && !initialized[index[slot.Slot]])
                needZero.Add(slot.Slot);
        }

        // A write that covers the whole slot, starting at its first byte, initializes it.
        void Write(IrInst pointer, long extraOffset, long size)
        {
            if (SlotOf(pointer) is { } slot && slot.Offset + extraOffset == 0 && size >= slot.Slot.Size)
                initialized[index[slot.Slot]] = true;
        }

        foreach (var inst in block.Insts)
        {
            switch (inst.Op)
            {
                case Op.Load:
                    Read(inst.Operands[0]);
                    break;
                case Op.Store:
                    Read(inst.Operands[1]); // storing a pointer to a slot lets it escape
                    Write(inst.Operands[0], inst.Imm, SizeOf(inst.MemType));
                    break;
                case Op.MemZero:
                    Write(inst.Operands[0], 0, inst.Imm);
                    break;
                case Op.PacketTryRead:
                    Write(inst.Operands[2], 0, inst.Imm);
                    break;
                case Op.Binary or Op.Refine or Op.MapValueRef or Op.InnerMap when SlotOf(inst) is not null:
                    break; // an address SlotOf can follow: judged where it is used
                default:
                    // Passed to a call, a map, an atomic, a phi, a return, or made into an address SlotOf cannot follow: any of it may be read.
                    foreach (var operand in inst.Operands)
                        Read(operand);
                    break;
            }
        }
    }

    private static int SizeOf(MemType type) => type switch
    {
        MemType.U8 or MemType.S8 => 1,
        MemType.U16 or MemType.S16 => 2,
        MemType.U32 or MemType.S32 => 4,
        _ => 8,
    };

    /// <summary>The slot and offset a pointer is made from, through constant additions, or null.</summary>
    private static (IrSlot Slot, long Offset)? SlotOf(IrInst pointer)
    {
        switch (pointer.Op)
        {
            case Op.StackAddr:
                return ((IrSlot)pointer.Aux!, pointer.Imm);
            case Op.Refine or Op.MapValueRef or Op.InnerMap:
                return SlotOf(pointer.Operands[0]);
            case Op.Binary when pointer.Shape == IrShape.Ptr && pointer.BinOp is BinOp.Add && pointer.Operands[1].Op == Op.Const:
                return SlotOf(pointer.Operands[0]) is { } inner ? (inner.Slot, inner.Offset + pointer.Operands[1].Imm) : null;
            default:
                return null;
        }
    }
}
