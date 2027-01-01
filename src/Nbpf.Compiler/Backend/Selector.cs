using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Backend;

/// <summary>
/// Turns one IR function into machine instructions over virtual registers. Values of shape I32 live in
/// the low half of a register and are operated on with the 32-bit ALU, which zeroes the upper half; a
/// packet cursor is two registers (data and data_end). Phis become copies on the incoming edges, which
/// are split where a predecessor has more than one successor.
/// </summary>
internal sealed partial class Selector
{
    private readonly IrFunction _fn;
    private readonly DiagnosticBag _diagnostics;
    private readonly MFunction _m;
    private readonly Dictionary<IrInst, int[]> _regs = [];
    private readonly Dictionary<IrBlock, MBlock> _blocks = [];
    private readonly Dictionary<IrInst, int> _uses = [];
    private readonly HashSet<IrInst> _fusedCompares = [];

    /// <summary>A packet check whose only use is the branch right after it: the check jumps straight to the branch's targets.</summary>
    private readonly Dictionary<IrInst, IrInst> _fusedChecks = [];
    private readonly HashSet<IrInst> _branchesDone = [];

    /// <summary>
    /// The pointer each packet check compared, for a <c>RefAt</c> it covers: a register and an offset from it. At a constant offset that is the cursor's own
    /// register, which the verifier gives the range to along with every pointer made from it; at a variable one, the register the sum was made in.
    /// </summary>
    private readonly Dictionary<IrInst, (int Reg, int Off)> _checked = [];
    private readonly HashSet<IrSlot> _zeroed;

    /// <summary>What the verifier will know of a value's range without being shown a comparison.</summary>
    private readonly Optimization.ValueRanges _verifierRanges;
    private readonly Dictionary<IrInst, MInst> _compareJumps = [];
    private MBlock _cur = null!;
    private SourceLocation? _loc;
    private bool _failed;
    private bool _arenaReferenced;

    /// <param name="distrusted">Comparisons of the function to learn no range from: those whose compared value an earlier attempt could not keep in a register.</param>
    internal Selector(IrFunction fn, DiagnosticBag diagnostics, IReadOnlySet<IrInst>? distrusted = null)
    {
        _fn = fn;
        _diagnostics = diagnostics;
        _m = new MFunction(fn);
        _zeroed = SlotInitialization.SlotsNeedingZero(fn);
        // Not in a function the kernel calls back, where a verifier forgets ranges between rounds.
        _verifierRanges = new(asTheVerifier: true, fn.Optimize && !fn.IsCallback ? fn : null, distrusted);
    }

    /// <summary>
    /// The comparisons of the program that something was left out on the strength of (a packet offset's comparison, a mask), each with the jump it became. The
    /// verifier narrows the register that jump compares, so what was left out is only sound while that register is one: a value kept on the stack is compared
    /// in a scratch register, and its slot stays as wide as it was. A comparison with no jump of its own cannot be relied on at all.
    /// </summary>
    internal IReadOnlyList<(IrInst Compare, MInst? Jump)> Relied() =>
        [.. _verifierRanges.Relied.Select(compare => (compare, _compareJumps.GetValueOrDefault(compare)))];

    /// <returns>Null when something could not be lowered; the reasons are in the diagnostics.</returns>
    internal MFunction? Select()
    {
        LayOutFrame();
        foreach (var block in _fn.Blocks)
        {
            var mb = new MBlock(block.Name) { HoldsAtFirst = _verifierRanges.HoldsAtFirst(block) };
            _blocks[block] = mb;
            _m.Blocks.Add(mb);
        }

        foreach (var inst in _fn.Instructions)
        {
            foreach (var operand in inst.Operands)
                _uses[operand] = _uses.GetValueOrDefault(operand) + 1;
        }

        foreach (var block in _fn.Blocks)
        {
            if (block.Terminator is { Op: Op.Branch } branch
                && branch.Operands[0] is { Op: Op.Compare } compare
                && compare.Block == block
                && _uses[compare] == 1)
            {
                _fusedCompares.Add(compare);
            }

            if (block.Terminator is { Op: Op.Branch } check
                && check.Operands[0] is { Op: Op.PacketTryRead or Op.PacketHas } read
                && read.Block == block
                && _uses[read] == 1
                && block.Insts.Count >= 2 && block.Insts[^2] == read
                && check.Targets[0] != check.Targets[1])
            {
                _fusedChecks[read] = check;
            }
        }

        // Every phi gets its registers up front: a predecessor later in the order copies into them.
        foreach (var inst in _fn.Instructions.Where(i => i.Op == Op.Phi))
            RegsOf(inst);

        foreach (var block in _fn.Blocks)
        {
            _cur = _blocks[block];
            if (block == _fn.Entry)
                EmitEntry();
            foreach (var inst in block.Insts)
            {
                _loc = inst.Loc;
                Select(inst, block);
            }
        }

        if (_failed)
            return null;

        DeadCode.Remove(_m);
        return _m;
    }

