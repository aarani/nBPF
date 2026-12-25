using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// What a <c>Packet.RefAt</c> is covered by when its offset is not a constant: the <c>Has</c> (or <c>TryRead</c>) that checked it, and how far past that check's
/// pointer it is. The backend has to use that pointer: the verifier knows the range of the pointer the check compared, not of one built again from the same number.
/// </summary>
internal sealed record PacketCover(IrInst Check, long Delta);

/// <summary>
/// Proves that every access to packet memory is inside the packet on the path to it, the way the verifier will, so that what it would refuse is an error at
/// the C# line. <para>The verifier learns a packet pointer's range only from a comparison with <c>data_end</c>, and for a pointer made with a variable offset, only
/// for that pointer (and the ones made from it with constants). And what it learns belongs to the registers that hold the pointer when the comparison runs: a
/// <c>ctx.Data</c> or <c>ctx.Packet</c> loaded afterwards is unchecked. So this keeps, at each point of a function: for every pointer and cursor loaded from the
/// context (or passed in), how many bytes from the start of the packet have been checked of it (which every pointer made from it with constant offsets may use),
/// how many from each other checked pointer, and which pointers were taken before a helper that may move the packet. A <c>Has</c> or <c>TryRead</c> that succeeded
/// checks; so does a comparison of a raw pointer with <c>DataEnd</c>.</para>
/// <para>A load after a check, of a field that was already loaded on every path to it, is given that earlier load's register (<see cref="IrInst.Reuses"/>)
/// instead of reading the context again, so that <c>if (ctx.Data + 14 > ctx.DataEnd) return; var data = ctx.Data;</c> uses what it checked.</para>
/// <para>Reported: a <c>RefAt</c> that no check covers (<see cref="DiagnosticCodes.UncheckedRefAt"/>), an access through a raw pointer that is not proved
/// (<see cref="DiagnosticCodes.UncheckedPacketAccess"/>), pointer arithmetic the verifier refuses (<see cref="DiagnosticCodes.BadPacketArithmetic"/>), and a
/// pointer or cursor used after a helper moved the packet (<see cref="DiagnosticCodes.StalePacketPointer"/>). What it cannot follow (a pointer read back from
/// memory, one that may be of the stack or the packet) it says nothing about: the verifier is still the last word.</para>
/// <para>The metadata before the packet (<c>ctx.DataMeta</c>, <c>ctx.Metadata</c>) is bytes of its own, which end where the packet starts: a pointer into it is
/// compared with <c>Data</c>, and what one of the two has checked says nothing of the other.</para>
/// </summary>
internal static class PacketBounds
{
    /// <summary>The verifier's limit on a packet offset (MAX_PACKET_OFF): a check on a pointer beyond it teaches it nothing.</summary>
    internal const long MaxPacketOffset = 0xFFFF;

    /// <summary>The verifier's limit on the scalar added to a packet pointer (BPF_MAX_VAR_OFF).</summary>
    private const long MaxVariableOffset = 1L << 29;

    private const long Unbounded = long.MaxValue / 4;

    /// <summary>The start of the packet, as the base of the pointers made from a loaded one.</summary>
    private static readonly IrInst PacketStart = new(Op.Undef, IrShape.Ptr);

    /// <summary>The start of the metadata before the packet, as the base of the pointers into it.</summary>
    private static readonly IrInst MetadataStart = new(Op.Undef, IrShape.Ptr);

    /// <summary>Analyses functions in call order, callers before what they call. With <paramref name="report"/> false nothing is reported, but each <c>RefAt</c> is still given what covers it.</summary>
    internal static void Run(IReadOnlyList<IrFunction> callersFirst, DiagnosticBag diagnostics, bool report)
    {
        // A function moves the packet if it calls a helper that does, or a function that does.
        var moves = new HashSet<IrFunction>();
        foreach (var function in Enumerable.Reverse(callersFirst))
        {
            if (function.Instructions.Any(i => Moves(i, moves)))
                moves.Add(function);
        }

        var entries = new Dictionary<IrFunction, Entry>();
        foreach (var function in callersFirst)
        {
            if (function.Instructions.Any(i => i.Op is Op.PacketData or Op.PacketDataEnd or Op.PacketOf or Op.PacketHas or Op.PacketTryRead or Op.PacketRefAt
                    || i is { Shape: IrShape.Packet } || i is { Shape: IrShape.Ptr, Kind: PtrKind.Packet or PtrKind.PacketEnd } || i.Op is Op.Call or Op.FuncAddr))
                new Analysis(function, moves, entries.GetValueOrDefault(function), report ? diagnostics : null).Run(entries);
        }
    }

    /// <summary>The kfuncs that change the packet, as the helpers of <see cref="HelperTable.ChangesPacket"/> do. Nothing in the kernel's BTF says which these are.</summary>
    private static readonly HashSet<string> KfuncsThatChangePacket = ["bpf_xdp_pull_data"];

