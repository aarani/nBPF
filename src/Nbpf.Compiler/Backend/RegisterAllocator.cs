namespace Nbpf.Compiler.Backend;

/// <summary>
/// Linear-scan register allocation over live intervals, then rewriting every instruction onto physical
/// registers. Values that live across a call can only sit in R6 to R9, which the callee preserves; the
/// others also use R1 to R4. R0 and R5 are never allocated: they are the scratch that spilled values are
/// reloaded into, and where a parallel move parks a value to break a cycle. A value that does not get a
/// register is spilled for its whole life: written to the stack where it is defined, read back where it
/// is used. Calls, entry and return sequences are expanded here, because they need to know where things
/// ended up.
/// </summary>
internal sealed class RegisterAllocator
{
    private static readonly int[] Volatile = [1, 2, 3, 4];
    private static readonly int[] Preserved = [6, 7, 8, 9];
    private const int ScratchA = 0, ScratchB = 5;

    private readonly MFunction _m;
    private readonly Dictionary<int, Place> _place = [];

    private readonly record struct Place(int Reg, int Offset)
    {
        internal bool InRegister => Reg >= 0;
    }

    private sealed class Interval(int vreg, int start, int end)
    {
        internal int Vreg { get; } = vreg;
        internal int Start { get; set; } = start;
        internal int End { get; set; } = end;
        internal bool CrossesCall { get; set; }
        internal int Reg { get; set; } = -1;
    }

    internal RegisterAllocator(MFunction m) => _m = m;

    /// <returns>The bytes of stack the spills need.</returns>
    internal int Allocate()
    {
        var intervals = BuildIntervals();
        Scan(intervals);

        var next = 0;
        foreach (var interval in intervals)
        {
            if (interval.Reg >= 0)
            {
                _place[interval.Vreg] = new Place(interval.Reg, 0);
            }
            else
            {
                next++;
                _place[interval.Vreg] = new Place(-1, -(_m.FixedFrameBytes + 8 * next));
            }
        }

        Rewrite();
        return next * 8;
    }

    // ------------------------------------------------------------------ liveness and intervals

    private List<Interval> BuildIntervals()
    {
        var order = new List<MInst>();
        var span = new Dictionary<MBlock, (int Start, int End)>();
        foreach (var block in _m.Blocks)
        {
            var start = order.Count;
            order.AddRange(block.Insts);
            span[block] = (start, order.Count - 1);
        }

        // Per block: registers read before they are written, and registers written.
        var used = new Dictionary<MBlock, HashSet<int>>();
        var defined = new Dictionary<MBlock, HashSet<int>>();
        var reads = new List<int>();
        var writes = new List<int>();
        foreach (var block in _m.Blocks)
        {
            var use = new HashSet<int>();
            var def = new HashSet<int>();
            foreach (var inst in block.Insts)
            {
                reads.Clear();
                writes.Clear();
                inst.RegisterUse(reads, writes);
                foreach (var r in reads.Where(MFunction.IsVirtual).Where(r => !def.Contains(r)))
                    use.Add(r);
                foreach (var w in writes.Where(MFunction.IsVirtual))
                    def.Add(w);
            }

            used[block] = use;
            defined[block] = def;
        }

        var liveIn = _m.Blocks.ToDictionary(b => b, _ => new HashSet<int>());
        var liveOut = _m.Blocks.ToDictionary(b => b, _ => new HashSet<int>());
        bool changed;
        do
        {
            changed = false;
            foreach (var block in Enumerable.Reverse(_m.Blocks))
            {
                foreach (var successor in block.Successors)
                    changed |= AddAll(liveOut[block], liveIn[successor]);

                var incoming = new HashSet<int>(liveOut[block]);
                incoming.ExceptWith(defined[block]);
                incoming.UnionWith(used[block]);
                changed |= AddAll(liveIn[block], incoming);
            }
        }
        while (changed);

        var ranges = new Dictionary<int, Interval>();
        void Extend(int vreg, int position)
        {
            if (!ranges.TryGetValue(vreg, out var interval))
                ranges[vreg] = new Interval(vreg, position, position);
            else
            {
                interval.Start = Math.Min(interval.Start, position);
                interval.End = Math.Max(interval.End, position);
            }
        }

        for (var p = 0; p < order.Count; p++)
        {
            reads.Clear();
            writes.Clear();
            order[p].RegisterUse(reads, writes);
            foreach (var r in reads.Where(MFunction.IsVirtual))
                Extend(r, 2 * p);
            foreach (var w in writes.Where(MFunction.IsVirtual))
                Extend(w, 2 * p + 1);
        }

        foreach (var block in _m.Blocks)
        {
            var (start, end) = span[block];
            foreach (var v in liveIn[block])
                Extend(v, 2 * start);
            foreach (var v in liveOut[block])
                Extend(v, 2 * end + 1);
        }

        var calls = Enumerable.Range(0, order.Count).Where(p => order[p].Kind == MKind.Call).ToList();
        foreach (var interval in ranges.Values)
            interval.CrossesCall = calls.Any(c => interval.Start < 2 * c && interval.End > 2 * c);

        return ranges.Values.OrderBy(i => i.Start).ThenBy(i => i.End).ToList();
    }

