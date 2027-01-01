using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// A value computed twice is computed once, and a field read twice is loaded once. Both are the same question: is what this instruction would give already
/// in hand, on every way here, with nothing since that could have made it something else? It is answered for every block at once, forward, a block starting
/// with what all the blocks that lead to it agree on.
/// <list type="bullet">
/// <item><b>Arithmetic.</b> Two instructions that do the same operation on the same operands (a sum, a mask, a shift, a conversion, a byte swap) are one.
/// Not a comparison, which the selector wants next to its branch. And a branch that compares a value ends what is in hand of everything computed from that
/// value: the verifier narrows a register at such a branch, so a sum made after it has a bound that the same sum made before it has not, and a program
/// that computes it again after its check may be relying on that.</item>
/// <item><b>Loads.</b> A load finds the value an earlier load of the same bytes found, or the value a store put there, with nothing in between that may
/// have written those bytes: a store, a zeroing, an atomic operation or a <c>TryRead</c> into bytes that may be the same ones. Whether a store may be into
/// the packet is <see cref="PacketWrites"/>'s answer, so that a store to a map value between two reads of a header field does not part them.</item>
/// <item><b>The packet's ends.</b> <c>ctx.Packet</c>, <c>ctx.Data</c> and <c>ctx.DataEnd</c> are loads of the context, and two of them with no call between
/// are the same pointers. One pair then serves every check made through them, which is what the verifier gives the checked range to: all the pointers
/// made from one load.</item>
/// <item><b>Where ways meet.</b> A place that holds one value on one way and another on the other (<c>r.L4 = ip.Protocol</c> in one branch,
/// <c>r.L4 = ip6.Nexthdr</c> in the other) holds, after they meet, whichever the way taken left: a phi of the two, made only if a load then reads it.
/// Round a loop too, where a field added to in every round is the phi of what it was before the loop and what the last round stored.</item>
/// <item><b>What is the same place.</b> A local at an offset; or the same pointer (by what it is computed from) at an offset. Two different pointers may be one
/// place, unless one is into the packet and the other cannot be. A local whose address was handed on may be anywhere a pointer points.</item>
/// <item><b>A call ends it all</b> (of a helper, a kernel function or a function of the program), but what is known of a local whose address was never
/// handed on. A call may write anywhere else; and a value kept for after a call needs one of the four registers a call keeps, or the stack, which costs
/// more than computing or loading it again. For the same reason a value is not taken from before a call that lies between in the order the blocks are
/// written in, even where no way from the one to the other goes through the call: the allocator gives a value one stretch of that order to live in.</item>
/// </list>
/// Only values of 32 and 64 bits: a pointer read back from memory is another pointer to the verifier, with its own checks to pass.
/// </summary>
internal sealed class CommonValues
{
    /// <summary>How many instructions of an expression are looked at to see whether it is computed from a value: past that it is taken to be.</summary>
    private const int Depth = 48;

    private readonly IrFunction _function;
    private readonly PacketWrites _packets;
    private readonly Dictionary<IrInst, int> _number = [];
    private readonly Dictionary<(Op Op, int Sub, long Imm, IrShape Shape, int A, int B, object? Aux), int> _numbers = [];
    private readonly HashSet<IrSlot> _escaped = [];

    /// <summary>How many calls are written before each instruction.</summary>
    private readonly Dictionary<IrInst, int> _callsBefore = [];

    /// <summary>What a place holds where ways that left different values in it meet: a phi that is not in its block until a load reads it.</summary>
    private readonly Dictionary<(IrBlock Block, Place Place), Held> _met = [];
    private readonly Dictionary<IrInst, (IrBlock Block, Place Place)> _meetings = [];
    private readonly HashSet<IrInst> _read = [];
    private Dictionary<IrBlock, State> _atEnd = [];
    private int _next;

    private CommonValues(IrFunction function, PacketWrites packets)
    {
        _function = function;
        _packets = packets;
    }

