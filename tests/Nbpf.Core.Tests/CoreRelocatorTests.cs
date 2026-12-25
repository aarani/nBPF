using Nbpf.Btf;
using Nbpf.Core.Insns;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The per-instruction CO-RE patch rules (libbpf's bpf_core_patch_insn): which field of
/// which instruction class a resolved value lands in, validation against the baked-in
/// value, and poisoning. Pure — no kernel needed.
/// </summary>
public class CoreRelocatorTests
{
    [Fact]
    public void Poison_replaces_the_instruction_with_an_invalid_call()
    {
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 4), Asm.Exit() };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 0, Poison: true, Validate: true));

        Assert.Equal(0x85, insns[0].OpCode);           // BPF_JMP | BPF_CALL
        Assert.Equal(195896080, insns[0].Imm);         // 0xbad2310 — "invalid func"
        Assert.Equal(Reg.R0, insns[0].Dst);
        Assert.Equal(Reg.R0, insns[0].Src);
        Assert.Equal(0, insns[0].Offset);
        Assert.Equal(Asm.Exit(), insns[1]);            // neighbors untouched
    }

    [Fact]
    public void Poison_replaces_both_slots_of_a_ld_imm64()
    {
        var insns = new[] { new BpfInsn(0x18, Reg.R1, 0, 0, 4), new BpfInsn(0, 0, 0, 0, 0), Asm.Exit() };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 0, Poison: true, Validate: true));

        var poison = Asm.CallHelper(CoreRelocator.PoisonCallImm);
        Assert.Equal([poison, poison, Asm.Exit()], insns);
    }

    [Fact]
    public void Poisoning_a_ld_imm64_missing_its_second_slot_throws()
    {
        var insns = new[] { new BpfInsn(0x18, Reg.R1, 0, 0, 4) };

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 0, Poison: true, Validate: true)));
    }

    [Theory]
    [InlineData(0x79, 0x61, 8, 4)] // LDX DW -> W
    [InlineData(0x61, 0x79, 4, 8)] // LDX W -> DW
    [InlineData(0x7a, 0x62, 8, 4)] // ST
    [InlineData(0x62, 0x7a, 4, 8)]
    [InlineData(0x7b, 0x63, 8, 4)] // STX
    [InlineData(0x63, 0x7b, 4, 8)]
    [InlineData(0x69, 0x71, 2, 1)] // LDX H -> B
    [InlineData(0x71, 0x69, 1, 2)]
    public void A_memory_access_takes_the_target_fields_size(byte before, byte after, int oldSize, int newSize)
    {
        var insns = new[] { new BpfInsn(before, Reg.R1, Reg.R2, 4, 7) };

        CoreRelocator.Patch(insns, 0,
            new CoreReloResult(4, 16, Poison: false, Validate: true) { OldSize = oldSize, NewSize = newSize });

        Assert.Equal(new BpfInsn(after, Reg.R1, Reg.R2, 16, 7), insns[0]);
    }

    [Fact]
    public void A_memory_access_that_cannot_be_resized_is_poisoned()
    {
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 4) };

        CoreRelocator.Patch(insns, 0,
            new CoreReloResult(4, 16, Poison: false, Validate: true) { OldSize = 8, NewSize = 4, PoisonAccess = true });

        Assert.Equal(Asm.CallHelper(CoreRelocator.PoisonCallImm), insns[0]);
    }

    [Theory]
    [InlineData(4, 2)] // the DW load is not the 4-byte access the field calls for
    [InlineData(8, 16)] // no load moves 16 bytes
    public void A_size_that_cannot_be_encoded_throws(int oldSize, int newSize)
    {
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 4) };

        Assert.Throws<InvalidDataException>(() => CoreRelocator.Patch(insns, 0,
            new CoreReloResult(4, 16, Poison: false, Validate: true) { OldSize = oldSize, NewSize = newSize }));
    }

    [Fact]
    public void A_memory_access_is_patched_in_its_offset()
    {
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 4), Asm.Exit() };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 16, Poison: false, Validate: true));

        Assert.Equal(16, insns[0].Offset);
        Assert.Equal(Asm.LoadDword(Reg.R1, Reg.R2, 16), insns[0]);
        Assert.Equal(Asm.Exit(), insns[1]);
    }

    [Fact]
    public void A_store_is_patched_in_its_offset_too()
    {
        var insns = new[] { Asm.StoreWordImm(Reg.R1, 8, 42) };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(8, 24, Poison: false, Validate: true));

        Assert.Equal(24, insns[0].Offset);
        Assert.Equal(42, insns[0].Imm); // the stored value is not the relocated field
    }

    [Fact]
    public void An_alu_op_is_patched_in_its_immediate()
    {
        var insns = new[] { Asm.AddImm(Reg.R3, 4) };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 16, Poison: false, Validate: true));

        Assert.Equal(16, insns[0].Imm);
        Assert.Equal(0, insns[0].Offset);
    }

    [Fact]
    public void An_exists_probe_patches_a_mov_from_one_to_zero()
    {
        var insns = new[] { Asm.MovImm(Reg.R0, 1) };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(1, 0, Poison: false, Validate: true));

        Assert.Equal(0, insns[0].Imm);
    }

    [Fact]
    public void A_ld_imm64_is_patched_across_both_slots()
    {
        // ld_imm64 r1, 4 — low slot carries the low word, the zero pseudo-slot the high.
        var insns = new[]
        {
            new BpfInsn(0x18, Reg.R1, 0, 0, 4),
            new BpfInsn(0, 0, 0, 0, 0),
        };

        CoreRelocator.Patch(insns, 0,
            new CoreReloResult(4, 0x2_0000_0008, Poison: false, Validate: true));

        Assert.Equal(8, insns[0].Imm);
        Assert.Equal(2, insns[1].Imm);
    }

    [Fact]
    public void A_validated_mismatch_with_the_baked_in_value_throws()
    {
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 6) };

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 16, Poison: false, Validate: true)));
    }

    [Fact]
    public void An_unvalidated_mismatch_is_patched_anyway()
    {
        // Bitfield results (Validate: false) legitimately differ from the baked value.
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 6) };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 16, Poison: false, Validate: false));

        Assert.Equal(16, insns[0].Offset);
    }

    [Fact]
    public void An_offset_that_does_not_fit_sixteen_bits_throws()
    {
        var insns = new[] { Asm.LoadDword(Reg.R1, Reg.R2, 4) };

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 40_000, Poison: false, Validate: true)));
    }

    // ALU64 sign-extends its imm and ALU zero-extends it: a value the instruction cannot carry poisons it alone, so a guarded branch that
    // is never taken still loads.
    [Theory]
    [InlineData(0xb7, 0x7FFF_FFFFul, true)]   // r = imm, 64-bit
    [InlineData(0xb7, 0x8000_0000ul, false)]
    [InlineData(0xb7, 5_000_000_000ul, false)]
    [InlineData(0xb7, ulong.MaxValue, true)]  // -1
    [InlineData(0xb4, 0xFFFF_FFFFul, true)]   // w = imm, 32-bit
    [InlineData(0xb4, 5_000_000_000ul, false)]
    [InlineData(0xb4, ulong.MaxValue, false)]
    public void An_immediate_the_instruction_cannot_carry_poisons_it(byte opCode, ulong value, bool fits)
    {
        var insns = new[] { new BpfInsn(opCode, Reg.R3, 0, 0, 4), Asm.Exit() };

        CoreRelocator.Patch(insns, 0, new CoreReloResult(4, value, Poison: false, Validate: true));

        var expected = fits ? new BpfInsn(opCode, Reg.R3, 0, 0, unchecked((int)value)) : Asm.CallHelper(CoreRelocator.PoisonCallImm);
        Assert.Equal([expected, Asm.Exit()], insns);
    }

    [Fact]
    public void An_alu_op_of_two_registers_cannot_be_relocated()
    {
        var insns = new[] { Asm.MovReg(Reg.R1, Reg.R2) };

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(0, 1, Poison: false, Validate: true)));
    }

    // What follows a ld_imm64 has to be its second slot before anything is written to it, poisoned or not.
    [Theory]
    [InlineData(0, 0x95, 0, false)] // the next instruction is an exit
    [InlineData(0, 0, 1, false)]    // the second slot names a register
    [InlineData(1, 0, 0, false)]    // the first is already a map reference
    [InlineData(0, 0x95, 0, true)]
    public void A_ld_imm64_of_another_shape_is_refused_and_left_alone(byte src, byte nextOpCode, byte nextRegs, bool poison)
    {
        var insns = new[] { new BpfInsn(0x18, Reg.R1, (Reg)src, 0, 4), new BpfInsn(nextOpCode, (Reg)nextRegs, 0, 0, 7) };
        var before = insns.ToArray();

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 8, poison, Validate: false)));
        Assert.Equal(before, insns);
    }

    [Fact]
    public void A_ld_imm64_missing_its_second_slot_throws()
    {
        var insns = new[] { new BpfInsn(0x18, Reg.R1, 0, 0, 4) };

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(4, 8, Poison: false, Validate: true)));
    }

    [Fact]
    public void An_instruction_no_relocation_can_target_throws()
    {
        var insns = new[] { Asm.Exit() };

        Assert.Throws<InvalidDataException>(() =>
            CoreRelocator.Patch(insns, 0, new CoreReloResult(0, 1, Poison: false, Validate: true)));
    }
}
