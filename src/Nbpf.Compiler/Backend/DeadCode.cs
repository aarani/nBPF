namespace Nbpf.Compiler.Backend;

/// <summary>
/// Removes instructions that only compute a register nothing needs. The selector emits a register for
/// every constant and stack address and lets the users fold them into immediates and offsets; this is what
/// removes the ones that were all folded away.
/// </summary>
internal static class DeadCode
{
    internal static void Remove(MFunction function)
    {
        var all = function.Blocks.SelectMany(b => b.Insts).ToList();
        var reads = new List<int>();
        var writes = new List<int>();
        var effects = new Dictionary<MInst, (List<int> Reads, List<int> Writes)>();
        foreach (var inst in all)
        {
            reads = [];
            writes = [];
            inst.RegisterUse(reads, writes);
            effects[inst] = (reads, writes);
        }

        // Everything with an effect beyond its register result is needed; a register is needed when
        // something needed reads it; an instruction is needed when it writes a needed register.
        var needed = new HashSet<MInst>(all.Where(i => !IsPure(i)));
        var neededRegs = new HashSet<int>();
        foreach (var inst in needed)
            neededRegs.UnionWith(effects[inst].Reads);

        bool changed;
        do
        {
            changed = false;
            foreach (var inst in all)
            {
                if (needed.Contains(inst) || !effects[inst].Writes.Any(neededRegs.Contains))
                    continue;

                needed.Add(inst);
                neededRegs.UnionWith(effects[inst].Reads);
                changed = true;
            }
        }
        while (changed);

        foreach (var block in function.Blocks)
            block.Insts.RemoveAll(i => !needed.Contains(i));
    }

    /// <summary>An instruction whose only effect is the register it writes, and which writes a virtual one.</summary>
    private static bool IsPure(MInst inst)
    {
        if (inst.Kind != MKind.Insn || !MFunction.IsVirtual(inst.Dst))
            return false;
        // An arena's address loaded for nothing else is what makes the program refer to the arena.
        if (inst.RelocTarget is Frontend.MapInfo { Kind: Frontend.MapKind.Arena })
            return false;

        return Isa.Class(inst.Opcode) is Isa.ALU or Isa.ALU64 or Isa.LDX || inst.Opcode == Isa.LdImm64;
    }
}