    private static bool AddAll(HashSet<int> into, IEnumerable<int> from)
    {
        var changed = false;
        foreach (var v in from)
            changed |= into.Add(v);
        return changed;
    }

    // ------------------------------------------------------------------ the scan

    /// <summary>Gives each interval a register, or leaves its <see cref="Interval.Reg"/> at -1: spilled.</summary>
    private static void Scan(List<Interval> intervals)
    {
        var active = new List<Interval>();
        foreach (var current in intervals)
        {
            active.RemoveAll(a => a.End < current.Start);

            var allowed = current.CrossesCall ? Preserved : Volatile.Concat(Preserved).ToArray();
            var taken = active.Select(a => a.Reg).ToHashSet();
            var free = allowed.FirstOrDefault(r => !taken.Contains(r), -1);
            if (free >= 0)
            {
                current.Reg = free;
                active.Add(current);
                continue;
            }

            // Out of registers: give this one's register to whichever candidate lives longest, and spill that.
            var victim = active.Where(a => allowed.Contains(a.Reg)).OrderByDescending(a => a.End).FirstOrDefault();
            if (victim is not null && victim.End > current.End)
            {
                current.Reg = victim.Reg;
                victim.Reg = -1;
                active.Remove(victim);
                active.Add(current);
            }
        }
    }

    // ------------------------------------------------------------------ rewriting onto physical registers

    private void Rewrite()
    {
        foreach (var block in _m.Blocks)
        {
            var output = new List<MInst>();
            foreach (var inst in block.Insts)
            {
                switch (inst.Kind)
                {
                    case MKind.Insn:
                        RewriteInsn(inst, output);
                        break;
                    case MKind.EntryMoves:
                        ExpandEntry(inst, output);
                        break;
                    case MKind.Call:
                        ExpandCall(inst, output);
                        break;
                    case MKind.Return:
                        ExpandReturn(inst, output);
                        break;
                    default:
                        output.Add(inst);
                        break;
                }
            }

            block.Insts.Clear();
            block.Insts.AddRange(output);
        }
    }

    private static MInst New(byte opcode, int dst = MFunction.NoReg, int src = MFunction.NoReg, int off = 0, int imm = 0, SourceLocation? loc = null) =>
        new() { Kind = MKind.Insn, Opcode = opcode, Dst = dst, Src = src, Off = off, Imm = imm, Loc = loc };

    private static MInst Reload(int scratch, int offset, SourceLocation? loc) => New(Isa.Load(8), scratch, MFunction.Reg10, offset, loc: loc);

    private static MInst Spill(int offset, int scratch, SourceLocation? loc) => New(Isa.Store(8), MFunction.Reg10, scratch, offset, loc: loc);

    /// <summary>Which of an instruction's two register fields it reads and writes.</summary>
    private static (bool DstRead, bool DstWrite, bool SrcRead, bool SrcWrite) Roles(MInst inst)
    {
        var uses = (inst.Opcode & Isa.X) != 0;
        switch (Isa.Class(inst.Opcode))
        {
            case Isa.ALU or Isa.ALU64:
                var op = inst.Opcode & 0xF0;
                return op == Isa.MOV
                    ? (false, true, uses, false)
                    : (true, true, uses && op is not (Isa.NEG or Isa.END), false);
            case Isa.LDX:
                return (false, true, true, false);
            case Isa.LD:
                return (false, true, false, false);
            case Isa.ST:
                return (true, false, false, false);
            case Isa.STX:
                var fetch = (inst.Opcode & 0xE0) == Isa.ATOMIC && (inst.Imm & Isa.AtomicFetch) != 0;
                return (true, false, true, fetch);
            default:
                return inst.IsJump && !inst.IsUnconditionalJump ? (true, false, uses, false) : (false, false, false, false);
        }
    }

