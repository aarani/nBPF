using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Core.Insns;
using Nbpf.Elf;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Applies resolved CO-RE relocations to instructions (docs/loader/relocations-and-co-re.md step 4). Pure like
/// <see cref="BpfLinker"/>: no syscalls, testable anywhere. Runs <em>before</em> the
/// linker, on the program sections themselves — CO-RE record offsets are
/// section-relative, and patching first means subprograms are already correct when
/// <see cref="BpfLinker"/> copies them out of <c>.text</c> (libbpf's order too).
/// </summary>
internal static class CoreRelocator
{
    /// <summary>The imm of the invalid call a poisoned instruction becomes; the verifier
    /// reports it as "invalid func unknown#195896080", but only on paths it cannot prune.</summary>
    internal const int PoisonCallImm = 0xbad2310;

    /// <summary>
    /// Resolves every CO-RE relocation in <paramref name="extInfo"/> against
    /// <paramref name="targetBtf"/> and patches the ELF program sections' instruction
    /// bytes in place (each record's <see cref="BtfCoreRelo.InsnByteOffset"/> is a byte
    /// offset into the section named by its group). <paramref name="moduleBtfs"/> gives the modules'
    /// BTF, for a type that <paramref name="targetBtf"/> has not.
    /// </summary>
    internal static void Apply(
        IElfObject elf, IBtfTypeGraph localBtf, IBtfExtInfo extInfo,
        IBtfTypeGraph targetBtf, ICoreReloResolver resolver, Func<IReadOnlyList<IBtfTypeGraph>>? moduleBtfs = null)
    {
        if (!BitConverter.IsLittleEndian)
            throw new NotSupportedException(
                "CO-RE patching assumes a little-endian host to reinterpret instruction bytes.");

        foreach (var group in extInfo.CoreRelos)
        {
            if (elf.FindSection(group.SectionName) is not { } section)
                throw new InvalidDataException(
                    $".BTF.ext carries CO-RE relocations for section '{group.SectionName}', " +
                    "which is not in the object.");

            // Patching the section's own buffer is deliberate: BpfLinker slices
            // programs and subprograms out of these arrays afterwards.
            var insns = MemoryMarshal.Cast<byte, BpfInsn>(section.Data.AsSpan());
            foreach (var relo in group.Records)
            {
                if (relo.InsnByteOffset % 8 != 0 || relo.InsnByteOffset / 8 >= (uint)insns.Length)
                    throw new InvalidDataException(
                        $"CO-RE relocation at byte offset {relo.InsnByteOffset} of " +
                        $"'{group.SectionName}' does not land on an instruction in the section.");

                Patch(insns, (int)(relo.InsnByteOffset / 8),
                    resolver.Resolve(relo, localBtf, targetBtf, moduleBtfs));
            }
        }
    }

