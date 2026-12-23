using Nbpf.Core.Insns;

namespace Nbpf.Compiler.Backend;

/// <summary>
/// The last step: tidy the jumps, number the instruction slots, turn block and label targets into
/// relative offsets, and encode. Everything is on physical registers by now.
/// </summary>
internal static class Emitter
{
    internal static CompiledFunction? Emit(MFunction m, int spillBytes, DiagnosticBag diagnostics)
    {
        Tidy(m);

        // Slot numbers: an LD_IMM64 is two slots, a label none.
        var blockStart = new Dictionary<MBlock, int>();
        var labelAt = new Dictionary<int, int>();
        var slot = 0;
        foreach (var block in m.Blocks)
        {
            blockStart[block] = slot;
            foreach (var inst in block.Insts)
            {
                if (inst.Kind == MKind.Label)
                    labelAt[inst.LabelId] = slot;
                else
                    slot += inst.Opcode == Isa.LdImm64 ? 2 : 1;
            }
        }

        var instructions = new BpfInsn[slot];
        var lines = new SourceLocation?[slot];
        var relocations = new List<Relocation>();
        slot = 0;
        foreach (var block in m.Blocks)
        {
            foreach (var inst in block.Insts.Where(i => i.Kind == MKind.Insn))
            {
                var offset = inst.Off;
                if (inst.IsJump)
                {
                    var target = inst.Target is not null ? blockStart[inst.Target] : labelAt[inst.LabelId];
                    offset = target - (slot + 1);
                    if (offset is < short.MinValue or > short.MaxValue)
                    {
                        diagnostics.Error(DiagnosticCodes.BackendLimit, $"'{m.Source.Name}' is too long: a jump spans {offset} instructions, and BPF jump offsets are 16 bits.", inst.Loc);
                        return null;
                    }
                }
                else if (offset < short.MinValue)
                {
                    // Selection rebases every other address, so only a spill slot is this far below its base.
                    diagnostics.Error(DiagnosticCodes.StackLimit, $"'{m.Source.Name}' needs more than 32 KiB of stack for register spills, over BPF's {BackendCompiler.StackLimit}-byte limit.", inst.Loc);
                    return null;
                }

                if (inst.Opcode == Isa.LdImm64)
                {
                    var (src, low) = inst.RelocKind switch
                    {
                        RelocKind.MapFd => (Isa.PseudoMapFd, 0),
                        RelocKind.GlobalData => (Isa.PseudoMapValue, 0),
                        RelocKind.Function => (Isa.PseudoFunc, 0),
                        _ => ((byte)0, (int)inst.Imm64),
                    };
                    if (inst.RelocKind is { } kind)
                        relocations.Add(new Relocation(slot, kind, inst.RelocTarget!));
                    instructions[slot] = new BpfInsn(inst.Opcode, (Reg)inst.Dst, (Reg)src, 0, low);
                    instructions[slot + 1] = new BpfInsn(0, 0, 0, 0, inst.RelocKind is null ? (int)(inst.Imm64 >> 32) : 0);
                    lines[slot] = lines[slot + 1] = inst.Loc;
                    slot += 2;
                    continue;
                }

                if (inst.RelocKind is { } coreOrCall && (coreOrCall is RelocKind.Call or RelocKind.Kfunc || coreOrCall.IsCore()))
                    relocations.Add(new Relocation(slot, inst.RelocKind.Value, inst.RelocTarget!));

                var srcReg = inst.Src == MFunction.NoReg ? (byte)0 : (byte)inst.Src;
                instructions[slot] = new BpfInsn(inst.Opcode, inst.Dst == MFunction.NoReg ? Reg.R0 : (Reg)inst.Dst, (Reg)srcReg, checked((short)offset), inst.Imm);
                lines[slot] = inst.Loc;
                slot++;
            }
        }

        var frame = m.FixedFrameBytes + spillBytes;
        return new CompiledFunction(m.Source, instructions, relocations, lines, frame, spillBytes);
    }

    /// <summary>Drops moves of a register onto itself and jumps to the very next block, and flips a branch that jumps over one.</summary>
    private static void Tidy(MFunction m)
    {
        foreach (var block in m.Blocks)
            block.Insts.RemoveAll(i => i.Kind == MKind.Insn && i.Opcode == Isa.Alu64(Isa.MOV, Isa.X) && i.Off == 0 && i.Dst == i.Src); // a mov with an offset is a cast

        for (var b = 0; b < m.Blocks.Count; b++)
        {
            var insts = m.Blocks[b].Insts;
            var next = b + 1 < m.Blocks.Count ? m.Blocks[b + 1] : null;
            if (insts.Count == 0 || next is null)
                continue;

            if (insts[^1] is { IsUnconditionalJump: true, Target: { } target } && target == next)
            {
                insts.RemoveAt(insts.Count - 1);
            }
            else if (insts.Count >= 2
                     && insts[^1] is { IsUnconditionalJump: true } fall
                     && insts[^2] is { IsJump: true, IsUnconditionalJump: false, Target: { } taken } branch
                     && taken == next
                     && Isa.Invert(branch.Opcode) is { } inverted)
            {
                // `jcc next; ja other` is `jncc other` with the next block falling through.
                branch.Opcode = inverted;
                branch.Target = fall.Target;
                insts.RemoveAt(insts.Count - 1);
            }
        }
    }
}