    /// <returns>Whether anything was changed.</returns>
    internal static bool Run(IrFunction function, PacketWrites packets)
    {
        var any = false;
        // A load found equal makes what is computed from it equal, and that an address: a few rounds settle it.
        for (var round = 0; round < 6; round++)
        {
            if (!Apply(function, new CommonValues(function, packets).InHand()))
                break;
            any = true;
        }

        return any;
    }
    private static bool Apply(IrFunction function, Dictionary<IrInst, IrInst> replace)
    {
        if (replace.Count == 0)
            return false;

        IrInst Final(IrInst value)
        {
            while (replace.TryGetValue(value, out var next))
                value = next;
            return value;
        }

        foreach (var block in function.Blocks)
            block.Insts.RemoveAll(replace.ContainsKey);
        foreach (var inst in function.Instructions)
        {
            for (var i = 0; i < inst.Operands.Count; i++)
                inst.Operands[i] = Final(inst.Operands[i]);
            if (inst.Reuses is { } reused)
                inst.Reuses = Final(reused);
            if (inst.Aux is Analysis.PacketCover cover && replace.ContainsKey(cover.Check))
                inst.Aux = cover with { Check = Final(cover.Check) };
        }

        return true;
    }

    // ------------------------------------------------------------------ numbers

    private static bool IsScalar(IrInst value) => value.Shape is IrShape.I32 or IrShape.I64;

    /// <summary>Whether an instruction only computes, from its operands alone, and is the same value wherever it is computed from the same ones.</summary>
    private static bool Computes(IrInst inst) => inst.Aux is null && inst.Op switch
    {
        Op.Binary or Op.Unary or Op.Convert or Op.Bswap => true,
        _ => false,
    };

    /// <summary>The number of an instruction whose operands have theirs.</summary>
    private int NumberOf(IrInst inst)
    {
        if (_number.TryGetValue(inst, out var known))
            return known;

        int Operand(int index) => index < inst.Operands.Count ? _number.GetValueOrDefault(inst.Operands[index], -1) : -2;
        int number;
        switch (inst.Op)
        {
            case Op.Const when inst.Aux is null:
                number = Shared((inst.Op, 0, inst.Imm, inst.Shape, -2, -2, null));
                break;
            case Op.StackAddr:
                number = Shared((inst.Op, 0, inst.Imm, inst.Shape, -2, -2, inst.Aux));
                break;
            // The same register as what they are made from.
            case Op.Refine or Op.MapValueRef or Op.InnerMap when Operand(0) >= 0:
                number = Operand(0);
                break;
            // What the context holds of the packet, until a call that may move it.
            case Op.PacketOf or Op.PacketData or Op.PacketDataEnd when inst.Reuses is null && inst.Aux is null && inst.Operands.Count == 1 && Operand(0) >= 0:
                number = Shared((inst.Op, inst.Sub, inst.Imm, inst.Shape, Operand(0), -2, null));
                break;
            case Op.PacketRefAt when Operand(0) >= 0 && Operand(1) >= 0:
                number = Shared((inst.Op, 0, inst.Imm, inst.Shape, Operand(0), Operand(1), inst.Aux));
                break;
            case Op.Binary or Op.Unary or Op.Convert or Op.Bswap when inst.Aux is null && inst.Operands.Count <= 2 && Operand(0) >= 0 && Operand(1) != -1:
                var (a, b) = (Operand(0), Operand(1));
                if (inst.Op == Op.Binary && inst.BinOp is BinOp.Add or BinOp.Mul or BinOp.And or BinOp.Or or BinOp.Xor && a > b)
                    (a, b) = (b, a);
                number = Shared((inst.Op, inst.Sub, inst.Imm, inst.Shape, a, b, inst.Kind));
                break;
            default:
                number = _next++;
                break;
        }

        return _number[inst] = number;
    }

    private int Shared((Op, int, long, IrShape, int, int, object?) key)
    {
        if (!_numbers.TryGetValue(key, out var number))
            _numbers[key] = number = _next++;
        return number;
    }

    // ------------------------------------------------------------------ memory

    /// <summary>Bytes of memory: of a local, or at a pointer (by its number).</summary>
    private readonly record struct Place(IrSlot? Slot, int Pointer, long Offset, int Size)
    {
        internal bool Overlaps(Place other) => Offset < other.Offset + other.Size && other.Offset < Offset + Size;
    }