    // ------------------------------------------------------------------ frame

    private void LayOutFrame()
    {
        var cursor = 0;
        foreach (var slot in _fn.Slots)
        {
            cursor += RoundUp(slot.Size, 8);
            _m.SlotOffsets[slot] = -cursor;
        }

        _m.ScratchBytes = Math.Max(_fn.TemporaryBytes, 0);
        cursor += _m.ScratchBytes;
        _m.ScratchOffset = -cursor;
        _m.FixedFrameBytes = cursor;
    }

    internal static int RoundUp(int value, int to) => (value + to - 1) / to * to;

    // ------------------------------------------------------------------ registers

    private int[] RegsOf(IrInst value)
    {
        if (!_regs.TryGetValue(value, out var regs))
        {
            // A refined pointer and a MapValue reference are the same register as what they came from.
            if (value.Op is Op.Refine or Op.MapValueRef or Op.InnerMap)
                return _regs[value] = RegsOf(value.Operands[0]);

            regs = value.Shape == IrShape.Packet ? [_m.NewVirtual(), _m.NewVirtual()] : [_m.NewVirtual()];
            _regs[value] = regs;
        }

        return regs;
    }

    private int Reg(IrInst value) => RegsOf(value)[0];

    private static bool Is32(IrInst value) => value.Shape == IrShape.I32;

