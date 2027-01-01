using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// The most a 32-bit value can be, read as unsigned, from how it is computed: a byte loaded is at most 255, a value masked with 15 at most 15, that times
/// four at most 60. <see cref="uint.MaxValue"/> where nothing is known. It is what says a mask cannot change a value, and that an offset into a packet is
/// within the range the verifier allows without a comparison to prove it.
/// <para>Without a function to look at, nothing is concluded from a comparison the program made, and a value that a loop feeds back into itself is unknown.
/// With one (<paramref name="function"/>), a value is also at most what a comparison with a constant left it where that was decided on every way to the
/// place asked about, and a value that grows round a counted loop at most its start and the loop's rounds of growth (<see cref="FlowFacts"/> says which
/// comparisons and which loops, and why those are what a verifier follows). The value of an operand is taken where the instruction that uses it is, so a sum
/// made before a comparison of its operand learns nothing from it, as the verifier's copy of it does not.</para>
/// <para>There are two uses, and the second is stricter. A mask is dropped on what is true of the value. A comparison the verifier needs is dropped only on
/// what every supported verifier works out for itself (<paramref name="asTheVerifier"/>): it knows the range of a load, a mask, a shift, a sum, and of a
/// product of two values of 16 bits or less; but it knows nothing of a remainder or a quotient, and until Linux 6.8 nothing of a byte swap's result.</para>
/// </summary>
internal sealed class ValueRanges(bool asTheVerifier = false, IrFunction? function = null, IReadOnlySet<IrInst>? distrusted = null)
{
    private readonly FlowFacts? _flow = function is null ? null : new FlowFacts(function);

    /// <summary>
    /// The comparisons an answer given so far was narrowed by. Each holds for the register it compared: a caller that skips, on such an answer, what the
    /// verifier needs has to see that the compared value stayed in a register, and ask again without the comparison (<c>distrusted</c>) when it did not.
    /// </summary>
    internal HashSet<IrInst> Relied { get; } = [];

    /// <summary>The largest value <paramref name="value"/> can have in its low 32 bits where <paramref name="at"/> runs.</summary>
    internal uint Max(IrInst value, IrBlock at)
    {
        var max = Max(value);
        return _flow is null || value.Shape != IrShape.I32 ? max : _flow.Narrow(value, at, max, Relied, distrusted);
    }

    /// <summary>
    /// Whether a block is the head of a loop whose test is in it and holds the first time it is made: the loop is one the verifier walks with an exact
    /// counter, for one round at the least.
    /// </summary>
    internal bool HoldsAtFirst(IrBlock header) => _flow?.LoopAt(header) is { Rounds: >= 1, Test: { } test } && test.Block == header;

    /// <summary>An operand's value where the instruction that reads it is.</summary>
    private uint Operand(IrInst user, int index) => Max(user.Operands[index], user.Block);

    private const uint Unknown = uint.MaxValue;
    private readonly Dictionary<IrInst, uint> _max = [];
    private readonly HashSet<IrInst> _computing = [];

    /// <summary>The values met while they were being worked out, and what was found by assuming the worst of them, which holds until one of them is done.</summary>
    private readonly HashSet<IrInst> _met = [];
    private readonly Dictionary<IrInst, uint> _assumed = [];
    private bool _metOne;