    /// <summary>What a place holds: what <paramref name="Source"/> loaded from it, or the value <paramref name="Source"/> stored to it, as <paramref name="Type"/>.</summary>
    private sealed record Held(IrInst Source, MemType Type, IrInst Root);

    private Place? PlaceOf(IrInst pointer, long offset, int size, out IrInst root)
    {
        root = pointer;
        if (SlotAddress.Of(pointer) is var (slot, at))
            return new Place(slot, 0, at + offset, size);
        while (true)
        {
            if (SlotAddress.IsStep(root))
            {
                offset += root.Operands[1].Imm;
                root = root.Operands[0];
            }
            else if (root.Op is Op.Refine or Op.MapValueRef or Op.InnerMap)
            {
                root = root.Operands[0];
            }
            else
            {
                break;
            }
        }

        return _number.TryGetValue(root, out var number) ? new Place(null, number, offset, size) : null;
    }

    /// <summary>What is in hand at a point: what the places read or written hold, and the computations made, by number.</summary>
    private sealed class State
    {
        internal Dictionary<Place, Held> Places { get; init; } = [];
        internal Dictionary<int, IrInst> Values { get; init; } = [];

        internal State Copy() => new() { Places = new(Places), Values = new(Values) };

        internal bool Same(State other) =>
            Places.Count == other.Places.Count && Values.Count == other.Values.Count
            && Places.All(p => other.Places.TryGetValue(p.Key, out var held) && held == p.Value)
            && Values.All(v => other.Values.TryGetValue(v.Key, out var value) && value == v.Value);
    }

    /// <summary>The instructions that give what is already in hand, each with the value that is.</summary>
    private Dictionary<IrInst, IrInst> InHand()
    {
        foreach (var block in _function.Blocks)
            foreach (var inst in block.Insts)
                NumberOf(inst); // in an order that has operands first, as the blocks are

        var calls = 0;
        foreach (var inst in _function.Instructions)
        {
            _escaped.UnionWith(DeadStores.Escapes(inst));
            _callsBefore[inst] = calls;
            if (inst.Op is Op.CallHelper or Op.Call or Op.CallKfunc or Op.MapLookup or Op.MapUpdate or Op.MapDelete or Op.RingbufReserve or Op.KernelLoad or Op.KernelFieldValue)
                calls++;
        }

        // What is known at the end of each block, to a fixed point: a block starts with what all that lead to it agree on. A block not yet walked says
        // nothing, so that what goes round a loop unchanged is found to.
        var atEnd = _atEnd = new Dictionary<IrBlock, State>();
        bool changed;
        var rounds = 0;
        do
        {
            // What a block ends with is not always less for starting with less (a load that finds nothing is itself what is found next), so the rounds
            // are counted: a function that does not settle is left as it is.
            if (++rounds > 64)
                return [];
            changed = false;
            foreach (var block in _function.Blocks)
            {
                var known = AtStart(block, atEnd);
                foreach (var inst in block.Insts)
                    Step(inst, known, null);
                if (!atEnd.TryGetValue(block, out var before) || !before.Same(known))
                {
                    atEnd[block] = known;
                    changed = true;
                }
            }
        }
        while (changed);

        var replace = new Dictionary<IrInst, IrInst>();
        foreach (var block in _function.Blocks)
        {
            var known = AtStart(block, atEnd);
            foreach (var inst in block.Insts)
                Step(inst, known, replace);
        }

        // The phis that were read, and those they are made of.
        var made = new HashSet<IrInst>();
        foreach (var phi in _read.ToList())
            Make(phi, made);
        return replace;
    }