    private static bool Moves(IrInst inst, HashSet<IrFunction> moves) =>
        (inst.Op == Op.CallHelper && inst.Aux is string helper && HelperTable.ChangesPacket.Contains(helper))
        || (inst.Op == Op.CallKfunc && inst.Aux is KfuncCall kfunc && KfuncsThatChangePacket.Contains(kfunc.Name))
        || (inst.Op is Op.Call or Op.FuncAddr && inst.Aux is IrFunction callee && moves.Contains(callee)); // a callback the helper runs moves it too

    /// <summary>What every call of a function passes: the least checked after each pointer parameter, and from the start of what each cursor parameter is over.</summary>
    private sealed class Entry
    {
        internal Dictionary<int, long> Parameters { get; } = [];

        /// <summary>Whether some call comes after a check.</summary>
        internal bool Checked { get; set; }

        /// <summary>The parameters that every call gives a pointer or a cursor into the metadata.</summary>
        internal HashSet<int> Metadata { get; } = [];

        /// <summary>The parameters that every call gives the start of the packet (<c>ctx.Data</c>), which pointers into the metadata are compared with.</summary>
        internal HashSet<int> PacketStarts { get; } = [];
    }

    private sealed class State
    {
        /// <summary>
        /// For every load of a packet pointer or cursor, and every cursor passed in or merged: the bytes known to be there from the start of the packet (of the
        /// metadata, for one into the metadata) in the register that holds it.
        /// </summary>
        internal Dictionary<IrInst, long> Roots = [];

        /// <summary>Bytes known to be there after a checked pointer: a raw pointer's instruction, or the <c>Has</c> with a variable offset.</summary>
        internal Dictionary<IrInst, long> Bytes = [];

        /// <summary>Pointers and cursors taken before a helper moved the packet.</summary>
        internal HashSet<IrInst> Stale = [];

        /// <summary>The load of each field of the context that every path to here has made, and no helper has moved the packet since.</summary>
        internal Dictionary<(IrInst Context, long Offset), IrInst> Loads = [];

        /// <summary>Whether a comparison with the end has run on some path, which is when a new load stops being as good as an old one.</summary>
        internal bool Checked;

        internal State Copy() => new() { Roots = new(Roots), Bytes = new(Bytes), Stale = [.. Stale], Loads = new(Loads), Checked = Checked };

        /// <summary>What holds on either of two paths: the least of what was checked, and whatever either made stale.</summary>
        internal void Meet(State other)
        {
            // What only one path loaded cannot be used after the two meet, except as that path's side of a merge.
            foreach (var (root, known) in other.Roots)
                Roots[root] = Roots.TryGetValue(root, out var mine) ? Math.Min(mine, known) : known;
            foreach (var key in Bytes.Keys.ToList())
            {
                if (other.Bytes.TryGetValue(key, out var checkedThere))
                    Bytes[key] = Math.Min(Bytes[key], checkedThere);
                else
                    Bytes.Remove(key);
            }

            foreach (var (field, load) in Loads.ToList())
            {
                if (!other.Loads.TryGetValue(field, out var there) || there != load)
                    Loads.Remove(field);
            }

            Stale.UnionWith(other.Stale);
            Checked |= other.Checked;
        }

        internal bool Same(State other) =>
            Checked == other.Checked && Stale.SetEquals(other.Stale) && Same(Roots, other.Roots) && Same(Bytes, other.Bytes)
            && Loads.Count == other.Loads.Count && Loads.All(p => other.Loads.TryGetValue(p.Key, out var v) && v == p.Value);