    /// <summary>
    /// Patches the single instruction at <paramref name="index"/> with a resolved
    /// relocation, by libbpf's rules (bpf_core_patch_insn). The patched field follows from
    /// the instruction class: the 16-bit offset of a memory access (LDX/ST/STX), the imm
    /// of an ALU/ALU64 op with an immediate operand, or the 64-bit imm spread across a
    /// two-slot ld_imm64. A poisoned result replaces the instruction (both slots of an
    /// ld_imm64) with the invalid call, and so does an ALU value that the 32-bit imm
    /// cannot carry. A memory access whose field has another size on the target also gets
    /// that width, or is poisoned where that would change the value
    /// (<see cref="CoreReloResult.PoisonAccess"/>). Any other instruction, an ld_imm64 of
    /// another shape than the compiler emits, an offset that does not fit its field, or a
    /// validated mismatch against <see cref="CoreReloResult.OldValue"/> is an
    /// <see cref="InvalidDataException"/>.
    /// </summary>
    internal static void Patch(Span<BpfInsn> insns, int index, in CoreReloResult result)
    {
        if (index < 0 || index >= insns.Length)
            throw new ArgumentOutOfRangeException(nameof(index), index, "Instruction index out of range");

        var insn = insns[index];
        var opCode = insn.OpCode;

        switch (opCode & Asm.ClassMask)
        {
            case Asm.BPF_LDX:
            case Asm.BPF_ST:
            case Asm.BPF_STX:
                if (result.Poison)
                {
                    PoisonInstruction(insns, index);
                    break;
                }

                if (result.Validate && insn.Offset != unchecked((short)result.OldValue))
                    throw new InvalidDataException($"Expected baked-in offset {result.OldValue} at index {index}, but the instruction carries {insn.Offset}");

                // The offset field is a *signed* 16-bit — anything past short.MaxValue
                // would come back negative.
                if (result.NewValue > (ulong)short.MaxValue)
                    throw new InvalidDataException($"Relocated offset {result.NewValue} does not fit in a signed 16-bit offset");

                if (result.PoisonAccess)
                {
                    PoisonInstruction(insns, index);
                    break;
                }

                if (result.OldSize != result.NewSize)
                    insn = WithAccessSize(insn, index, result.OldSize, result.NewSize);

                insns[index] = insn.WithOffset((short)result.NewValue);
                break;
            case Asm.BPF_ALU or Asm.BPF_ALU64 when (opCode & Asm.BPF_X) == 0: // an immediate operand, not a register
                if (result.Poison)
                {
                    PoisonInstruction(insns, index);
                    break;
                }

                if (result.Validate && insn.Imm != unchecked((int)result.OldValue))
                    throw new InvalidDataException($"Expected baked-in immediate {result.OldValue} at index {index}, but the instruction carries {insn.Imm}");

                // ALU zero-extends its imm and ALU64 sign-extends it. A value it cannot carry fails only the paths that reach this instruction.
                var fits = (opCode & Asm.ClassMask) == Asm.BPF_ALU
                    ? result.NewValue <= uint.MaxValue
                    : unchecked((long)result.NewValue) is >= int.MinValue and <= int.MaxValue;
                if (!fits)
                {
                    PoisonInstruction(insns, index);
                    break;
                }

                insns[index] = insn.WithImm(unchecked((int)result.NewValue));
                break;
            case Asm.BPF_LD when opCode == Asm.LdImm64OpCode:
                // Checked before anything is written: the second slot of a malformed pair is another instruction.
                if (index + 1 >= insns.Length)
                    throw new InvalidDataException($"Instruction at index {index} is a two-slot ld_imm64, but the next slot is missing");

                var nextSlot = insns[index + 1];
                if (insn.Src != Reg.R0 || insn.Offset != 0 || nextSlot.OpCode != 0 || nextSlot.Regs != 0 || nextSlot.Offset != 0)
                    throw new InvalidDataException($"The ld_imm64 at index {index} is not of the form a CO-RE relocation patches: a plain immediate in two slots.");

                if (result.Poison)
                {
                    PoisonInstruction(insns, index);
                    break;
                }

                var currentValue = (uint)insn.Imm | ((ulong)(uint)nextSlot.Imm << 32);

                if (result.Validate && currentValue != result.OldValue)
                    throw new InvalidDataException($"Expected baked-in value {result.OldValue} at index {index}, but the ld_imm64 carries {currentValue}");

                insns[index] = insn.WithImm(unchecked((int)result.NewValue));
                insns[index + 1] = nextSlot.WithImm(unchecked((int)(result.NewValue >> 32)));
                break;
            default:
                throw new InvalidDataException($"Instruction at index {index} is not a relocatable class (LDX/ST/STX/ALU/ALU64/LD_IMM64): {opCode:X2}");
        }
    }

    /// <summary>Replaces an instruction with the invalid call. The verifier checks every
    /// opcode, reachable or not, so the second slot of an ld_imm64 must become one too.</summary>
    private static void PoisonInstruction(Span<BpfInsn> insns, int index)
    {
        if (insns[index].OpCode == Asm.LdImm64OpCode)
        {
            if (index + 1 >= insns.Length)
                throw new InvalidDataException($"Instruction at index {index} is a two-slot ld_imm64, but the next slot is missing");

            insns[index + 1] = Asm.CallHelper(PoisonCallImm);
        }

        insns[index] = Asm.CallHelper(PoisonCallImm);
    }

    private static BpfInsn WithAccessSize(in BpfInsn insn, int index, int oldSize, int newSize)
    {
        int carried = (insn.OpCode & Asm.SizeMask) switch { Asm.BPF_B => 1, Asm.BPF_H => 2, Asm.BPF_W => 4, _ => 8 };
        if (carried != oldSize)
            throw new InvalidDataException($"Expected a {oldSize}-byte access at index {index}, but the instruction moves {carried} bytes");

        byte size = newSize switch
        {
            1 => Asm.BPF_B,
            2 => Asm.BPF_H,
            4 => Asm.BPF_W,
            8 => Asm.BPF_DW,
            _ => throw new InvalidDataException($"The field accessed at index {index} is {newSize} bytes on the target, which no load or store can move"),
        };
        return new BpfInsn((byte)(insn.OpCode & ~Asm.SizeMask | size), insn.Dst, insn.Src, insn.Offset, insn.Imm);
    }
}