    /// <summary>Puts a phi of what a place holds on each way into its block.</summary>
    private void Make(IrInst phi, HashSet<IrInst> made)
    {
        if (!made.Add(phi))
            return;
        var (block, place) = _meetings[phi];
        var type = _met[(block, place)].Type;
        foreach (var pred in block.Preds)
        {
            var held = _atEnd[pred].Places[place];
            var value = held.Source.Op == Op.Store ? held.Source.Operands[1] : held.Source;
            if (held.Source.Op == Op.Phi && _meetings.ContainsKey(held.Source))
                Make(held.Source, made);
            if (held.Source.Op == Op.Store && Narrowing(type) is { } kind)
            {
                // What a load would have read of the stored value, computed where the way ends.
                var narrowed = new IrInst(Op.Convert, IrShape.I32) { Sub = (int)kind, Loc = held.Source.Loc, Block = pred };
                narrowed.Operands.Add(value);
                pred.Insts.Insert(pred.Insts.Count - 1, narrowed);
                value = narrowed;
            }

            phi.Operands.Add(value);
        }

        block.Insts.Insert(block.Insts.TakeWhile(i => i.Op == Op.Phi).Count(), phi);
    }

    /// <summary>The conversion that makes of a stored value what a load of <paramref name="type"/> reads back, when the load reads fewer than 32 bits.</summary>
    private static ConvKind? Narrowing(MemType type) => type switch
    {
        MemType.U8 => ConvKind.ZExt8,
        MemType.U16 => ConvKind.ZExt16,
        MemType.S8 => ConvKind.SExt8,
        MemType.S16 => ConvKind.SExt16,
        _ => null,
    };

    /// <summary>
    /// What a place holds at the start of <paramref name="block"/> when the ways into it left different values there: a phi, if every way left a value a load
    /// of one type reads, and none has a call written between where the value is and where the way ends.
    /// </summary>
    private Held? Meeting(IrBlock block, Place place, List<Held> helds)
    {
        var type = helds[0].Type;
        var shape = SlotAddress.SizeOf(type) == 8 ? IrShape.I64 : IrShape.I32;
        for (var i = 0; i < helds.Count; i++)
        {
            var held = helds[i];
            var value = held.Source.Op == Op.Store ? held.Source.Operands[1] : held.Source;
            if (held.Type != type || value.Shape != shape || block.Preds[i].Terminator is not { } end || CallBetween(held.Source, end))
                return null;
        }

        if (!_met.TryGetValue((block, place), out var met))
        {
            var phi = new IrInst(Op.Phi, shape) { Block = block, Loc = block.Insts[0].Loc };
            _callsBefore[phi] = _callsBefore[block.Insts[0]];
            _meetings[phi] = (block, place);
            _met[(block, place)] = met = new Held(phi, type, helds[0].Root);
        }

        return met.Type == type && met.Source.Shape == shape ? met : null;
    }