    private void RewriteInsn(MInst inst, List<MInst> output)
    {
        var (dstRead, dstWrite, srcRead, srcWrite) = Roles(inst);
        var before = new List<MInst>();
        var after = new List<MInst>();
        var scratch = new Dictionary<int, int>();
        var loaded = new HashSet<int>();
        var stored = new HashSet<int>();

        int Map(int reg, bool read, bool write)
        {
            if (!MFunction.IsVirtual(reg))
                return reg;
            var place = _place[reg];
            if (place.InRegister)
                return place.Reg;

            if (!scratch.TryGetValue(reg, out var s))
                scratch[reg] = s = scratch.Count == 0 ? ScratchA : ScratchB;
            if (read && loaded.Add(reg))
                before.Add(Reload(s, place.Offset, inst.Loc));
            if (write && stored.Add(reg))
                after.Add(Spill(place.Offset, s, inst.Loc));
            return s;
        }

        var dst = inst.Dst == MFunction.NoReg ? inst.Dst : Map(inst.Dst, dstRead, dstWrite);
        var src = inst.Src == MFunction.NoReg ? inst.Src : Map(inst.Src, srcRead, srcWrite);

        output.AddRange(before);
        inst.Dst = dst;
        inst.Src = src;
        output.Add(inst);
        output.AddRange(after);
    }

    private int RegisterOf(int reg) => MFunction.IsVirtual(reg) ? _place[reg].Reg : reg;

    private void ExpandEntry(MInst inst, List<MInst> output)
    {
        var moves = new List<(int Dst, int Src)>();
        foreach (var (vreg, index) in inst.Params)
        {
            var place = _place[vreg];
            if (place.InRegister)
                moves.Add((place.Reg, index));
            else
                output.Add(Spill(place.Offset, index, inst.Loc)); // read the argument register before the moves can overwrite it
        }

        foreach (var (dst, src) in ParallelCopy.Sequence(moves, () => ScratchA))
            output.Add(New(Isa.Alu64(Isa.MOV, Isa.X), dst, src, loc: inst.Loc));
    }

    private void ExpandCall(MInst inst, List<MInst> output)
    {
        var moves = new List<(int Dst, int Src)>();
        var rest = new List<MInst>();
        for (var i = 0; i < inst.Args.Count; i++)
        {
            var arg = inst.Args[i];
            var target = 1 + i;
            switch (arg.Kind)
            {
                case ArgKind.Reg:
                    var place = MFunction.IsVirtual(arg.Reg) ? _place[arg.Reg] : new Place(arg.Reg, 0);
                    if (place.InRegister)
                        moves.Add((target, place.Reg));
                    else
                        rest.Add(Reload(target, place.Offset, inst.Loc));
                    break;
                case ArgKind.Imm:
                    rest.Add(arg.Imm is >= int.MinValue and <= int.MaxValue
                        ? New(Isa.Alu64(Isa.MOV, Isa.K), target, imm: (int)arg.Imm, loc: inst.Loc)
                        : new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = target, Imm64 = arg.Imm, Loc = inst.Loc });
                    break;
                case ArgKind.Map:
                    rest.Add(new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = target, RelocKind = RelocKind.MapFd, RelocTarget = arg.Symbol, Loc = inst.Loc });
                    break;
                default:
                    rest.Add(New(Isa.Alu64(Isa.MOV, Isa.X), target, MFunction.Reg10, loc: inst.Loc));
                    if (arg.Imm != 0)
                        rest.Add(New(Isa.Alu64(Isa.ADD, Isa.K), target, imm: (int)arg.Imm, loc: inst.Loc));
                    break;
            }
        }

        foreach (var (dst, src) in ParallelCopy.Sequence(moves, () => ScratchA))
            output.Add(New(Isa.Alu64(Isa.MOV, Isa.X), dst, src, loc: inst.Loc));
        output.AddRange(rest);

        var call = inst.RelocKind == RelocKind.Kfunc
            ? New((byte)(Isa.JMP | Isa.CALL), src: Isa.PseudoKfuncCall, imm: -1, loc: inst.Loc)
            : inst.RelocKind == RelocKind.Call
            ? New((byte)(Isa.JMP | Isa.CALL), src: Isa.PseudoCall, imm: -1, loc: inst.Loc)
            : New((byte)(Isa.JMP | Isa.CALL), imm: inst.HelperId, loc: inst.Loc);
        call.RelocKind = inst.RelocKind;
        call.RelocTarget = inst.RelocTarget;
        output.Add(call);
    }

    private void ExpandReturn(MInst inst, List<MInst> output)
    {
        if (inst.Src == MFunction.NoReg)
        {
            // A constant, or zero for a function that returns nothing: r0 must hold something at exit.
            output.Add(New(inst.Is32Return ? Isa.Alu32(Isa.MOV, Isa.K) : Isa.Alu64(Isa.MOV, Isa.K), 0, imm: inst.Imm, loc: inst.Loc));
        }
        else
        {
            var place = _place[inst.Src];
            if (place.InRegister)
                output.Add(New(inst.Is32Return ? Isa.Alu32(Isa.MOV, Isa.X) : Isa.Alu64(Isa.MOV, Isa.X), 0, place.Reg, loc: inst.Loc));
            else
                output.Add(Reload(0, place.Offset, inst.Loc));
        }

        output.Add(New((byte)(Isa.JMP | Isa.EXIT), loc: inst.Loc));
    }
}
