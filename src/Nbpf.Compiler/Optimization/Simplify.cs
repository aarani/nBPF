using System.Buffers.Binary;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// Replaces values by simpler ones that are equal to them. It runs last of all on the IR, after every check has read the program as it was written.
/// <list type="bullet">
/// <item>A mask or a narrowing that cannot change its operand is the operand: <c>(byte)(x &amp; 15)</c>, the <c>&amp; 0xf</c> of a byte shifted right by
/// four, which is how a generated bit-field getter reads (<see cref="ValueRanges"/> says what a value can be).</item>
/// <item>A value stored to one or two bytes is stored without the mask or the narrowing that only cut it down to what the store writes anyway.</item>
/// <item>A byte swap compared for equality with a constant is the value compared with the swapped constant, as <c>eth.HProto == EtherType.Ip</c> is in
/// clang's code: the swap is done once, by the compiler.</item>
/// <item>A conversion or a byte swap of a constant, and arithmetic on two, is a constant, so that it can be an instruction's immediate.</item>
/// <item>A narrowing of a narrowing that kept the same bits is a narrowing of what was narrowed, and a load whose sign extension is narrowed away or
/// stored away is the plain load.</item>
/// <item>Adding or shifting by zero, and multiplying by one, is the value.</item>
/// </list>
/// What is no longer used and does nothing but compute is removed.
/// </summary>
internal static class Simplify
{
    internal static void Run(IrFunction function)
    {
        // Each round may open the way for the next (a constant folded makes an identity). Rounds are bounded by what there is to remove.
        for (var round = 0; round < 8; round++)
        {
            var replace = new Dictionary<IrInst, IrInst>();
            var changed = Unsign(function);
            var ranges = new ValueRanges();
            foreach (var block in function.Blocks)
            {
                for (var i = 0; i < block.Insts.Count; i++)
                {
                    var inst = block.Insts[i];
                    if (Equal(inst, ranges) is { } same)
                        replace[inst] = same;
                    else
                        changed |= InPlace(inst, ranges);
                }
            }

            if (replace.Count > 0)
            {
                IrInst Final(IrInst value)
                {
                    while (replace.TryGetValue(value, out var next))
                        value = next;
                    return value;
                }

                foreach (var inst in function.Instructions)
                {
                    for (var i = 0; i < inst.Operands.Count; i++)
                        inst.Operands[i] = Final(inst.Operands[i]);
                }

                changed = true;
            }

            changed |= RemoveUnused(function);
            if (!changed)
                break;
        }
    }

    // ------------------------------------------------------------------ a load whose sign is never looked at

    /// <summary>
    /// A load that extends the sign of what it reads, whose one use keeps only the bits that were read (it is narrowed back to them, or stored to as many
    /// bytes or fewer), is the plain load: <c>(ushort)(short)value</c> of a 16-bit field, which is the two shifts of the extension and then a mask.
    /// </summary>
    private static bool Unsign(IrFunction function)
    {
        var uses = new Dictionary<IrInst, int>();
        foreach (var operand in function.Instructions.SelectMany(i => i.Operands))
            uses[operand] = uses.GetValueOrDefault(operand) + 1;

        static int Read(IrInst load) => load is { Op: Op.Load, MemType: MemType.S8 } ? 8 : load is { Op: Op.Load, MemType: MemType.S16 } ? 16 : 0;

        var changed = false;
        foreach (var inst in function.Instructions)
        {
            var (value, kept) = inst.Op switch
            {
                Op.Convert when inst.ConvKind is ConvKind.ZExt8 or ConvKind.SExt8 => (inst.Operands[0], 8),
                Op.Convert when inst.ConvKind is ConvKind.ZExt16 => (inst.Operands[0], 16),
                Op.Store when inst.MemType is MemType.U8 or MemType.S8 => (inst.Operands[1], 8),
                Op.Store when inst.MemType is MemType.U16 or MemType.S16 => (inst.Operands[1], 16),
                _ => (null, 0),
            };
            if (value is null || Read(value) < kept || Read(value) == 0 || uses.GetValueOrDefault(value) != 1)
                continue;
            value.Sub = (int)(value.MemType == MemType.S8 ? MemType.U8 : MemType.U16);
            changed = true;
        }

        return changed;
    }

    // ------------------------------------------------------------------ a value that is another value

    private static long? Constant(IrInst value) => value switch
    {
        { Op: Op.Const, Shape: IrShape.I32 } => (int)value.Imm,
        { Op: Op.Const, Shape: IrShape.I64 } => value.Imm,
        _ => null,
    };

    /// <summary>Whether <paramref name="mask"/> is all the low bits up to some bit, and covers everything <paramref name="value"/> can be.</summary>
    private static bool Covers(long mask, IrInst value, ValueRanges ranges)
    {
        var bits = (uint)mask;
        return (bits & (bits + 1)) == 0 && ranges.Max(value) <= bits;
    }