    private State AtStart(IrBlock block, Dictionary<IrBlock, State> atEnd)
    {
        if (block == _function.Blocks[0])
            return new State();
        var ends = block.Preds.Select(p => atEnd.GetValueOrDefault(p)).ToList();
        var walked = ends.OfType<State>().ToList();
        if (walked.Count == 0)
            return new State();

        var known = walked[0].Copy();
        foreach (var other in walked.Skip(1))
            foreach (var number in known.Values.Keys.Where(n => !other.Values.TryGetValue(n, out var value) || value != known.Values[n]).ToList())
                known.Values.Remove(number);

        foreach (var (place, first) in known.Places.ToList())
        {
            if (walked.Any(w => !w.Places.ContainsKey(place)))
                known.Places.Remove(place);
            else if (walked.Any(w => w.Places[place] != first))
            {
                // Different values on different ways: a phi of them, once every way is known.
                if (walked.Count == ends.Count && Meeting(block, place, [.. walked.Select(w => w.Places[place])]) is { } met)
                    known.Places[place] = met;
                else
                    known.Places.Remove(place);
            }
        }

        return known;
    }
    private void Step(IrInst inst, State state, Dictionary<IrInst, IrInst>? replace)
    {
        var known = state.Places;
        switch (inst.Op)
        {
            // Not what is computed from constants alone: that is a constant, which costs nothing to have twice and a register to have once.
            case Op.Binary or Op.Unary or Op.Convert or Op.Bswap when Computes(inst) && IsScalar(inst) && inst.Operands.All(IsScalar) && inst.Operands.Any(o => o.Op != Op.Const):
            {
                var number = _number[inst];
                if (!state.Values.TryGetValue(number, out var same) || CallBetween(same, inst))
                    state.Values[number] = inst;
                else if (replace is not null && same != inst)
                    replace[inst] = same;
                return;
            }

            case Op.PacketOf or Op.PacketData or Op.PacketDataEnd when inst.Reuses is null && inst.Aux is null && inst.Operands.Count == 1:
            {
                var number = _number[inst];
                if (!state.Values.TryGetValue(number, out var same) || CallBetween(same, inst))
                    state.Values[number] = inst;
                else if (replace is not null && same != inst)
                    replace[inst] = same;
                return;
            }

            // The verifier narrows the registers a branch compares, so what was computed from them before is not what the same computation gives after.
            case Op.Branch or Op.Switch:
            {
                var compared = inst.Operands[0].Op == Op.Compare ? inst.Operands[0].Operands : [inst.Operands[0]];
                foreach (var value in compared.Where(IsScalar))
                    foreach (var number in state.Values.Where(v => v.Value != value && ComputedFrom(v.Value, value, Depth) != false).Select(v => v.Key).ToList())
                        state.Values.Remove(number);
                return;
            }

            case Op.Load when inst.Aux is null:
            {
                if (!IsScalar(inst) || PlaceOf(inst.Operands[0], inst.Imm, SlotAddress.SizeOf(inst.MemType), out var root) is not { } place)
                    return;
                if (known.TryGetValue(place, out var held) && !CallBetween(held.Source, inst) && Found(inst, held) is { } found)
                {
                    if (replace is null)
                        return;
                    if (found.Convert is { } kind)
                    {
                        // The bytes that were stored, read back: the stored value narrowed as the load narrows what it reads.
                        inst.Op = Op.Convert;
                        inst.Sub = (int)kind;
                        inst.Imm = 0;
                        inst.Operands.Clear();
                        inst.Operands.Add(found.Value);
                    }
                    else
                    {
                        replace[inst] = found.Value;
                    }

                    if (found.Value.Op == Op.Phi && _meetings.ContainsKey(found.Value))
                        _read.Add(found.Value);
                    return;
                }

                known[place] = new Held(inst, inst.MemType, root);
                return;
            }

            case Op.Store when inst.Aux is null:
            {
                var size = SlotAddress.SizeOf(inst.MemType);
                var written = PlaceOf(inst.Operands[0], inst.Imm, size, out var root);
                Forget(known, written, inst.Operands[0]);
                if (written is { } place && IsScalar(inst.Operands[1]))
                    known[place] = new Held(inst, inst.MemType, root);
                return;
            }

            case Op.AtomicAdd:
                Forget(known, PlaceOf(inst.Operands[0], inst.Imm, SlotAddress.SizeOf(inst.MemType), out _), inst.Operands[0]);
                return;
            case Op.PacketTryRead:
                Forget(known, PlaceOf(inst.Operands[2], 0, (int)inst.Imm, out _), inst.Operands[2]);
                return;

            // These write nothing.
            case Op.Const or Op.Undef or Op.Param or Op.Phi or Op.Binary or Op.Unary or Op.Convert or Op.Compare or Op.Bswap or Op.StackAddr or Op.GlobalAddr
                or Op.KsymAddr or Op.FuncAddr or Op.KernelTypeId or Op.LocalTypeId or Op.Load or Op.Refine or Op.PacketOf or Op.PacketData or Op.PacketDataEnd
                or Op.PacketHas or Op.PacketRefAt or Op.MapRef or Op.MapValueRef or Op.InnerMap or Op.KernelFieldAddr
                or Op.Jump or Op.Return or Op.Unreachable:
                return;

            // A call, or anything else that may write: only a local nobody was given the address of is still what it was. (A zeroing or a special store of
            // one is a write to it all the same.)
            default:
                var local = inst.Op is Op.Store or Op.MemZero && inst.Operands.Count > 0 ? SlotAddress.Of(inst.Operands[0])?.Slot : null;
                foreach (var place in known.Keys.Where(p => p.Slot is null || _escaped.Contains(p.Slot) || p.Slot == local).ToList())
                    known.Remove(place);
                if (inst.Op is not (Op.Store or Op.MemZero))
                    state.Values.Clear();
                return;
        }
    }

