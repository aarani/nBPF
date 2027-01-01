using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// The most a 32-bit value can be, read as unsigned, from how it is computed: a byte loaded is at most 255, a value masked with 15 at most 15, that times
/// four at most 60. <see cref="uint.MaxValue"/> where nothing is known. It is what says a mask cannot change a value, and that an offset into a packet is
/// within the range the verifier allows without a comparison to prove it.
/// <para>Nothing is concluded from a comparison the program made, and a value that a loop feeds back into itself is unknown.</para>
/// <para>There are two uses, and the second is stricter. A mask is dropped on what is true of the value. A comparison the verifier needs is dropped only on
/// what every supported verifier works out for itself (<paramref name="asTheVerifier"/>): it knows the range of a load, a mask, a shift, a sum, and of a
/// product of two values of 16 bits or less; but it knows nothing of a remainder or a quotient, and until Linux 6.8 nothing of a byte swap's result.</para>
/// </summary>
internal sealed class ValueRanges(bool asTheVerifier = false)
{
    private const uint Unknown = uint.MaxValue;
    private readonly Dictionary<IrInst, uint> _max = [];
    private readonly HashSet<IrInst> _computing = [];

    /// <summary>The largest value <paramref name="value"/> can have in its low 32 bits.</summary>
    internal uint Max(IrInst value)
    {
        if (value.Shape != IrShape.I32)
            return Unknown;
        if (_max.TryGetValue(value, out var known))
            return known;
        if (!_computing.Add(value))
            return Unknown; // a loop: the value depends on itself

        var max = Compute(value);
        _computing.Remove(value);
        // What was computed while something was still open may have assumed the worst of it, which is sound, so it is kept only when nothing was.
        if (_computing.Count == 0 || max == Unknown)
            _max[value] = max;
        return max;
    }

    private static uint Fits(ulong value) => value >= Unknown ? Unknown : (uint)value;

    /// <summary>The smallest mask of low bits that covers <paramref name="value"/>.</summary>
    private static uint MaskOver(uint value) => value == 0 ? 0 : value >= 0x8000_0000 ? Unknown : (uint)System.Numerics.BitOperations.RoundUpToPowerOf2((ulong)value + 1) - 1;

    private static uint? Constant(IrInst value) => value is { Op: Op.Const, Shape: IrShape.I32 } ? (uint)(int)value.Imm : null;

    private uint Compute(IrInst value)
    {
        switch (value.Op)
        {
            case Op.Const:
                return (uint)(int)value.Imm;
            case Op.Load:
                return value.MemType switch { MemType.U8 => 0xFF, MemType.U16 => 0xFFFF, _ => Unknown };
            case Op.Compare or Op.PacketHas or Op.PacketTryRead:
                return 1;
            case Op.Bswap:
                return value.Imm == 16 && !asTheVerifier ? 0xFFFF : Unknown;
            case Op.Phi:
                return value.Operands.Select(Max).DefaultIfEmpty(Unknown).Max();
            case Op.Convert:
            {
                var inner = Max(value.Operands[0]);
                return value.ConvKind switch
                {
                    ConvKind.ZExt8 => Math.Min(inner, 0xFF),
                    ConvKind.ZExt16 => Math.Min(inner, 0xFFFF),
                    // A value that has no sign bit to extend is what it was.
                    ConvKind.SExt8 => inner < 0x80 && !asTheVerifier ? inner : Unknown,
                    ConvKind.SExt16 => inner < 0x8000 && !asTheVerifier ? inner : Unknown,
                    // The low half of a 32-bit value that was widened.
                    ConvKind.ToI32 when value.Operands[0] is { Op: Op.Convert, ConvKind: ConvKind.ZExt64 or ConvKind.SExt64 } widened => Max(widened.Operands[0]),
                    _ => Unknown,
                };
            }

            case Op.Binary:
            {
                var (left, right) = (Max(value.Operands[0]), Max(value.Operands[1]));
                var by = Constant(value.Operands[1]);
                switch (value.BinOp)
                {
                    case BinOp.And:
                        return Math.Min(left, right);
                    case BinOp.Or or BinOp.Xor:
                        return MaskOver(Math.Max(left, right));
                    case BinOp.Add:
                        return left == Unknown || right == Unknown ? Unknown : Fits((ulong)left + right);
                    case BinOp.Mul:
                        // The verifier gives up on a 32-bit product unless both factors fit 16 bits.
                        if (asTheVerifier && (left > 0xFFFF || right > 0xFFFF))
                            return Unknown;
                        return left == Unknown || right == Unknown ? Unknown : Fits((ulong)left * right);
                    case BinOp.Shl when by is { } shift && shift < 32:
                        return left == Unknown ? Unknown : Fits((ulong)left << (int)shift);
                    case BinOp.UShr when by is { } shift && shift < 32:
                        return left >> (int)shift;
                    // An arithmetic shift of a value with no sign bit is the logical one.
                    case BinOp.SShr when by is { } shift && shift < 32 && left < 0x8000_0000:
                        return left >> (int)shift;
                    case BinOp.URem when by is { } divisor && divisor > 0 && !asTheVerifier:
                        return Math.Min(left, divisor - 1);
                    case BinOp.UDiv when by is { } divisor && divisor > 0 && !asTheVerifier:
                        return left / divisor;
                    default:
                        return Unknown;
                }
            }

            default:
                return Unknown;
        }
    }
}