    /// <summary>The largest value <paramref name="value"/> can have in its low 32 bits.</summary>
    internal uint Max(IrInst value)
    {
        if (value.Shape != IrShape.I32)
            return Unknown;
        if (_max.TryGetValue(value, out var known) || _assumed.TryGetValue(value, out known))
            return known;
        if (!_computing.Add(value))
        {
            _met.Add(value);
            _metOne = true;
            return Unknown; // a loop: the value depends on itself
        }

        // What was computed by assuming the worst of a value that is still being worked out is sound, but may be less than is known once that value is.
        // So it is kept for good only when nothing of the kind was met on the way, and otherwise for as long as what was met is still being worked out.
        // Either way each value is worked out once: a chain in which every step uses the one before twice has as many ways down it as two to the power
        // of its length.
        var outer = _metOne;
        _metOne = false;
        var max = Compute(value);
        _computing.Remove(value);
        if (_met.Remove(value))
            _assumed.Clear();
        if (!_metOne || max == Unknown)
            _max[value] = max;
        else if (_met.Count > 0)
            _assumed[value] = max;
        _metOne |= outer;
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
                return Phi(value);
            case Op.Convert:
            {
                var inner = Operand(value, 0);
                return value.ConvKind switch
                {
                    ConvKind.ZExt8 => Math.Min(inner, 0xFF),
                    ConvKind.ZExt16 => Math.Min(inner, 0xFFFF),
                    // A value that has no sign bit to extend is what it was.
                    ConvKind.SExt8 => inner < 0x80 && !asTheVerifier ? inner : Unknown,
                    ConvKind.SExt16 => inner < 0x8000 && !asTheVerifier ? inner : Unknown,
                    // The low half of a 32-bit value that was widened.
                    ConvKind.ToI32 when value.Operands[0] is { Op: Op.Convert, ConvKind: ConvKind.ZExt64 or ConvKind.SExt64 } widened => Operand(widened, 0),
                    _ => Unknown,
                };
            }

            case Op.Binary:
            {
                var (left, right) = (Operand(value, 0), Operand(value, 1));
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

    /// <summary>A phi is at most the largest of what comes in, each taken where it comes from; the phi of a counted loop is worked out from the loop.</summary>
    private uint Phi(IrInst phi)
    {
        if (phi.Operands.Count == 0)
            return Unknown;
        if (_flow is null)
            return phi.Operands.Select(Max).Max();
        if (_flow.LoopAt(phi.Block) is { } loop)
            return RoundLoop(phi, loop);

        var most = 0u;
        for (var i = 0; i < phi.Operands.Count && most != Unknown; i++)
            most = Math.Max(most, Incoming(phi, i));
        return most;
    }

    private uint Incoming(IrInst phi, int index)
    {
        var from = phi.Block.Preds[index];
        return _flow!.NarrowOnEdge(phi.Operands[index], from, phi.Block, Max(phi.Operands[index], from), Relied, distrusted);
    }

    /// <summary>
    /// The phi at the head of a loop: where it starts, and the most it grows on a way round, times the rounds the verifier walks (it walks as many as the
    /// program makes when the loop's exit test compares an exact counter with a constant). A counter itself is walked.
    /// </summary>
    private uint RoundLoop(IrInst phi, FlowFacts.Loop loop)
    {
        if (loop.Rounds is not { } rounds)
            return Unknown;
        if (_flow!.Counter(phi, loop) is { } counter)
            return FlowFacts.MostOf(counter.Start, counter.Step, rounds);

        ulong start = 0, growth = 0;
        var seen = new Dictionary<IrInst, ulong?>();
        for (var i = 0; i < phi.Operands.Count; i++)
        {
            if (!loop.Blocks.Contains(phi.Block.Preds[i]))
                start = Math.Max(start, Incoming(phi, i));
            else if (Growth(phi.Operands[i], phi, loop, seen) is { } grown)
                growth = Math.Max(growth, grown);
            else
                return Unknown;
        }

        return start >= Unknown ? Unknown : Fits(start + growth * (ulong)rounds);
    }

    /// <summary>How much more than <paramref name="phi"/> a value is at most, when it is the phi with bounded amounts added on the way round the loop.</summary>
    private ulong? Growth(IrInst value, IrInst phi, FlowFacts.Loop loop, Dictionary<IrInst, ulong?> seen)
    {
        if (value == phi)
            return 0;
        if (seen.TryGetValue(value, out var known))
            return known;
        seen[value] = null; // while it is worked out, and for a chain that comes back to itself
        return seen[value] = GrowthOf(value, phi, loop, seen);
    }

    private ulong? GrowthOf(IrInst value, IrInst phi, FlowFacts.Loop loop, Dictionary<IrInst, ulong?> seen)
    {
        if (value.Shape != IrShape.I32 || !loop.Blocks.Contains(value.Block))
            return null;

        switch (value.Op)
        {
            case Op.Binary when value.BinOp == BinOp.Add:
                for (var side = 0; side < 2; side++)
                {
                    // The other side is an amount of its own: if it is made from the phi, asking for it finds the phi still open, and it is unknown.
                    if (Growth(value.Operands[side], phi, loop, seen) is { } below && Operand(value, 1 - side) is var amount && amount != Unknown)
                        return below + amount;
                }

                return null;
            // The ways round meet: the most of them. Not the head of a loop inside this one, which goes round by itself.
            case Op.Phi when value.Block != loop.Header && _flow!.LoopAt(value.Block) is null:
                ulong most = 0;
                foreach (var operand in value.Operands)
                {
                    if (Growth(operand, phi, loop, seen) is not { } one)
                        return null;
                    most = Math.Max(most, one);
                }

                return most;
            default:
                return null;
        }
    }
}
