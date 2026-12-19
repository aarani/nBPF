using System.Collections.Immutable;
using System.Reflection.Emit;

namespace Nbpf.Compiler.IL;

/// <summary>
/// One decoded IL instruction. <see cref="Operand"/> depends on <c>OpCode.OperandType</c>:
/// <list type="table">
/// <item><term>InlineNone</term><description>null</description></item>
/// <item><term>ShortInlineBrTarget, InlineBrTarget</term><description><c>int</c>: the absolute IL offset jumped to</description></item>
/// <item><term>InlineSwitch</term><description><c>int[]</c>: absolute IL offsets, one per case (falling through is the next instruction)</description></item>
/// <item><term>ShortInlineI, InlineI</term><description><c>int</c> (<c>ldc.i4.s</c> is sign-extended; <c>unaligned.</c> carries its alignment)</description></item>
/// <item><term>InlineI8</term><description><c>long</c></description></item>
/// <item><term>ShortInlineR, InlineR</term><description><c>float</c>, <c>double</c></description></item>
/// <item><term>ShortInlineVar, InlineVar</term><description><c>int</c>: the argument or local index</description></item>
/// <item><term>InlineString</term><description><c>string</c></description></item>
/// <item><term>InlineField</term><description><see cref="FieldRef"/></description></item>
/// <item><term>InlineMethod</term><description><see cref="MethodRef"/></description></item>
/// <item><term>InlineType</term><description><see cref="TypeSig"/></description></item>
/// <item><term>InlineTok</term><description><see cref="TypeSig"/>, <see cref="FieldRef"/> or <see cref="MethodRef"/></description></item>
/// <item><term>InlineSig</term><description><see cref="MethodSig"/></description></item>
/// </list>
/// </summary>
public sealed class Instruction(int offset, int size, OpCode opCode, object? operand, int token)
{
    /// <summary>Byte offset from the start of the method body.</summary>
    public int Offset { get; } = offset;

    /// <summary>Length in bytes, operand included.</summary>
    public int Size { get; } = size;

    public OpCode OpCode { get; } = opCode;

    public object? Operand { get; } = operand;

    /// <summary>The raw metadata token for operands that have one (fields, methods, types, signatures, strings); otherwise 0.</summary>
    public int Token { get; } = token;

    /// <summary>The offset of the next instruction in the stream.</summary>
    public int End => Offset + Size;

    /// <summary>The offsets this instruction can transfer control to besides falling through (empty for non-branches).</summary>
    public ImmutableArray<int> BranchTargets => Operand switch
    {
        int target when IsBranch => [target],
        int[] targets => [.. targets],
        _ => [],
    };

    private bool IsBranch => OpCode.OperandType is OperandType.InlineBrTarget or OperandType.ShortInlineBrTarget;

    public override string ToString() => $"IL_{Offset:X4}: {OpCode.Name}";
}

/// <summary>What a protected region's handler is.</summary>
public enum ExceptionRegionKind
{
    Catch,
    Filter,
    Finally,
    Fault,
}

/// <summary>A try region and its handler, as offsets into the method body.</summary>
public sealed record ExceptionRegionInfo(
    ExceptionRegionKind Kind,
    int TryOffset,
    int TryLength,
    int HandlerOffset,
    int HandlerLength,
    int FilterOffset,
    TypeSig? CatchType);

/// <summary>A point where the PDB maps IL to source. Hidden points mark compiler-generated code.</summary>
public sealed record SequencePointInfo(
    int Offset,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn,
    bool IsHidden,
    string Document);

/// <summary>A decoded method body.</summary>
public sealed class MethodBodyIL(
    int codeSize,
    int maxStack,
    bool initLocals,
    ImmutableArray<TypeSig> locals,
    IReadOnlyList<Instruction> instructions,
    ImmutableArray<ExceptionRegionInfo> regions,
    ImmutableArray<SequencePointInfo> sequencePoints)
{
    /// <summary>Size of the IL in bytes.</summary>
    public int CodeSize { get; } = codeSize;

    public int MaxStack { get; } = maxStack;

    /// <summary>Whether locals are zero-initialized (<c>.locals init</c>).</summary>
    public bool InitLocals { get; } = initLocals;

    public ImmutableArray<TypeSig> Locals { get; } = locals;

    public IReadOnlyList<Instruction> Instructions { get; } = instructions;

    public ImmutableArray<ExceptionRegionInfo> Regions { get; } = regions;

    /// <summary>Empty when there is no PDB.</summary>
    public ImmutableArray<SequencePointInfo> SequencePoints { get; } = sequencePoints;

    /// <summary>
    /// The source position of the instruction at <paramref name="offset"/>: the last visible
    /// sequence point at or before it, or null when there is none (no PDB, or only hidden code).
    /// </summary>
    public SequencePointInfo? SourceAt(int offset)
    {
        SequencePointInfo? best = null;
        foreach (var point in SequencePoints)
        {
            if (point.Offset > offset)
                break;
            best = point.IsHidden ? null : point;
        }

        return best;
    }
}
