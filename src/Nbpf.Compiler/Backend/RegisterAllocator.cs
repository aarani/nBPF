namespace Nbpf.Compiler.Backend;

/// <summary>
/// Linear-scan register allocation over live intervals, then rewriting every instruction onto physical
/// registers. Values that live across a call can only sit in R6 to R9, which the callee preserves; the
/// others also use R1 to R4. A value that does not get a register is spilled for its whole life: written
/// to the stack where it is defined, read back where it is used, through R0 and R5, which are the scratch
/// that spilled values are reloaded into. Calls, entry and return sequences are expanded here, because
/// they need to know where things ended up.
/// <para>When optimizing, the scan is first tried with R0 and R5 as registers like the others, for the values no call is in the way of: if
/// everything then has a register, nothing is spilled and no scratch is needed. Otherwise it is done again without the two. A value is also given the
/// register it will be needed in where that is free: the one a parameter arrives in, the one an argument is passed in, R0 for what a call returned
/// and for what the function returns, and the register of the value it is a copy of. And when something has to be spilled, it is what is read and
/// written in the fewest places, not what lives longest.</para>
/// </summary>
internal sealed class RegisterAllocator
{
    private static readonly int[] Volatile = [1, 2, 3, 4];
    private static readonly int[] Preserved = [6, 7, 8, 9];
    private const int ScratchA = 0, ScratchB = 5;

    private readonly MFunction _m;
    private readonly Dictionary<int, Place> _place = [];

    /// <summary>The instructions in the order the intervals' positions count them in.</summary>
    private readonly List<MInst> _order = [];

    /// <summary>The machine registers that hold a value at each instruction (see <see cref="Busy"/>), and how far the rewriting has come.</summary>
    private ushort[] _busy = [];
    private int _position;

    /// <summary>The register each spilled value is in, in the block being rewritten: reloaded there or computed there, and not written since.</summary>
    private readonly Dictionary<int, int> _held = [];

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

        /// <summary>The instructions that read or write it: what spilling it would cost.</summary>
        internal int Uses { get; set; }

        /// <summary>A parameter: live where the arguments are moved out of the registers they arrive in.</summary>
        internal bool IsParameter { get; set; }

        /// <summary>The register it is needed in, or -1.</summary>
        internal int Wanted { get; set; } = -1;