    /// <summary>An existing value that <paramref name="inst"/> always equals, or null.</summary>
    private static IrInst? Equal(IrInst inst, ValueRanges ranges)
    {
        switch (inst.Op)
        {
            case Op.Convert when inst.ConvKind == ConvKind.ZExt8 && inst.Operands[0].Shape == IrShape.I32 && ranges.Max(inst.Operands[0]) <= 0xFF:
            case Op.Convert when inst.ConvKind == ConvKind.ZExt16 && inst.Operands[0].Shape == IrShape.I32 && ranges.Max(inst.Operands[0]) <= 0xFFFF:
                return inst.Operands[0];

            // A swap of a swap of the same width is the value: NetworkOrder.ToNetwork(ip.Saddr), where the getter had swapped it to read it. Of 16 bits only
            // where the value was 16 bits to begin with, since the swap also cuts it down to them.
            case Op.Bswap when inst.Operands[0] is { Op: Op.Bswap } inner && inner.Imm == inst.Imm && inner.Operands[0].Shape == inst.Shape && inner.Shape == inst.Shape
                               && (inst.Imm == 64 || (inst.Imm == 32 && inst.Shape == IrShape.I32) || (inst.Imm == 16 && ranges.Max(inner.Operands[0]) <= 0xFFFF)):
                return inner.Operands[0];

            case Op.Binary when inst.Shape is IrShape.I32 or IrShape.I64 && inst.Operands[0].Shape == inst.Shape:
            {
                var (left, right) = (inst.Operands[0], inst.Operands[1]);
                var by = Constant(right);
                switch (inst.BinOp)
                {
                    case BinOp.And when inst.Shape == IrShape.I32 && by is { } mask && Covers(mask, left, ranges):
                        return left;
                    case BinOp.Add or BinOp.Sub or BinOp.Or or BinOp.Xor or BinOp.Shl or BinOp.UShr or BinOp.SShr when by == 0:
                    case BinOp.Mul when by == 1:
                        return left;
                }

                break;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ an instruction made simpler where it is

    private static bool InPlace(IrInst inst, ValueRanges ranges)
    {
        switch (inst.Op)
        {
            case Op.Store:
                return Narrow(inst);
            case Op.Compare when inst.CmpOp is CmpOp.Eq or CmpOp.Ne:
                return Unswap(inst, ranges);
            // A narrowing of a narrowing that kept the bits it keeps is a narrowing of what was narrowed: (ushort)(short)x is (ushort)x.
            case Op.Convert when inst.ConvKind is ConvKind.ZExt8 or ConvKind.ZExt16 or ConvKind.SExt8 or ConvKind.SExt16
                                 && inst.Operands[0] is { Op: Op.Convert, Shape: IrShape.I32 } inner && inner.Operands[0].Shape == IrShape.I32
                                 && Bits(inner.ConvKind) >= Bits(inst.ConvKind) && Bits(inner.ConvKind) > 0:
                inst.Operands[0] = inner.Operands[0];
                return true;
            // A byte swap of a constant is a constant: NetworkOrder.ToNetwork(0x7f000002) is written swapped.
            case Op.Bswap when Constant(inst.Operands[0]) is { } swapped && inst.Shape is IrShape.I32 or IrShape.I64 && inst.Imm is 16 or 32 or 64:
                MakeConstant(inst, inst.Imm switch
                {
                    16 => BinaryPrimitives.ReverseEndianness((ushort)swapped),
                    32 => (long)BinaryPrimitives.ReverseEndianness((uint)swapped),
                    _ => BinaryPrimitives.ReverseEndianness(swapped),
                });
                return true;
            case Op.Convert when Constant(inst.Operands[0]) is { } value && inst.Shape is IrShape.I32 or IrShape.I64:
                MakeConstant(inst, inst.ConvKind switch
                {
                    ConvKind.ToI32 => (int)value,
                    ConvKind.SExt64 => (int)value,
                    ConvKind.ZExt64 => (uint)value,
                    ConvKind.SExt8 => (sbyte)value,
                    ConvKind.SExt16 => (short)value,
                    ConvKind.ZExt8 => (byte)value,
                    _ => (ushort)value,
                });
                return true;
            case Op.Binary when inst.Shape is IrShape.I32 or IrShape.I64 && Constant(inst.Operands[0]) is { } a && Constant(inst.Operands[1]) is { } b
                                && inst.Operands[0].Shape == inst.Shape && Fold(inst, a, b) is { } folded:
                MakeConstant(inst, folded);
                return true;
            default:
                return false;
        }
    }

    /// <summary>How many low bits a narrowing keeps; 0 for the conversions that are not narrowings.</summary>
    private static int Bits(ConvKind kind) => kind switch
    {
        ConvKind.ZExt8 or ConvKind.SExt8 => 8,
        ConvKind.ZExt16 or ConvKind.SExt16 => 16,
        _ => 0,
    };

    private static void MakeConstant(IrInst inst, long value)
    {
        inst.Op = Op.Const;
        inst.Operands.Clear();
        (inst.Imm, inst.Sub, inst.Aux) = (inst.Shape == IrShape.I32 ? (int)value : value, 0, null);
    }

    /// <summary>Arithmetic on two constants, in the width of the result; null for what is left to the machine (division, and shifts past the width).</summary>
    private static long? Fold(IrInst inst, long a, long b)
    {
        var wide = inst.Shape == IrShape.I64;
        var width = wide ? 64 : 32;
        long? result = inst.BinOp switch
        {
            BinOp.Add => unchecked(a + b),
            BinOp.Sub => unchecked(a - b),
            BinOp.Mul => unchecked(a * b),
            BinOp.And => a & b,
            BinOp.Or => a | b,
            BinOp.Xor => a ^ b,
            BinOp.Shl when b >= 0 && b < width => wide ? a << (int)b : (int)a << (int)b,
            BinOp.UShr when b >= 0 && b < width => wide ? (long)((ulong)a >> (int)b) : (int)((uint)(int)a >> (int)b),
            BinOp.SShr when b >= 0 && b < width => wide ? a >> (int)b : (int)a >> (int)b,
            _ => null,
        };
        return result is { } value ? (wide ? value : (int)value) : null;
    }

    /// <summary>A store of one or two bytes writes the low bits of its value, so a mask or narrowing that only removed the others is not needed for it.</summary>
    private static bool Narrow(IrInst store)
    {
        var bits = store.MemType switch { MemType.U8 or MemType.S8 => 8, MemType.U16 or MemType.S16 => 16, _ => 0 };
        if (bits == 0)
            return false;
        var low = (1L << bits) - 1;
        var value = store.Operands[1];
        var start = value;
        while (true)
        {
            if (value is { Op: Op.Convert } convert && convert.Operands[0].Shape == IrShape.I32
                && (convert.ConvKind is ConvKind.ZExt16 or ConvKind.SExt16 || (bits == 8 && convert.ConvKind is ConvKind.ZExt8 or ConvKind.SExt8)))
                value = convert.Operands[0];
            else if (value is { Op: Op.Binary, BinOp: BinOp.And, Shape: IrShape.I32 } and && and.Operands[0].Shape == IrShape.I32 && Constant(and.Operands[1]) is { } mask && (mask & low) == low)
                value = and.Operands[0];
            else
                break;
        }

        if (value == start)
            return false;
        store.Operands[1] = value;
        return true;
    }

    /// <summary>
    /// <c>swap(x) == constant</c> is <c>x == swap(constant)</c>. A 16-bit swap takes the low 16 bits of its operand and gives 16 bits, so the operand has to
    /// be 16 bits already for it to be compared whole, and a constant of more than 16 bits is never equal (that is left as it is).
    /// </summary>
    private static bool Unswap(IrInst compare, ValueRanges ranges)
    {
        for (var side = 0; side < 2; side++)
        {
            if (compare.Operands[side] is not { Op: Op.Bswap, Shape: IrShape.I32 } swap || Constant(compare.Operands[1 - side]) is not { } constant
                || compare.Operands[1 - side].Shape != IrShape.I32)
                continue;
            var operand = swap.Operands[0];
            if (operand.Shape != IrShape.I32)
                continue;

            long swapped;
            if (swap.Imm == 16 && (uint)constant <= 0xFFFF && ranges.Max(operand) <= 0xFFFF)
                swapped = BinaryPrimitives.ReverseEndianness((ushort)constant);
            else if (swap.Imm == 32)
                swapped = (int)BinaryPrimitives.ReverseEndianness((uint)constant);
            else
                continue;

            var reversed = new IrInst(Op.Const, IrShape.I32) { Imm = swapped, Loc = compare.Loc, Block = compare.Block };
            compare.Block.Insts.Insert(compare.Block.Insts.IndexOf(compare), reversed);
            compare.Operands[side] = operand;
            compare.Operands[1 - side] = reversed;
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------------ what nothing uses

    /// <summary>Whether an instruction only computes a value: with no use, it can go. A division stays, which the backend may have something to say about.</summary>
    private static bool OnlyComputes(IrInst inst) => inst.Op switch
    {
        Op.Const or Op.Convert or Op.Compare or Op.Bswap or Op.Unary or Op.StackAddr or Op.GlobalAddr or Op.PacketRefAt => true,
        Op.Binary => inst.BinOp is not (BinOp.SDiv or BinOp.SRem or BinOp.UDiv or BinOp.URem),
        _ => false,
    };

    private static bool RemoveUnused(IrFunction function)
    {
        var any = false;
        bool removed;
        do
        {
            var used = new HashSet<IrInst>(function.Instructions.SelectMany(i => i.Operands));
            removed = false;
            foreach (var block in function.Blocks)
            {
                // A comparison of what a map update returned, left unused, is how the selector knows the program ignored the result: it stays.
                removed |= block.Insts.RemoveAll(i => OnlyComputes(i) && !used.Contains(i) && !(i.Op == Op.Compare && i.Operands[0].Op is Op.MapUpdate or Op.MapDelete)) > 0;
            }

            any |= removed;
        }
        while (removed);

        return any;
    }
}