        private static bool Same(Dictionary<IrInst, long> a, Dictionary<IrInst, long> b) =>
            a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var v) && v == p.Value);
    }

    private sealed class Analysis
    {
        private readonly IrFunction _function;
        private readonly HashSet<IrFunction> _moves;
        private readonly Entry? _entry;
        private readonly DiagnosticBag? _diagnostics;
        private readonly FunctionLoops _ranges;
        private readonly Dictionary<IrBlock, State> _out = [];
        private readonly List<IrInst> _roots;

        /// <summary>The pointers and cursors there are when each check runs, which are those it says something of.</summary>
        private readonly Dictionary<IrInst, HashSet<IrInst>> _heldAt = [];

        /// <summary>The loads made after a check with no earlier load to take the register of, for what a message says of them.</summary>
        private readonly HashSet<IrInst> _late = [];

        internal Analysis(IrFunction function, HashSet<IrFunction> moves, Entry? entry, DiagnosticBag? diagnostics)
        {
            _function = function;
            _moves = moves;
            _entry = entry;
            _diagnostics = diagnostics;
            _ranges = new FunctionLoops(function, new DiagnosticBag()); // for the ranges; what it says about loops is the loop check's to say
            _roots = function.Instructions.Where(IsRoot).ToList();
        }

        private static bool IsRoot(IrInst i) =>
            i.Op is Op.PacketData or Op.PacketDataEnd or Op.PacketOf or Op.PacketRefAt || (i.Op == Op.Param && (i.Shape == IrShape.Packet || i.Kind is PtrKind.Packet or PtrKind.PacketEnd));

        internal void Run(Dictionary<IrFunction, Entry> entries)
        {
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var block in _function.Blocks)
                {
                    var state = In(block);
                    if (state is null)
                        continue;
                    foreach (var inst in block.Insts)
                        Transfer(inst, state);
                    if (!_out.TryGetValue(block, out var before) || !before.Same(state))
                    {
                        _out[block] = state;
                        changed = true;
                    }
                }
            }

            // The facts are settled: say what is wrong, give every RefAt its check, and tell the callees what they are given.
            foreach (var block in _function.Blocks)
            {
                if (In(block) is not { } state)
                    continue;
                foreach (var inst in block.Insts)
                {
                    Check(inst, state);
                    if (inst is { Op: Op.Call, Aux: IrFunction callee })
                        Pass(callee, inst, state, entries);
                    // With nothing checked a new load is as good as an old one, and costs no register kept across what is between them.
                    if (FieldOf(inst) is { } field && state.Checked && state.Loads.TryGetValue(field, out var earlier) && earlier != inst)
                        inst.Reuses = earlier;
                    Transfer(inst, state);
                }
            }
        }

        private State? In(IrBlock block)
        {
            if (block == _function.Entry)
            {
                var first = new State { Checked = _entry?.Checked ?? false };
                foreach (var parameter in _function.Instructions.Where(i => i.Op == Op.Param && (i.Shape == IrShape.Packet || i.Kind == PtrKind.Packet)))
                {
                    var passed = _entry?.Parameters.GetValueOrDefault((int)parameter.Imm) ?? 0;
                    (parameter.Shape == IrShape.Packet ? first.Roots : first.Bytes)[parameter] = passed;
                }

                return first;
            }

            State? result = null;
            foreach (var pred in block.Preds.Distinct())
            {
                if (Edge(pred, block) is not { } edge)
                    continue;
                if (result is null)
                    result = edge;
                else
                    result.Meet(edge);
            }

            return result;
        }

        /// <summary>What holds where control goes from <paramref name="pred"/> to <paramref name="block"/>; null until the predecessor has been looked at.</summary>
        private State? Edge(IrBlock pred, IrBlock block, HashSet<IrInst>? seen = null)
        {
            if (!_out.TryGetValue(pred, out var left))
                return null;
            var state = left.Copy();
            if (pred.Terminator is { Op: Op.Branch } branch && branch.Targets[0] != branch.Targets[1])
                Learn(state, branch.Operands[0], branch.Targets[0] == block, pred, seen ?? []);

            // A merged cursor is a register of its own, holding what this edge gives it.
            var from = block.Preds.IndexOf(pred);
            var merged = block.Insts.TakeWhile(i => i.Op == Op.Phi).Where(p => p.Shape == IrShape.Packet)
                .Select(p => (Phi: p, Given: p.Operands[from], Known: state.Roots.GetValueOrDefault(p.Operands[from]))).ToList();
            foreach (var (phi, given, known) in merged)
            {
                if (given.Op == Op.Undef)
                    state.Roots.Remove(phi); // never used where this is what it holds
                else
                    state.Roots[phi] = known;
            }

            return state;
        }

        // ------------------------------------------------------------------ what a condition says

        /// <summary>Adds to <paramref name="state"/> what <paramref name="condition"/> being true (or false) says has been checked.</summary>
        private void Learn(State state, IrInst condition, bool truth, IrBlock at, HashSet<IrInst> seen)
        {
            switch (condition.Op)
            {
                case Op.PacketHas or Op.PacketTryRead when truth:
                    Checked(state, condition);
                    break;
                case Op.Compare when condition.CmpOp is CmpOp.Eq or CmpOp.Ne && Constant(condition.Operands[1]) == 0:
                    Learn(state, condition.Operands[0], condition.CmpOp == CmpOp.Ne ? truth : !truth, at, seen);
                    break;
                case Op.Compare:
                    Compared(state, condition, truth);
                    break;
                case Op.Binary when condition.BinOp == BinOp.And && truth && IsBool(condition.Operands[0]) && IsBool(condition.Operands[1]):
                case Op.Binary when condition.BinOp == BinOp.Or && !truth && IsBool(condition.Operands[0]) && IsBool(condition.Operands[1]):
                    Learn(state, condition.Operands[0], truth, at, seen);
                    Learn(state, condition.Operands[1], truth, at, seen);
                    break;
                case Op.Phi when condition.Block == at && !at.Insts.Any(i => Moves(i, _moves)) && seen.Add(condition):
                {
                    // `ok = a && b; if (ok)`: whichever way the value became what it is, what was checked on all of those ways.
                    State? common = null;
                    for (var i = 0; i < condition.Operands.Count; i++)
                    {
                        var operand = condition.Operands[i];
                        if (Constant(operand) is { } value && value != 0 != truth)
                            continue;
                        if (Edge(at.Preds[i], at, seen) is not { } came) // the same `seen`: a condition is followed once, or a loop of them would not end
                            continue;
                        if (Constant(operand) is null)
                            Learn(came, operand, truth, at.Preds[i], seen);
                        if (common is null)
                            common = came;
                        else
                            common.Meet(came);
                    }

                    if (common is null)
                        break;
                    foreach (var (root, bytes) in common.Roots)
                        if (state.Roots.TryGetValue(root, out var here))
                            state.Roots[root] = Math.Max(here, bytes);
                    foreach (var (key, bytes) in common.Bytes)
                        state.Bytes[key] = Math.Max(state.Bytes.GetValueOrDefault(key), bytes);
                    break;
                }
            }
        }

        private static bool IsBool(IrInst value) => value.Op is Op.Compare or Op.PacketHas or Op.PacketTryRead;

        /// <summary>A <c>Has</c> or <c>TryRead</c> that succeeded.</summary>
        private void Checked(State state, IrInst check)
        {
            if (Stale(state, check.Operands[0]))
                return;
            var (variable, constant) = Offset(check.Operands[1]);
            if (variable is not null)
                state.Bytes[check] = Math.Max(state.Bytes.GetValueOrDefault(check), check.Imm);
            else if (constant >= 0 && constant + check.Imm <= MaxPacketOffset)
                FromStart(state, check, Metadata(check.Operands[0]), constant + check.Imm);
        }

        /// <summary>How many bytes are known to be there after a pointer's base: in the register it is made from the start of, or after a checked pointer.</summary>
        private static long Known(State state, (IrInst Base, IrInst? Root, long Offset) pointer) =>
            pointer.Root is { } root ? state.Roots.GetValueOrDefault(root) : state.Bytes.GetValueOrDefault(pointer.Base);

        /// <summary>
        /// A check at a constant offset from the start: the verifier gives the range to every register there is then that holds a pointer at such an offset.
        /// </summary>
        private void FromStart(State state, IrInst check, bool metadata, long bytes)
        {
            if (!_heldAt.TryGetValue(check, out var held))
                return;
            foreach (var (root, known) in state.Roots.ToList())
                if (held.Contains(root) && Metadata(root) == metadata)
                    state.Roots[root] = Math.Max(known, bytes);
        }

        /// <summary>Whether a pointer or a cursor is into the metadata before the packet: all of what it is made from is.</summary>
        private bool Metadata(IrInst value)
        {
            var roots = Roots(value).ToList();
            return roots.Count > 0 && roots.All(root => root.Op switch
            {
                Op.PacketRefAt => Metadata(root.Operands[0]),
                Op.Param => _entry?.Metadata.Contains((int)root.Imm) == true,
                _ => root.Aux is PacketMetadata,
            });
        }

        /// <summary>Whether a pointer is <c>ctx.Data</c> itself, the only one the verifier learns about the metadata from.</summary>
        private bool IsPacketStart(IrInst pointer) =>
            Is(pointer, PtrKind.Packet) && !Metadata(pointer)
            && (pointer.Op == Op.Param ? _entry?.PacketStarts.Contains((int)pointer.Imm) == true : Raw(pointer) is var (from, _, offset) && from == PacketStart && offset == 0);

        /// <summary>Whether comparing <paramref name="pointer"/> with <paramref name="end"/> says where the pointer is: <c>DataEnd</c> ends the packet, its start the metadata.</summary>
        private bool Ends(IrInst end, IrInst pointer) => Is(pointer, PtrKind.Packet) && (Metadata(pointer) ? IsPacketStart(end) : Is(end, PtrKind.PacketEnd));

        /// <summary>
        /// A comparison of a packet pointer with <c>data_end</c>, or of a metadata pointer with <c>data</c>: the pointer is at most the end where it is true, so the
        /// bytes before it are there.
        /// </summary>
        private void Compared(State state, IrInst compare, bool truth)
        {
            var (left, right) = (compare.Operands[0], compare.Operands[1]);
            var op = compare.CmpOp;
            if (Ends(left, right))
                (left, right, op) = (right, left, op switch { CmpOp.Ult => CmpOp.Ugt, CmpOp.Ugt => CmpOp.Ult, CmpOp.Ule => CmpOp.Uge, CmpOp.Uge => CmpOp.Ule, _ => op });
            if (!Ends(right, left) || Stale(state, left) || Stale(state, right) || Decompose(left) is not { } pointer)
                return;
            if (!truth)
                op = op switch { CmpOp.Ult => CmpOp.Uge, CmpOp.Uge => CmpOp.Ult, CmpOp.Ule => CmpOp.Ugt, CmpOp.Ugt => CmpOp.Ule, _ => op };

            // p < end says one byte more than p is inside; p <= end says up to p.
            var upTo = op switch { CmpOp.Ult => pointer.Offset + 1, CmpOp.Ule => pointer.Offset, _ => -1 };
            if (upTo < 0 || Highest(pointer.Base) + upTo > MaxPacketOffset)
                return;
            if (pointer.Root is not null)
                FromStart(state, compare, pointer.Base == MetadataStart, upTo);
            else
                state.Bytes[pointer.Base] = Math.Max(state.Bytes.GetValueOrDefault(pointer.Base), upTo);
        }

        private static bool Is(IrInst value, PtrKind kind) => value.Shape == IrShape.Ptr && value.Kind == kind;

        // ------------------------------------------------------------------ pointers and offsets

        /// <summary>The value of an expression made of constants, as <c>p + sizeof(T)</c> and <c>((ushort*)p)[3]</c> are.</summary>
        private static long? Constant(IrInst value, int depth = 0) => depth > 16 ? null : value.Op switch
        {
            Op.Const => value.Shape == IrShape.I32 ? (int)value.Imm : value.Imm,
            Op.Convert when value.ConvKind is ConvKind.SExt64 or ConvKind.ToI32 => Constant(value.Operands[0], depth + 1),
            Op.Convert when value.ConvKind == ConvKind.ZExt64 => Constant(value.Operands[0], depth + 1) is { } inner ? (uint)inner : null,
            Op.Binary when Constant(value.Operands[0], depth + 1) is { } a && Constant(value.Operands[1], depth + 1) is { } b => value.BinOp switch
            {
                BinOp.Add => a + b,
                BinOp.Sub => a - b,
                BinOp.Mul => a * b,
                BinOp.Shl => a << (int)b,
                _ => null,
            },
            _ => null,
        };

        /// <summary>A cursor offset as a variable part (null when there is none) and a constant.</summary>
        private static (IrInst? Variable, long Constant) Offset(IrInst offset)
        {
            if (Constant(offset) is { } constant)
                return (null, constant);
            if (offset is { Op: Op.Binary, BinOp: BinOp.Add })
            {
                if (Constant(offset.Operands[1]) is { } right)
                    return Offset(offset.Operands[0]) is var (variable, inner) ? (variable, inner + right) : (offset, 0);
                if (Constant(offset.Operands[0]) is { } left)
                    return Offset(offset.Operands[1]) is var (variable, inner) ? (variable, inner + left) : (offset, 0);
            }

            return (offset, 0);
        }

        /// <summary>
        /// A packet pointer as a base (<see cref="PacketBounds.PacketStart"/> or <see cref="PacketBounds.MetadataStart"/> with the load or cursor it is made from,
        /// else a pointer the verifier gives an identity of its own) and a constant offset from it.
        /// </summary>
        private (IrInst Base, IrInst? Root, long Offset)? Decompose(IrInst pointer)
        {
            switch (pointer.Op)
            {
                case Op.PacketData:
                    return (Metadata(pointer) ? MetadataStart : PacketStart, pointer, 0);
                case Op.Refine:
                    return Decompose(pointer.Operands[0]);
                case Op.Binary when pointer.Shape == IrShape.Ptr && pointer.BinOp is BinOp.Add or BinOp.Sub:
                {
                    var (from, by) = pointer.Operands[0].Shape == IrShape.Ptr ? (pointer.Operands[0], pointer.Operands[1]) : (pointer.Operands[1], pointer.Operands[0]);
                    if (Constant(by) is not { } step)
                        return (pointer, null, 0);
                    return Decompose(from) is { } start ? (start.Base, start.Root, start.Offset + (pointer.BinOp == BinOp.Add ? step : -step)) : null;
                }

                case Op.PacketRefAt:
                {
                    var (variable, constant) = Offset(pointer.Operands[1]);
                    if (variable is null)
                        return (Metadata(pointer) ? MetadataStart : PacketStart, pointer.Operands[0], constant);
                    return pointer.Aux is PacketCover cover ? (cover.Check, null, cover.Delta) : null;
                }

                case Op.Phi or Op.Param:
                    return (pointer, null, 0);
                default:
                    return null;
            }
        }

        /// <summary>The most the variable part of a base pointer can be.</summary>
        private long Highest(IrInst pointer, HashSet<IrInst>? seen = null)
        {
            seen ??= [];
            if (!seen.Add(pointer))
                return 0; // a loop that moves a pointer by constants: the variable part does not grow

            switch (pointer.Op)
            {
                case Op.Phi:
                    return pointer.Operands.Select(o => Raw(o) is { } raw ? Highest(raw.Base, seen) + Math.Max(0, raw.Offset) : Unbounded).DefaultIfEmpty(0).Max();
                case Op.Binary:
                {
                    var (from, by) = pointer.Operands[0].Shape == IrShape.Ptr ? (pointer.Operands[0], pointer.Operands[1]) : (pointer.Operands[1], pointer.Operands[0]);
                    var (low, high) = _ranges.RangeAt(by, pointer.Block, 8);
                    if (pointer.BinOp != BinOp.Add || low < 0 || high > MaxPacketOffset || Raw(from) is not { } start)
                        return Unbounded;
                    return Highest(start.Base, seen) + Math.Max(0, start.Offset) + high;
                }

                default:
                    return 0;
            }
        }

        private (IrInst Base, IrInst? Root, long Offset)? Raw(IrInst pointer) => Decompose(pointer);

        /// <summary>The pointers and cursors a value is made from.</summary>
        private IEnumerable<IrInst> Roots(IrInst value)
        {
            var seen = new HashSet<IrInst>();
            var work = new Stack<IrInst>([value]);
            while (work.Count > 0)
            {
                var next = work.Pop();
                if (!seen.Add(next))
                    continue;
                if (IsRoot(next))
                    yield return next;
                else if (next.Op is Op.Phi or Op.Refine || (next.Op == Op.Binary && next.Shape == IrShape.Ptr))
                    foreach (var operand in next.Operands)
                        work.Push(operand);
            }
        }

        private bool Stale(State state, IrInst value) => Roots(value).Any(state.Stale.Contains);

        // ------------------------------------------------------------------ instructions

        /// <summary>The field of the context that holds the pointer a load gives: of a cursor's two, the pointer is the first.</summary>
        private static (IrInst Context, long Offset)? FieldOf(IrInst inst) =>
            inst.Op is Op.PacketData or Op.PacketOf ? (inst.Operands[0], inst.Imm) : null;

        private void Transfer(IrInst inst, State state)
        {
            if (IsRoot(inst))
                state.Stale.Remove(inst);
            if (FieldOf(inst) is { } field)
            {
                // Loaded again with the earlier load still there: its register, if it is reused, and else one that nothing has been checked of.
                if (state.Loads.TryGetValue(field, out var earlier) && earlier != inst)
                    state.Roots[inst] = state.Roots.GetValueOrDefault(earlier);
                else
                {
                    (state.Roots[inst], state.Loads[field]) = (0, inst);
                    if (state.Checked)
                        _late.Add(inst);
                }
            }

            if (inst.Op is Op.PacketHas or Op.PacketTryRead
                || inst.Op == Op.Compare && (Ends(inst.Operands[0], inst.Operands[1]) || Ends(inst.Operands[1], inst.Operands[0])))
            {
                _heldAt[inst] = [.. state.Roots.Keys];
                state.Checked = true;
            }

            if (!Moves(inst, _moves))
                return;
            state.Roots.Clear();
            state.Bytes.Clear();
            state.Loads.Clear();
            state.Checked = false;
            state.Stale.UnionWith(_roots);
        }

        private void Check(IrInst inst, State state)
        {
            switch (inst.Op)
            {
                case Op.PacketHas or Op.PacketTryRead:
                    Current(inst, inst.Operands[0], state);
                    break;
                case Op.PacketRefAt:
                    if (Current(inst, inst.Operands[0], state))
                        RefAt(inst, state);
                    break;
                case Op.Load:
                    Access(inst, inst.Operands[0], inst.Imm, SizeOf(inst.MemType), state, "reads");
                    break;
                case Op.Store:
                    Access(inst, inst.Operands[0], inst.Imm, SizeOf(inst.MemType), state, "writes");
                    break;
                case Op.AtomicAdd:
                    Access(inst, inst.Operands[0], 0, SizeOf(inst.MemType), state, "writes");
                    break;
                case Op.MemZero:
                    Access(inst, inst.Operands[0], 0, inst.Imm, state, "writes");
                    break;
                case Op.Binary when inst.Shape == IrShape.Ptr && inst.BinOp is BinOp.Add or BinOp.Sub:
                    Arithmetic(inst);
                    break;

                // Memory given to a helper, which the verifier checks as it does a load: a ref or in argument, a map's key or value.
                case Op.CallHelper or Op.CallKfunc when inst.Buffers is { } buffers:
                    foreach (var (operand, size) in buffers)
                        Access(inst, inst.Operands[operand], 0, size, state, "hands a helper");
                    break;
                case Op.MapLookup or Op.MapUpdate or Op.MapDelete when (inst.Operands[0].Aux ?? inst.Aux) is MapInfo map:
                    if (TypeLayouts.Of(map.Key, out _) is { } key)
                        Access(inst, inst.Operands[1], 0, key.Size, state, "hands a helper");
                    if (inst.Op == Op.MapUpdate && TypeLayouts.Of(map.Value, out _) is { } value)
                        Access(inst, inst.Operands[2], 0, value.Size, state, "hands a helper");
                    break;
                case Op.Call:
                    foreach (var argument in inst.Operands)
                        if (argument.Shape == IrShape.Packet || argument is { Shape: IrShape.Ptr, Kind: PtrKind.Packet or PtrKind.PacketEnd })
                            Current(inst, argument, state);
                    break;
            }
        }

        private static int SizeOf(MemType type) => type switch
        {
            MemType.U8 or MemType.S8 => 1,
            MemType.U16 or MemType.S16 => 2,
            MemType.U32 or MemType.S32 => 4,
            _ => 8,
        };

        private bool Current(IrInst use, IrInst value, State state)
        {
            if (!Stale(state, value))
                return true;
            Error(DiagnosticCodes.StalePacketPointer,
                "this packet pointer or cursor was taken before a helper that may move the packet, and the verifier forgets it there: take ctx.Packet, ctx.Data and ctx.DataEnd " +
                "again after the call, and check again.", use.Loc);
            return false;
        }

        private void RefAt(IrInst refAt, State state)
        {
            var (variable, constant) = Offset(refAt.Operands[1]);
            var size = refAt.Imm;
            var metadata = Metadata(refAt.Operands[0]);
            if (variable is null)
            {
                var known = state.Roots.GetValueOrDefault(refAt.Operands[0]);
                if (constant >= 0 && constant + size <= known)
                    return;
                Error(DiagnosticCodes.UncheckedRefAt,
                    $"RefAt reads {size} bytes at offset {constant} of the {(metadata ? "metadata" : "packet")}, and no Has on every path to it covers them (they would need the first " +
                    $"{constant + size} bytes; {(known == 0 ? "none have" : $"{known} have")} been checked). Call p.Has<T>({constant}) first and return when it is false, or use TryRead." +
                    Late(refAt.Operands[0]), refAt.Loc);
                return;
            }

            foreach (var (check, _) in state.Bytes)
            {
                if (check.Op is not (Op.PacketHas or Op.PacketTryRead))
                    continue;
                var (of, at) = Offset(check.Operands[1]);
                if (of != variable || constant < at || constant - at + size > check.Imm || Metadata(check.Operands[0]) != metadata)
                    continue;
                refAt.Aux = new PacketCover(check, constant - at);
                return;
            }

            Error(DiagnosticCodes.UncheckedRefAt,
                $"RefAt reads {size} bytes at an offset that no Has on every path to it covers. With an offset that is not a constant, pass the same local to both " +
                "(`var at = ...; if (!p.Has<T>(at)) return ...; ref var h = ref p.RefAt<T>(at);`): the verifier knows the range of the pointer that was checked, not of one " +
                "computed again.", refAt.Loc);
        }

        private void Access(IrInst use, IrInst pointer, long offset, long size, State state, string does)
        {
            if (pointer.Shape != IrShape.Ptr || pointer.Kind is not (PtrKind.Packet or PtrKind.PacketEnd) || !Current(use, pointer, state))
                return;
            if (pointer.Kind == PtrKind.PacketEnd)
            {
                Error(DiagnosticCodes.BadPacketArithmetic, "DataEnd is one past the packet, only for comparing pointers with: the verifier refuses reading or writing through it.", use.Loc);
                return;
            }

            // A field of what a RefAt refers to is covered where the RefAt is (and an uncovered RefAt is reported once, there).
            if (InRefAt(pointer, offset, size) || Proved(pointer, offset, size, state, []) || Decompose(pointer) is not { } at)
                return;
            var total = at.Offset + offset;
            var metadata = Metadata(pointer);
            var where = at.Base == PacketStart ? $"at byte {total} of the packet"
                : at.Base == MetadataStart ? $"at byte {total} of the metadata"
                : $"at {(total < 0 ? "" : "+")}{total} from a pointer into the {(metadata ? "metadata" : "packet")}";
            var (end, what) = metadata ? ("Data, where the metadata ends,", "data") : ("DataEnd", "end");
            var why = Highest(at.Base) > MaxPacketOffset
                ? $"The offset added to that pointer is not bounded by {MaxPacketOffset}, so no comparison with {end} can prove it: mask it (`n & 0xfff`) or check its range first."
                : at.Root is not null
                    ? $"Compare with {end} first: `if ({(metadata ? "meta" : "data")} + {Math.Max(total + size, 0)} > {what}) return ...;` (or `p.Has<T>(offset)`)." + Late(at.Root)
                    : $"Compare this very pointer with {end} first: `if (p + 1 > {what}) return ...;`. A check of another pointer, or of the same sum computed again, does not count.";
            Error(DiagnosticCodes.UncheckedPacketAccess, $"this {does} {size} byte{(size == 1 ? "" : "s")} {where}, and nothing on every path to it has checked that they are there. {why}", use.Loc);
        }

        /// <summary>What a message about a load adds when it came after a check that could not be of it.</summary>
        private string Late(IrInst root) =>
            _late.Contains(root)
                ? " A check covers only the pointers and cursors there were when it was made, and this one was loaded afterwards, where no one load before the check " +
                  "stands for it (each branch loaded its own, or a called function reads the context itself): load ctx.Data or ctx.Packet once, before the check, and use that."
                : "";

        private static bool InRefAt(IrInst pointer, long offset, long size)
        {
            while (pointer is { Op: Op.Binary, BinOp: BinOp.Add } && pointer.Operands[0].Shape == IrShape.Ptr && Constant(pointer.Operands[1]) is { } step)
                (pointer, offset) = (pointer.Operands[0], offset + step);
            return pointer.Op == Op.PacketRefAt && offset >= 0 && offset + size <= pointer.Imm;
        }

        private bool Proved(IrInst pointer, long offset, long size, State state, HashSet<IrInst> seen)
        {
            if (Decompose(pointer) is not { } at)
                return true; // nothing is known of this pointer, and nothing is claimed
            var from = at.Offset + offset;
            if (from >= 0 && from + size <= Known(state, at))
                return true;

            // A pointer chosen between others, as after `p = x ? data + 14 : data + 18`: proved if each of them is. Only for constant offsets into the packet:
            // a pointer with a variable part may be the one a loop made in its last round, whose check this round's says nothing about.
            return at.Base is { Op: Op.Phi } phi && seen.Add(phi)
                && phi.Operands.All(o => Decompose(o) is (var start, _, _) && (start == PacketStart || start == MetadataStart || start.Op == Op.Phi) && Proved(o, from, size, state, seen));
        }

        /// <summary>What the verifier refuses when the pointer is computed, whether or not it is used.</summary>
        private void Arithmetic(IrInst inst)
        {
            var (from, by) = inst.Operands[0].Shape == IrShape.Ptr ? (inst.Operands[0], inst.Operands[1]) : (inst.Operands[1], inst.Operands[0]);
            if (from is { Shape: IrShape.Ptr, Kind: PtrKind.PacketEnd })
            {
                Error(DiagnosticCodes.BadPacketArithmetic, "the verifier refuses arithmetic on DataEnd: move the pointer into the packet instead (`p + n > end`, not `p > end - n`).", inst.Loc);
                return;
            }

            if (from is not { Shape: IrShape.Ptr, Kind: PtrKind.Packet } || Constant(by) is not null)
                return;
            var (low, high) = _ranges.RangeAt(by, inst.Block, 8);
            if (inst.BinOp == BinOp.Add ? low <= -MaxVariableOffset : high >= MaxVariableOffset)
                Error(DiagnosticCodes.BadPacketArithmetic,
                    "the value moving this packet pointer is not bounded, which the verifier refuses: give it a range first (`n & 0xfff`, a byte or a ushort, or `if (n > 1500) return ...;`).", inst.Loc);
        }

        /// <summary>What a call gives the function it calls: the least checked on any of its calls.</summary>
        private void Pass(IrFunction callee, IrInst call, State state, Dictionary<IrFunction, Entry> entries)
        {
            var first = !entries.TryGetValue(callee, out var entry);
            if (first)
                entries[callee] = entry = new Entry();
            entry!.Checked |= state.Checked;
            var (metadata, starts) = (new HashSet<int>(), new HashSet<int>());
            for (var i = 0; i < call.Operands.Count; i++)
            {
                var argument = call.Operands[i];
                if (argument.Shape != IrShape.Packet && argument is not { Shape: IrShape.Ptr, Kind: PtrKind.Packet })
                    continue;
                if (Metadata(argument))
                    metadata.Add(i);
                else if (IsPacketStart(argument))
                    starts.Add(i);

                var available = Stale(state, argument) ? 0
                    : argument.Shape == IrShape.Packet ? state.Roots.GetValueOrDefault(argument)
                    : Decompose(argument) is { } at && at.Offset >= 0 ? Math.Max(0, Known(state, at) - at.Offset)
                    : 0;
                entry.Parameters[i] = entry.Parameters.TryGetValue(i, out var other) ? Math.Min(other, available) : available;
            }

            if (first)
            {
                entry.Metadata.UnionWith(metadata);
                entry.PacketStarts.UnionWith(starts);
            }
            else
            {
                entry.Metadata.IntersectWith(metadata);
                entry.PacketStarts.IntersectWith(starts);
            }
        }

        private void Error(string code, string message, SourceLocation? location) => _diagnostics?.Error(code, message, location);
    }
}