    /// <summary>Whether a call is written between two instructions, the first of which is written first.</summary>
    private bool CallBetween(IrInst earlier, IrInst later) => _callsBefore[earlier] != _callsBefore[later];

    /// <summary>
    /// Whether <paramref name="value"/> is computed from <paramref name="from"/>, through computations only. Null when the expression is larger than is
    /// looked through. Each instruction of it is looked at once: a chain where every step uses the one before twice (<c>h ^= h >> 7</c>, over and over) has
    /// as many ways down it as two to the power of its length.
    /// </summary>
    private static bool? ComputedFrom(IrInst value, IrInst from, int most)
    {
        if (!Computes(value))
            return false;
        var seen = new HashSet<IrInst> { value };
        var work = new Stack<IrInst>([value]);
        while (work.Count > 0)
        {
            foreach (var operand in work.Pop().Operands)
            {
                if (operand == from)
                    return true;
                if (!Computes(operand) || !seen.Add(operand))
                    continue;
                if (seen.Count > most)
                    return null;
                work.Push(operand);
            }
        }

        return false;
    }
    /// <summary>The value a load finds in what is known of its place, and the conversion to read it through when it was stored wider than it is read back.</summary>
    private static (IrInst Value, ConvKind? Convert)? Found(IrInst load, Held held)
    {
        if (held.Source.Op is Op.Load or Op.Phi)
            return held.Type == load.MemType && held.Source.Shape == load.Shape ? (held.Source, null) : null;

        var value = held.Source.Operands[1];
        if (SlotAddress.SizeOf(held.Type) != SlotAddress.SizeOf(load.MemType))
            return null;
        return load.MemType switch
        {
            MemType.U8 when value.Shape == IrShape.I32 && load.Shape == IrShape.I32 => (value, ConvKind.ZExt8),
            MemType.U16 when value.Shape == IrShape.I32 && load.Shape == IrShape.I32 => (value, ConvKind.ZExt16),
            MemType.S8 when value.Shape == IrShape.I32 && load.Shape == IrShape.I32 => (value, ConvKind.SExt8),
            MemType.S16 when value.Shape == IrShape.I32 && load.Shape == IrShape.I32 => (value, ConvKind.SExt16),
            MemType.U32 or MemType.S32 when value.Shape == IrShape.I32 && load.Shape == IrShape.I32 => (value, null),
            _ when SlotAddress.SizeOf(load.MemType) == 8 && value.Shape == IrShape.I64 && load.Shape == IrShape.I64 => (value, null),
            _ => null,
        };
    }

    /// <summary>Drops what is known of every place a write to <paramref name="written"/> (through <paramref name="pointer"/>) may have changed.</summary>
    private void Forget(Dictionary<Place, Held> known, Place? written, IrInst pointer)
    {
        bool? intoPacket = null;
        bool MayBeIntoPacket() => intoPacket ??= _packets.MayPointIntoPacket(_function, pointer);

        foreach (var (place, held) in known.ToList())
        {
            bool same;
            if (written is not { } target)
                same = true; // nothing is known of where it writes
            else if (place.Slot is not null && target.Slot is not null)
                same = place.Slot == target.Slot && place.Overlaps(target);
            else if (place.Slot is not null)
                same = _escaped.Contains(place.Slot);
            else if (target.Slot is not null)
                same = _escaped.Contains(target.Slot);
            else if (place.Pointer == target.Pointer)
                same = place.Overlaps(target);
            // Two pointers: one place, for all that is known, unless one is into the packet and the other cannot be.
            else if (held.Root.Op == Op.PacketRefAt)
                same = MayBeIntoPacket();
            else if (pointer.Op == Op.PacketRefAt || SlotAddress.IsStep(pointer) && Root(pointer).Op == Op.PacketRefAt)
                same = _packets.MayPointIntoPacket(_function, held.Root);
            else
                same = true;

            if (same)
                known.Remove(place);
        }
    }

    private static IrInst Root(IrInst pointer)
    {
        while (SlotAddress.IsStep(pointer) || pointer.Op is Op.Refine or Op.MapValueRef or Op.InnerMap)
            pointer = pointer.Operands[0];
        return pointer;
    }
}