    /// <summary>A constant operand that an instruction can carry as its immediate.</summary>
    private static bool TryImm(IrInst value, out int imm)
    {
        imm = 0;
        if (value.Op != Op.Const || value.Shape == IrShape.Packet)
            return false;
        if (value.Shape == IrShape.I32)
        {
            imm = (int)value.Imm;
            return true;
        }

        if (value.Imm is >= int.MinValue and <= int.MaxValue)
        {
            imm = (int)value.Imm;
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------------ emitting

    private MInst Emit(byte opcode, int dst = MFunction.NoReg, int src = MFunction.NoReg, int off = 0, int imm = 0)
    {
        var inst = new MInst { Kind = MKind.Insn, Opcode = opcode, Dst = dst, Src = src, Off = off, Imm = imm, Loc = _loc };
        _cur.Insts.Add(inst);
        return inst;
    }

    private MInst Add(MInst inst)
    {
        inst.Loc = _loc;
        _cur.Insts.Add(inst);
        return inst;
    }

    private int NewLabel() => _m.NextLabel++;

    private void Label(int id) => Add(new MInst { Kind = MKind.Label, LabelId = id });

    private MInst JumpToLabel(byte opcode, int label, int dst = MFunction.NoReg, int src = MFunction.NoReg, int imm = 0)
    {
        var jump = Emit(opcode, dst, src, imm: imm);
        jump.LabelId = label;
        return jump;
    }

    private MInst JumpToBlock(byte opcode, MBlock target, int dst = MFunction.NoReg, int src = MFunction.NoReg, int imm = 0)
    {
        var jump = Emit(opcode, dst, src, imm: imm);
        jump.Target = target;
        return jump;
    }

    private void Mov(int dst, int src, bool is32) =>
        Emit(is32 ? Isa.Alu32(Isa.MOV, Isa.X) : Isa.Alu64(Isa.MOV, Isa.X), dst, src);

    private void MovImm(int dst, long value, bool is32)
    {
        if (is32)
        {
            Emit(Isa.Alu32(Isa.MOV, Isa.K), dst, imm: (int)value);
        }
        else if (value is >= int.MinValue and <= int.MaxValue)
        {
            Emit(Isa.Alu64(Isa.MOV, Isa.K), dst, imm: (int)value);
        }
        else
        {
            Add(new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = dst, Imm64 = value });
        }
    }

    private void AluImm(byte op, int dst, int imm, bool is32) =>
        Emit(is32 ? Isa.Alu32(op, Isa.K) : Isa.Alu64(op, Isa.K), dst, imm: imm);

    private void AluReg(byte op, int dst, int src, bool is32) =>
        Emit(is32 ? Isa.Alu32(op, Isa.X) : Isa.Alu64(op, Isa.X), dst, src);

    private void Fail(string code, string message)
    {
        _diagnostics.Error(code, message, _loc);
        _failed = true;
    }

    // ------------------------------------------------------------------ entry

    private void EmitEntry()
    {
        var entry = new MInst { Kind = MKind.EntryMoves };
        var next = 1 + _fn.FirstParameterRegister; // R1 is the first argument register; a callback may start later
        foreach (var param in _fn.Entry.Insts.Where(i => i.Op == Op.Param).OrderBy(i => i.Imm))
        {
            foreach (var reg in RegsOf(param))
                entry.Params.Add((reg, next++));
        }

        if (entry.Params.Count > 0)
            Add(entry);

        // Slots that something reads before anything writes them are zeroed, as `.locals init` says.
        foreach (var slot in _fn.Slots.Where(_zeroed.Contains))
        {
            for (var at = 0; at < RoundUp(slot.Size, 8); at += 8)
                Emit(Isa.StoreImm(8), Reg10, off: _m.SlotOffsets[slot] + at);
        }
    }

    internal const int Reg10 = MFunction.Reg10;

    // ------------------------------------------------------------------ phi copies

    /// <summary>The phi copies for the edge from <paramref name="from"/> to <paramref name="to"/>, as one parallel copy.</summary>
    private void EmitPhiCopies(IrBlock from, IrBlock to, int occurrence)
    {
        var pairs = new List<(int Dst, int Src)>();
        var seen = -1;
        var index = -1;
        for (var i = 0; i < to.Preds.Count; i++)
        {
            if (to.Preds[i] == from && ++seen == occurrence)
            {
                index = i;
                break;
            }
        }

        foreach (var phi in to.Insts.TakeWhile(i => i.Op == Op.Phi))
        {
            var dst = RegsOf(phi);
            var src = RegsOf(phi.Operands[index]);
            for (var k = 0; k < dst.Length; k++)
            {
                if (dst[k] != src[k])
                    pairs.Add((dst[k], src[k]));
            }
        }

        foreach (var (dst, src) in ParallelCopy.Sequence(pairs, _m.NewVirtual))
            Mov(dst, src, is32: false);
    }

    private static bool HasPhis(IrBlock block) => block.Insts.Count > 0 && block.Insts[0].Op == Op.Phi;

    /// <summary>
    /// The block control should jump to for the edge <paramref name="from"/> to <paramref name="to"/>: the
    /// target itself, or when it has phis a new block on the edge that does the copies first.
    /// </summary>
    private MBlock EdgeTarget(IrBlock from, IrBlock to, int occurrence)
    {
        if (!HasPhis(to))
            return _blocks[to];

        var edge = new MBlock($"{from.Name}->{to.Name}" + (occurrence > 0 ? $"#{occurrence}" : ""));
        _m.Blocks.Insert(_m.Blocks.IndexOf(_blocks[from]) + 1, edge);
        var saved = _cur;
        _cur = edge;
        EmitPhiCopies(from, to, occurrence);
        JumpToBlock(Isa.Jmp(Isa.JA, Isa.K, false), _blocks[to]);
        _cur = saved;
        return edge;
    }

    private static int OccurrenceOf(IrInst terminator, int targetIndex)
    {
        var count = 0;
        for (var i = 0; i < targetIndex; i++)
        {
            if (terminator.Targets[i] == terminator.Targets[targetIndex])
                count++;
        }

        return count;
    }
}

/// <summary>Sequencing of a parallel copy into ordinary moves, using a fresh register to break a cycle.</summary>
internal static class ParallelCopy
{
    internal static List<(int Dst, int Src)> Sequence(List<(int Dst, int Src)> pairs, Func<int> temp)
    {
        var result = new List<(int, int)>();
        var pending = pairs.Where(p => p.Dst != p.Src).ToList();
        while (pending.Count > 0)
        {
            // A move is safe once no other pending move still reads its destination.
            var ready = pending.FindIndex(p => pending.All(q => q.Src != p.Dst || q == p));
            if (ready >= 0)
            {
                result.Add(pending[ready]);
                pending.RemoveAt(ready);
                continue;
            }

            // Only cycles are left: park one destination's current value in a temporary.
            var (dst, _) = pending[0];
            var parked = temp();
            result.Add((parked, dst));
            for (var i = 0; i < pending.Count; i++)
            {
                if (pending[i].Src == dst)
                    pending[i] = (pending[i].Dst, parked);
            }
        }

        return result;
    }
}
