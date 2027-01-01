namespace Nbpf.Compiler.Backend;

/// <summary>
/// Removes the reload of a spilled value into a register that holds it already. A spilled value is written to its slot where it is computed and read back
/// before each use, each time through a scratch register; when the use follows the computation, or another use, with nothing in between that changed the
/// register, the value is still there: <c>*(u64 *)(r10 - 16) = r0; r0 = *(u64 *)(r10 - 16)</c> is the store alone.
/// <para>With the reloads gone, a store may be for nothing too: one to a slot that no load reads afterwards, on any path, before it is stored to again.
/// Those are removed, going backward over the function from where each slot is read.</para>
/// <para>Only the spill area is looked at, which nothing but the allocator's own loads and stores reaches, and only inside a block: what a register holds
/// where two paths meet is not followed.</para>
/// </summary>
internal static class SpillReloads
{
    /// <param name="fixedFrameBytes">The frame above the spills: a slot further from R10 than this is a spill.</param>
    /// <returns>The bytes of spill area that are still used: the slots at its far end that nothing reads or writes any more are given back.</returns>
    internal static int Run(MFunction function, int fixedFrameBytes)
    {
        const byte loadWide = Isa.LDX | Isa.MEM | Isa.DW, storeWide = Isa.STX | Isa.MEM | Isa.DW;
        bool Spill(MInst inst) => inst.Off < -fixedFrameBytes;

        foreach (var block in function.Blocks)
        {
            var holds = new Dictionary<int, int>(); // register -> the spill slot whose value it has
            void Forget(int register) => holds.Remove(register);

            for (var i = 0; i < block.Insts.Count; i++)
            {
                var inst = block.Insts[i];
                if (inst.Kind != MKind.Insn)
                {
                    holds.Clear(); // a label: control may arrive here from a jump
                    continue;
                }

                if (inst.Opcode == storeWide && inst.Dst == MFunction.Reg10 && Spill(inst))
                {
                    foreach (var other in holds.Where(h => h.Value == inst.Off).Select(h => h.Key).ToList())
                        Forget(other);
                    holds[inst.Src] = inst.Off;
                    continue;
                }

                if (inst.Opcode == loadWide && inst.Src == MFunction.Reg10 && Spill(inst))
                {
                    if (holds.TryGetValue(inst.Dst, out var slot) && slot == inst.Off)
                        block.Insts.RemoveAt(i--);
                    else
                        holds[inst.Dst] = inst.Off;
                    continue;
                }

                if ((inst.Opcode & 0xF7) == (Isa.JMP | Isa.CALL))
                {
                    for (var register = 0; register <= 5; register++)
                        Forget(register);
                    continue;
                }

                // Whatever else writes a register.
                var cls = Isa.Class(inst.Opcode);
                if (cls is Isa.ALU or Isa.ALU64 or Isa.LDX or Isa.LD)
                    Forget(inst.Dst);
                else if (cls == Isa.STX && (inst.Opcode & 0xE0) == Isa.ATOMIC && (inst.Imm & Isa.AtomicFetch) != 0)
                    Forget(inst.Src);
            }

        }

        RemoveDeadStores(function, Spill);

        var deepest = function.Blocks.SelectMany(b => b.Insts)
            .Where(i => i.Kind == MKind.Insn && Spill(i) && ((i.Opcode == loadWide && i.Src == MFunction.Reg10) || (i.Opcode == storeWide && i.Dst == MFunction.Reg10)))
            .Select(i => -i.Off).DefaultIfEmpty(fixedFrameBytes).Max();
        return deepest - fixedFrameBytes;
    }

    /// <summary>Removes the stores to spill slots that nothing reads: the slots live at the start of each block, to a fixed point, then one pass backward.</summary>
    private static void RemoveDeadStores(MFunction function, Func<MInst, bool> spill)
    {
        const byte loadWide = Isa.LDX | Isa.MEM | Isa.DW, storeWide = Isa.STX | Isa.MEM | Isa.DW;
        var liveIn = function.Blocks.ToDictionary(b => b, _ => new HashSet<int>());

        HashSet<int> Walk(MBlock block, List<MInst>? dead)
        {
            var live = new HashSet<int>();
            var atLabel = new Dictionary<int, HashSet<int>>();
            for (var i = block.Insts.Count - 1; i >= 0; i--)
            {
                var inst = block.Insts[i];
                if (inst.Kind == MKind.Label)
                {
                    atLabel[inst.LabelId] = [.. live];
                    continue;
                }

                if (inst.Opcode == (Isa.JMP | Isa.EXIT))
                {
                    live.Clear();
                }
                else if (inst.IsJump)
                {
                    var there = inst.Target is not null ? liveIn[inst.Target] : atLabel[inst.LabelId];
                    if (inst.IsUnconditionalJump)
                        live = [.. there];
                    else
                        live.UnionWith(there);
                }
                else if (inst.Opcode == loadWide && inst.Src == MFunction.Reg10 && spill(inst))
                {
                    live.Add(inst.Off);
                }
                else if (inst.Opcode == storeWide && inst.Dst == MFunction.Reg10 && spill(inst))
                {
                    if (!live.Remove(inst.Off))
                        dead?.Add(inst);
                }
            }

            return live;
        }

        bool changed;
        do
        {
            changed = false;
            foreach (var block in Enumerable.Reverse(function.Blocks))
            {
                var live = Walk(block, null);
                if (live.Count != liveIn[block].Count)
                {
                    liveIn[block] = live;
                    changed = true;
                }
            }
        }
        while (changed);

        var dead = new List<MInst>();
        foreach (var block in function.Blocks)
            Walk(block, dead);
        if (dead.Count == 0)
            return;
        var gone = new HashSet<MInst>(dead);
        foreach (var block in function.Blocks)
            block.Insts.RemoveAll(gone.Contains);
    }
}