        /// <summary>The value it is a copy of, whose register it can take over where that value ends at the copy.</summary>
        internal int CopyOf { get; set; } = -1;
    }

    /// <summary>
    /// Registers to keep off the stack where that can be helped: each was compared by the program, and something the verifier needs was left out on the
    /// strength of that, which only holds while the value is in a register. A spill of one costs a second selection that puts back what was left out.
    /// </summary>
    private readonly IReadOnlySet<int> _keep;

    private readonly Spills _spills;

    internal RegisterAllocator(MFunction m, IReadOnlySet<int>? keep = null, Spills spills = Spills.ThroughScratch)
    {
        _m = m;
        _keep = keep ?? new HashSet<int>();
        _spills = spills;
    }

    /// <summary>Whether any value was left without a register.</summary>
    internal bool Spilled => _place.Values.Any(p => !p.InRegister);

    /// <summary>Whether a virtual register was given a slot of the stack and no machine register.</summary>
    internal bool OnStack(int vreg) => _place.TryGetValue(vreg, out var place) && place.Reg < 0;

    /// <returns>The bytes of stack the spills need.</returns>
    internal int Allocate()
    {
        var intervals = BuildIntervals();
        if (!_m.Source.Optimize)
        {
            ScanPlain(intervals);
        }
        else
        {
            // With every register first. A value that is left without one is reloaded, where it is used, into a register that is free there; if there is
            // one wherever that is needed, this is the allocation. If not, R0 and R5 are kept aside as the scratch of the spills, and it is done again
            // without them.
            Scan(intervals, everyRegister: true);
            if (intervals.Any(i => i.Reg < 0) && !(_spills == Spills.ThroughAnyWithEveryRegister && EveryReloadHasARegister(intervals)))
            {
                foreach (var interval in intervals)
                    interval.Reg = -1;
                Scan(intervals, everyRegister: false);
                KeepResultsInR0(intervals);
            }
        }

        // A spilled value has a slot of the frame for its whole life. When optimizing, two that are never alive together have the same one: the slot of a
        // value that has ended is the next one's (the intervals are in the order they start in).
        var next = 0;
        var endOfSlot = new List<int>();
        foreach (var interval in intervals)
        {
            if (interval.Reg >= 0)
            {
                _place[interval.Vreg] = new Place(interval.Reg, 0);
                continue;
            }

            var slot = _m.Source.Optimize ? endOfSlot.FindIndex(end => end < interval.Start) : -1;
            if (slot < 0)
            {
                slot = next++;
                endOfSlot.Add(interval.End);
            }
            else
            {
                endOfSlot[slot] = interval.End;
            }

            _place[interval.Vreg] = new Place(-1, -(_m.FixedFrameBytes + 8 * (slot + 1)));
        }

        _busy = Busy(intervals);
        Rewrite();
        return next * 8;
    }

    /// <summary>The machine registers that hold a value at each instruction, as a set of bits: the ones a reload may not go through there.</summary>
    private ushort[] Busy(List<Interval> intervals)
    {
        var busy = new ushort[_order.Count];
        foreach (var interval in intervals.Where(i => i.Reg >= 0))
            for (var p = interval.Start / 2; p <= interval.End / 2 && p < busy.Length; p++)
                busy[p] |= (ushort)(1 << interval.Reg);
        return busy;
    }

    /// <summary>
    /// Whether, with R0 and R5 given to values like any other register, every instruction that reads or writes a spilled value still has a free register
    /// for each spilled value it touches. Calls, returns and the moves at entry need none: they read and write the slot directly.
    /// </summary>
    private bool EveryReloadHasARegister(List<Interval> intervals)
    {
        var busy = Busy(intervals);
        var spilled = intervals.Where(i => i.Reg < 0).Select(i => i.Vreg).ToHashSet();
        for (var p = 0; p < _order.Count; p++)
        {
            var inst = _order[p];
            if (inst.Kind != MKind.Insn)
                continue;
            var needed = (spilled.Contains(inst.Dst) ? 1 : 0) + (spilled.Contains(inst.Src) && inst.Src != inst.Dst ? 1 : 0);
            if (needed > 0 && Every.Count(r => (busy[p] & (1 << r)) == 0) < needed)
                return false;
        }

        return true;
    }

    // ------------------------------------------------------------------ liveness and intervals

    private List<Interval> BuildIntervals()
    {
        var order = _order;
        var span = new Dictionary<MBlock, (int Start, int End)>();
        foreach (var block in _m.Blocks)
        {
            var start = order.Count;
            order.AddRange(block.Insts);
            span[block] = (start, order.Count - 1);
        }

        var liveness = new Liveness(_m);
        var reads = new List<int>();
        var writes = new List<int>();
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
            foreach (var v in reads.Concat(writes).Where(MFunction.IsVirtual).Distinct())
                ranges[v].Uses++;
        }
        // What was left out for a compared value were instructions that read it: they count as the reads they were, and one more, so that it is
        // not the first to go to the stack for having fewer reads than before.
        foreach (var v in _keep)
            if (ranges.TryGetValue(v, out var kept))
                kept.Uses += 2;

        foreach (var block in _m.Blocks)
        {
            var (start, end) = span[block];
            foreach (var v in liveness.In(block))
                Extend(v, 2 * start);
            foreach (var v in liveness.Out(block))
                Extend(v, 2 * end + 1);
        }

        var calls = Enumerable.Range(0, order.Count).Where(p => order[p].Kind == MKind.Call).ToList();
        foreach (var interval in ranges.Values)
            interval.CrossesCall = calls.Any(c => interval.Start < 2 * c && interval.End > 2 * c);

        // Where each value is needed, for the scan to give it that register if it is free.
        void Want(int vreg, int register)
        {
            if (MFunction.IsVirtual(vreg) && ranges.TryGetValue(vreg, out var interval) && interval.Wanted < 0)
                interval.Wanted = register;
        }

        foreach (var inst in order)
        {
            switch (inst.Kind)
            {
                case MKind.EntryMoves:
                    foreach (var (vreg, index) in inst.Params)
                    {
                        if (ranges.TryGetValue(vreg, out var parameter))
                            (parameter.IsParameter, parameter.Wanted) = (true, index);
                    }

                    break;
                case MKind.Call:
                    for (var i = 0; i < inst.Args.Count; i++)
                    {
                        if (inst.Args[i].Kind == ArgKind.Reg)
                            Want(inst.Args[i].Reg, 1 + i);
                    }

                    break;
                case MKind.Return when inst.Src != MFunction.NoReg:
                    Want(inst.Src, 0);
                    break;
                case MKind.Insn when inst.Opcode == Isa.Alu64(Isa.MOV, Isa.X) && inst.Off == 0 && MFunction.IsVirtual(inst.Dst):
                    if (inst.Src == 0)
                        Want(inst.Dst, 0); // what a call returned
                    else if (MFunction.IsVirtual(inst.Src) && ranges.TryGetValue(inst.Dst, out var copy) && copy.CopyOf < 0)
                        copy.CopyOf = inst.Src;
                    break;
            }
        }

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

    /// <summary>
    /// The scan of the plain translation: R1 to R4 and R6 to R9 in that order, and what lives longest is spilled. Gives each interval a register, or leaves
    /// its <see cref="Interval.Reg"/> at -1: spilled.
    /// </summary>
    private static void ScanPlain(List<Interval> intervals)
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

    /// <summary>The registers a value that no call is in the way of can have when R0 and R5 are registers too: those a call does not keep first.</summary>
    private static readonly int[] Every = [1, 2, 3, 4, 5, 0, 6, 7, 8, 9];

    /// <summary>
    /// Gives each interval a register, or leaves its <see cref="Interval.Reg"/> at -1: spilled. With <paramref name="everyRegister"/>, R0 and R5 are
    /// registers like the others for the values no call is in the way of; the caller does the scan again without them if anything was spilled, since a
    /// spilled value is reloaded through those two.
    /// </summary>
    private static void Scan(List<Interval> intervals, bool everyRegister)
    {
        var byVreg = intervals.ToDictionary(i => i.Vreg);
        var active = new List<Interval>();
        for (var index = 0; index < intervals.Count; index++)
        {
            var current = intervals[index];
            active.RemoveAll(a => a.End < current.Start);

            // R0 is where the moves of the arguments at entry park a value, so a parameter does not live there.
            var allowed = current.CrossesCall ? Preserved
                : !everyRegister ? Volatile.Concat(Preserved).ToArray()
                : current.IsParameter ? Every.Where(r => r != 0).ToArray()
                : Every;
            var taken = active.Select(a => a.Reg).ToHashSet();
            bool Free(int register) => register >= 0 && allowed.Contains(register) && !taken.Contains(register);

            var copied = current.CopyOf >= 0 && byVreg.TryGetValue(current.CopyOf, out var source) ? source.Reg : -1;
            var free = Free(current.Wanted) ? current.Wanted : Free(copied) ? copied : -1;
            if (free < 0)
            {
                // Any free one, but not, if it can be helped, one that a value starting while this one lives is needed in: three arguments each computed
                // into the next one's register are three moves and a fourth to start them.
                var needed = new HashSet<int>();
                for (var later = index + 1; later < intervals.Count && intervals[later].Start <= current.End; later++)
                {
                    if (intervals[later].Wanted >= 0)
                        needed.Add(intervals[later].Wanted);
                }

                free = allowed.FirstOrDefault(r => !taken.Contains(r) && !needed.Contains(r), -1);
                if (free < 0)
                    free = allowed.FirstOrDefault(r => !taken.Contains(r), -1);
            }

            if (free >= 0)
            {
                current.Reg = free;
                active.Add(current);
                continue;
            }

            // Out of registers: spill whichever of the candidates and this one is read and written in the fewest places (of those, the one that lives
            // longest), and give this one its register. Nothing that starts later has a register yet, so the register is free for as long as this one lives.
            var victim = active.Where(a => allowed.Contains(a.Reg)).OrderBy(a => a.Uses).ThenByDescending(a => a.End).FirstOrDefault();
            if (victim is not null && (victim.Uses < current.Uses || (victim.Uses == current.Uses && victim.End > current.End)))
            {
                current.Reg = victim.Reg;
                victim.Reg = -1;
                active.Remove(victim);
                active.Add(current);
            }
        }
    }

    /// <summary>
    /// With spills, R0 is the scratch they are reloaded through, but only at the instructions that touch a spilled value. What a call returned, and what
    /// the function returns, can still stay in R0 for as long as no such instruction is in the way: <c>r1 = r0; if r1 == 0</c> after a lookup is then the
    /// comparison alone.
    /// </summary>
    private void KeepResultsInR0(List<Interval> intervals)
    {
        var spilled = intervals.Where(i => i.Reg < 0).Select(i => i.Vreg).ToHashSet();
        var reads = new List<int>();
        var writes = new List<int>();
        var touchesSpill = new bool[_order.Count];
        for (var p = 0; p < _order.Count; p++)
        {
            reads.Clear();
            writes.Clear();
            _order[p].RegisterUse(reads, writes);
            touchesSpill[p] = _order[p].Kind == MKind.EntryMoves || reads.Concat(writes).Any(spilled.Contains);
        }

        var busyUntil = -1;
        foreach (var interval in intervals)
        {
            if (interval.Reg < 0 || interval.Wanted != 0 || interval.CrossesCall || interval.IsParameter || interval.Start <= busyUntil)
                continue;
            var clear = true;
            for (var p = interval.Start / 2; p <= interval.End / 2 && clear; p++)
                clear = !touchesSpill[p];
            if (!clear)
                continue;
            interval.Reg = 0;
            busyUntil = interval.End;
        }
    }

    // ------------------------------------------------------------------ rewriting onto physical registers

    private void Rewrite()
    {
        _position = 0;
        foreach (var block in _m.Blocks)
        {
            var output = new List<MInst>();
            _held.Clear();
            foreach (var inst in block.Insts)
            {
                switch (inst.Kind)
                {
                    case MKind.Insn:
                        RewriteInsn(inst, output);
                        break;
                    case MKind.EntryMoves:
                        ExpandEntry(inst, output);
                        _held.Clear();
                        break;
                    case MKind.Call:
                        ExpandCall(inst, output);
                        // A call keeps R6 to R9, and what was reloaded there is still there.
                        foreach (var lost in _held.Where(h => h.Value <= 5).Select(h => h.Key).ToList())
                            _held.Remove(lost);
                        break;
                    case MKind.Return:
                        ExpandReturn(inst, output);
                        break;
                    default:
                        // A label: control may come here from a jump earlier in the block, past what was reloaded since.
                        _held.Clear();
                        output.Add(inst);
                        break;
                }

                _position++;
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

    /// <summary>
    /// Puts an instruction on machine registers. A spilled value it reads is reloaded first, and one it writes stored after, through a register that holds
    /// nothing there: the one the value is still in from an earlier reload in the block, or a free one (one a call keeps, if there is one, so that the
    /// value is still there after a call), or R0 and R5 where those are kept aside. The value then stays in that register for the instructions that follow,
    /// until the register is written.
    /// </summary>
    private void RewriteInsn(MInst inst, List<MInst> output)
    {
        var (dstRead, dstWrite, srcRead, srcWrite) = Roles(inst);
        var before = new List<MInst>();
        var after = new List<MInst>();
        var scratch = new Dictionary<int, int>();
        var loaded = new HashSet<int>();
        var stored = new HashSet<int>();
        var busy = _position < _busy.Length ? _busy[_position] : (ushort)0xFFFF;
        bool Free(int register) => (busy & (1 << register)) == 0 && !scratch.ContainsValue(register);

        int Map(int reg, bool read, bool write)
        {
            if (!MFunction.IsVirtual(reg))
                return reg;
            var place = _place[reg];
            if (place.InRegister)
                return place.Reg;

            if (!scratch.TryGetValue(reg, out var s))
            {
                if (_spills == Spills.ThroughScratch)
                {
                    s = scratch.Count == 0 ? ScratchA : ScratchB;
                }
                else if (_held.TryGetValue(reg, out var still) && Free(still))
                {
                    s = still;
                    loaded.Add(reg); // it is there already
                }
                else
                {
                    s = Preserved.Concat(Every).Where(r => Free(r) && !_held.ContainsValue(r)).DefaultIfEmpty(-1).First();
                    if (s < 0)
                        s = Preserved.Concat(Every).Where(Free).DefaultIfEmpty(-1).First();
                    if (s < 0)
                        s = scratch.ContainsValue(ScratchA) ? ScratchB : ScratchA;
                }

                scratch[reg] = s;
            }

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

        // What the instruction wrote no longer holds what was reloaded there; what it reloaded or computed for a spilled value does.
        foreach (var written in new[] { dstWrite ? dst : MFunction.NoReg, srcWrite ? src : MFunction.NoReg })
            foreach (var lost in _held.Where(h => h.Value == written).Select(h => h.Key).ToList())
                _held.Remove(lost);
        if (_spills == Spills.ThroughScratch)
            return;
        foreach (var (value, register) in scratch)
        {
            foreach (var other in _held.Where(h => h.Value == register && h.Key != value).Select(h => h.Key).ToList())
                _held.Remove(other);
            _held[value] = register;
        }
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
            else if (inst.Is32Return)
                // The lower half alone, which clears the upper one as the 32-bit move does: what a function returns as 32 bits has its upper half clear, and
                // its callers rely on that.
                output.Add(New(Isa.Load(4), 0, MFunction.Reg10, place.Offset, loc: inst.Loc));
            else
                output.Add(Reload(0, place.Offset, inst.Loc));
        }

        output.Add(New((byte)(Isa.JMP | Isa.EXIT), loc: inst.Loc));
    }
}

/// <summary>How a value that has no register is reloaded where it is used.</summary>
internal enum Spills
{
    /// <summary>Through R0 and R5, which are kept aside for it, at each use.</summary>
    ThroughScratch,

    /// <summary>Through any register that holds nothing there, and it stays in it for the uses that follow. R0 and R5 are still kept aside.</summary>
    ThroughAny,

    /// <summary>The same, and R0 and R5 are given to values like any other register, where every reload then still has a register to go through.</summary>
    ThroughAnyWithEveryRegister,
}
