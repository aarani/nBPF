using System.Reflection.Emit;
using System.Reflection.Metadata;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Operand decoding on hand-written IL: the cases the corpus can't pin down because
/// reflection only hands back raw bytes for them (branch arithmetic, constants, switch).
/// </summary>
public class InstructionDecoderTests
{
    /// <summary>Decodes a method body in the tiny format (code under 64 bytes, no locals, no handlers).</summary>
    private static unsafe List<Instruction> Decode(params byte[] il)
    {
        Assert.True(il.Length < 64);
        var bytes = new byte[il.Length + 1];
        bytes[0] = (byte)((il.Length << 2) | 0x2);
        il.CopyTo(bytes, 1);

        // The body reads from the array where it is, so the array stays pinned until the decoding is done: a collection would otherwise move it from under the reader.
        fixed (byte* p = bytes)
            return InstructionDecoder.Decode(IlCorpus.Fixtures, MethodBodyBlock.Create(new BlobReader(p, bytes.Length)));
    }

    [Fact]
    public void Constants_branches_switch_and_variables_decode_to_their_values()
    {
        var instructions = Decode(
            0x1F, 0xFD,                                                 // 0:  ldc.i4.s -3
            0x21, 0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01,      // 2:  ldc.i8 0x0102030405060708
            0x22, 0x00, 0x00, 0x80, 0x3F,                               // 11: ldc.r4 1.0
            0x23, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x04, 0x40,      // 16: ldc.r8 2.5
            0x45, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, // 25: switch (+0, +1) from 38
            0x00,                                                       // 38: nop
            0xFE, 0x09, 0x05, 0x00,                                     // 39: ldarg 5
            0x2B, 0x00,                                                 // 43: br.s +0
            0x2A);                                                      // 45: ret

        Assert.Equal([0, 2, 11, 16, 25, 38, 39, 43, 45], instructions.Select(i => i.Offset));
        Assert.Equal(-3, instructions[0].Operand);
        Assert.Equal(0x0102030405060708L, instructions[1].Operand);
        Assert.Equal(1.0f, instructions[2].Operand);
        Assert.Equal(2.5, instructions[3].Operand);
        Assert.Equal(new[] { 38, 39 }, instructions[4].Operand);
        Assert.Equal(new[] { 38, 39 }, instructions[4].BranchTargets.ToArray());
        Assert.Equal(5, instructions[6].Operand);
        Assert.Equal(45, instructions[7].Operand);
        Assert.Equal(new[] { 45 }, instructions[7].BranchTargets.ToArray());
        Assert.Equal(OpCodes.Ret, instructions[8].OpCode);
        Assert.Equal([2, 9, 5, 9, 13, 1, 4, 2, 1], instructions.Select(i => i.Size));
    }

    [Fact]
    public void Backward_branches_land_on_earlier_offsets()
    {
        // 0: nop; 1: br.s -3 (to 0)
        var instructions = Decode(0x00, 0x2B, 0xFD);

        Assert.Equal(0, instructions[1].Operand);
    }

    [Fact]
    public void An_unknown_opcode_is_a_format_error_naming_the_offset()
    {
        var e = Assert.Throws<BadImageFormatException>(() => Decode(0x00, 0xFE, 0xFF));

        Assert.Contains("IL_0001", e.Message);
        Assert.Contains("unknown opcode", e.Message);
    }

    [Fact]
    public void A_truncated_operand_is_a_format_error_naming_the_instruction()
    {
        var e = Assert.Throws<BadImageFormatException>(() => Decode(0x20, 0x01, 0x00)); // ldc.i4 with 2 of 4 bytes

        Assert.Contains("IL_0000", e.Message);
        Assert.Contains("ldc.i4", e.Message);
    }

    [Fact]
    public void A_branch_into_the_middle_of_an_instruction_is_rejected()
    {
        // br.s +1 jumps to offset 3, inside the ldc.i4 at 2..6.
        var e = Assert.Throws<BadImageFormatException>(() => Decode(0x2B, 0x01, 0x20, 0, 0, 0, 0, 0x2A));

        Assert.Contains("not an instruction", e.Message);
    }

    [Fact]
    public void A_switch_table_longer_than_the_method_is_rejected_without_allocating_it()
    {
        var e = Assert.Throws<BadImageFormatException>(() => Decode(0x45, 0xFF, 0xFF, 0xFF, 0x7F));

        Assert.Contains("switch", e.Message);
    }

    [Fact]
    public void A_token_that_is_not_a_member_is_a_format_error_not_a_crash()
    {
        // call with a type-def token (0x02000001).
        var e = Assert.Throws<BadImageFormatException>(() => Decode(0x28, 0x01, 0x00, 0x00, 0x02, 0x2A));

        Assert.Contains("IL_0000", e.Message);
    }
}
