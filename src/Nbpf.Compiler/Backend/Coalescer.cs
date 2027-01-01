namespace Nbpf.Compiler.Backend;

/// <summary>
/// Removes the copies between virtual registers that a value does not need, before registers are allocated.
/// <para>The selector gives every value a register of its own and copies into it: the left operand of a two-address operation, the value a phi takes on
/// each edge, a 32-bit value widened. Most of those copies are between two registers that are never needed at the same time, and then the two can be one
/// register and the copy nothing (<see cref="Run"/>). Two registers are needed at the same time when one is written where the other still holds a value
/// that is read later, except by the copy itself: that is the only thing that keeps them apart.</para>
/// <para>First (<see cref="WidenCleanMoves"/>), a 32-bit move, which exists to clear the upper half of a register, is made a plain copy where the upper
/// half is clear already: every write of the source that can be the last before the move is one that clears it (a 32-bit operation, a load of four bytes
/// or less, a byte swap to 16 or 32 bits). That is where <c>w1 = w1</c> came from.</para>
/// </summary>
internal static class Coalescer
{
    private const byte Mov64 = Isa.ALU64 | Isa.MOV | Isa.X, Mov32 = Isa.ALU | Isa.MOV | Isa.X;

    private static bool IsCopy(MInst inst) =>
        inst is { Kind: MKind.Insn, Opcode: Mov64, Off: 0 } && MFunction.IsVirtual(inst.Dst) && MFunction.IsVirtual(inst.Src);

    // ------------------------------------------------------------------ 32-bit moves of values that are 32 bits already

    /// <summary>Whether a write leaves the upper half of its destination zero, whatever was there: null when that depends on the register it copies.</summary>
    private static bool? ClearsUpperHalf(MInst inst)
    {
        if (inst.Kind != MKind.Insn)
            return false; // a parameter, as the caller left it
        var op = inst.Opcode & 0xF0;
        switch (Isa.Class(inst.Opcode))
        {
            case Isa.ALU:
                return op != Isa.END || inst.Imm != 64; // every 32-bit operation; a swap to 16 or 32 bits
            case Isa.ALU64 when op == Isa.MOV && (inst.Opcode & Isa.X) == 0:
                return inst.Imm >= 0; // the immediate is sign-extended
            case Isa.ALU64 when inst.Opcode == Mov64 && inst.Off == 0:
                return MFunction.IsVirtual(inst.Src) ? null : false;
            case Isa.ALU64 when op == Isa.AND && (inst.Opcode & Isa.X) == 0:
                return inst.Imm >= 0;
            case Isa.ALU64 when op == Isa.RSH && (inst.Opcode & Isa.X) == 0:
                return inst.Imm >= 32;
            case Isa.LDX:
                return (inst.Opcode & 0x18) != Isa.DW;
            default:
                return false;
        }
    }

    /// <summary>
    /// Makes <c>wA = wB</c> the copy <c>rA = rB</c> where the upper half of B is zero already: where every write of B that can be the last one before the
    /// move leaves it zero. That is asked forward over the function, a block starting with the registers that are clear at every jump to it, so that a
    /// register copied whole from a parameter and then put through 32-bit arithmetic is clear after the arithmetic, though not all its writes clear it.
    /// </summary>
    internal static void WidenCleanMoves(MFunction function)
    {
        // The registers whose upper half is zero where each block starts; a block no jump has reached yet says nothing.
        var atStart = new Dictionary<MBlock, HashSet<int>> { [function.Blocks[0]] = [] };
        bool changed;
        do
        {
            changed = false;
            var arriving = new Dictionary<MBlock, HashSet<int>>();
            foreach (var block in function.Blocks)
            {
                if (atStart.TryGetValue(block, out var start))
                    Walk(block, start, arriving, widen: false);
            }

            foreach (var (block, clear) in arriving)
            {
                if (block == function.Blocks[0])
                    clear.Clear(); // and entered from outside, with nothing known
                if (atStart.TryGetValue(block, out var before) && before.SetEquals(clear))
                    continue;
                atStart[block] = clear;
                changed = true;
            }
        }
        while (changed);

        foreach (var block in function.Blocks)
        {
            if (atStart.TryGetValue(block, out var start))
                Walk(block, start, [], widen: true);
        }
    }

    /// <summary>
    /// Goes through a block with the registers whose upper half is zero, leaves at each jump to another block what is clear there (what every jump to that
    /// block agrees on), and with <paramref name="widen"/> makes the 32-bit moves of clear registers plain copies.
    /// </summary>
    private static void Walk(MBlock block, HashSet<int> start, Dictionary<MBlock, HashSet<int>> arriving, bool widen)
    {
        var clear = new HashSet<int>(start);
        var atLabel = new Dictionary<int, HashSet<int>>();
        var reads = new List<int>();
        var writes = new List<int>();
        MInst? previous = null;
        foreach (var inst in block.Insts)
        {
            if (inst.Kind == MKind.Label)
            {
                // Reached by falling into it and by the jumps to it, which are all earlier in the block.
                if (atLabel.TryGetValue(inst.LabelId, out var jumped))
                    clear.IntersectWith(jumped);
                previous = inst;
                continue;
            }

            if (widen)
            {
                if (inst is { Kind: MKind.Insn, Opcode: Mov32, Off: 0 } && clear.Contains(inst.Src))
                    inst.Opcode = Mov64;
                // The same for the move into R0 of a 32-bit value that is returned: `w0 = w0` before an exit was this.
                else if (inst is { Kind: MKind.Return, Is32Return: true } && clear.Contains(inst.Src))
                    inst.Is32Return = false;
            }

            reads.Clear();
            writes.Clear();
            inst.RegisterUse(reads, writes);
            // What a function of the program returns as 32 bits comes back with its upper half clear: every return of one is a 32-bit move into R0, or the
            // move of a value that is clear already. (A helper's result is 64 bits, whatever the program makes of it.)
            var returnedClear = previous is { Kind: MKind.Call, RelocKind: RelocKind.Call, RelocTarget: Ir.IrFunction { ReturnShape: Ir.IrShape.I32 } }
                && inst is { Kind: MKind.Insn, Opcode: Mov64, Off: 0, Src: 0 };
            previous = inst;
            foreach (var written in writes.Where(MFunction.IsVirtual))
            {
                // The destination field is the only register an instruction can clear; whatever else is written (the source of a fetching atomic) is not known.
                var clears = returnedClear ? true : written == inst.Dst ? ClearsUpperHalf(inst) : false;
                if (clears ?? clear.Contains(inst.Src))
                    clear.Add(written);
                else
                    clear.Remove(written);
            }

            // What is clear here is clear where this jumps to, if every other jump there agrees.
            if (inst.Target is { } target)
            {
                if (arriving.TryGetValue(target, out var there))
                    there.IntersectWith(clear);
                else
                    arriving[target] = new HashSet<int>(clear);
            }
            else if (inst.Kind == MKind.Insn && Isa.Class(inst.Opcode) is Isa.JMP or Isa.JMP32 && inst.LabelId >= 0)
            {
                if (atLabel.TryGetValue(inst.LabelId, out var there))
                    there.IntersectWith(clear);
                else
                    atLabel[inst.LabelId] = new HashSet<int>(clear);
            }
        }
    }
    /// <summary>
    /// Makes <c>wA = wB</c> the copy <c>rA = rB</c> where the upper half of A is never looked at afterwards: what follows it, on every path, is 32-bit
    /// arithmetic and comparisons, stores of four bytes or less, a 32-bit return, or something that overwrites A or shifts its upper half out. What the
    /// upper half holds is then of no consequence, and the move that cleared it was for nothing. This is the <c>(uint)</c> of a 64-bit value (a field of a
    /// tracing context, what a helper returned) that is then compared, stored or computed with as 32 bits.
    /// <para>It is liveness, of upper halves: going backward, the upper half of a register is needed where an instruction reads all 64 bits of it (64-bit
    /// arithmetic whose result's upper half is needed, a 64-bit comparison, an address, an 8-byte store, an argument), and stops being needed where the
    /// register is written.</para>
    /// </summary>
    internal static void WidenMovesReadAsHalves(MFunction function)
    {
        var needed = function.Blocks.ToDictionary(b => b, _ => new HashSet<int>());
        bool changed;
        do
        {
            changed = false;
            foreach (var block in Enumerable.Reverse(function.Blocks))
            {
                var live = UpperHalvesNeeded(block, needed, null);
                if (live.Count != needed[block].Count)
                {
                    needed[block] = live;
                    changed = true;
                }
            }
        }
        while (changed);

        foreach (var block in function.Blocks)
        {
            UpperHalvesNeeded(block, needed, (inst, after) =>
            {
                if (inst is { Kind: MKind.Insn, Opcode: Mov32, Off: 0 } && MFunction.IsVirtual(inst.Dst) && MFunction.IsVirtual(inst.Src) && !after.Contains(inst.Dst))
                    inst.Opcode = Mov64;
            });
        }
    }

    /// <summary>
    /// Walks a block backward and returns the virtual registers whose upper half is needed at its start. <paramref name="visit"/> is given each instruction
    /// with the set as it is after the instruction.
    /// </summary>
    private static HashSet<int> UpperHalvesNeeded(MBlock block, Dictionary<MBlock, HashSet<int>> atStart, Action<MInst, HashSet<int>>? visit)
    {
        var live = new HashSet<int>();
        var atLabel = new Dictionary<int, HashSet<int>>();
        void Need(int register)
        {
            if (MFunction.IsVirtual(register))
                live.Add(register);
        }

        for (var i = block.Insts.Count - 1; i >= 0; i--)
        {
            var inst = block.Insts[i];
            switch (inst.Kind)
            {
                case MKind.Label:
                    atLabel[inst.LabelId] = [.. live];
                    continue;
                case MKind.Return:
                    live.Clear();
                    visit?.Invoke(inst, live);
                    if (!inst.Is32Return)
                        Need(inst.Src);
                    continue;
                case MKind.Call:
                    visit?.Invoke(inst, live);
                    foreach (var argument in inst.Args.Where(a => a.Kind == ArgKind.Reg))
                        Need(argument.Reg); // the callee may read all of it
                    continue;
                case MKind.EntryMoves:
                    visit?.Invoke(inst, live);
                    foreach (var (register, _) in inst.Params)
                        live.Remove(register);
                    continue;
            }

            if (inst.IsJump)
            {
                var there = inst.Target is not null ? atStart[inst.Target] : atLabel[inst.LabelId];
                if (inst.IsUnconditionalJump)
                    live = [.. there];
                else
                    live.UnionWith(there);
            }

            visit?.Invoke(inst, live);
            var op = inst.Opcode & 0xF0;
            var fromRegister = (inst.Opcode & Isa.X) != 0;
            var wide = (inst.Opcode & 0x18) == Isa.DW;
            switch (Isa.Class(inst.Opcode))
            {
                case Isa.ALU when op == Isa.END && inst.Imm == 64:
                    Need(inst.Dst); // a swap of all eight bytes
                    break;
                case Isa.ALU:
                    live.Remove(inst.Dst); // the result's upper half is zero, whatever the operands' were
                    break;
                case Isa.ALU64 when op == Isa.MOV:
                    // A copy needs of its source what is needed of the copy; a cast and a constant need nothing of what was there.
                    var copied = live.Remove(inst.Dst);
                    if (fromRegister && (copied || inst.Off != 0))
                        Need(inst.Src);
                    break;
                case Isa.ALU64 when op == Isa.LSH && !fromRegister && inst.Imm >= 32:
                    live.Remove(inst.Dst); // the upper half is shifted out
                    break;
                case Isa.ALU64 when op is Isa.ADD or Isa.SUB or Isa.MUL or Isa.AND or Isa.OR or Isa.XOR or Isa.LSH:
                    // The lower half of the result comes from the lower halves alone; its upper half needs all of both.
                    if (fromRegister && live.Contains(inst.Dst))
                        Need(inst.Src);
                    break;
                case Isa.ALU64 when op == Isa.NEG:
                    break;
                case Isa.ALU64:
                    // A shift right, a division, a remainder: even the lower half of the result comes from the upper halves.
                    Need(inst.Dst);
                    if (fromRegister)
                        Need(inst.Src);
                    break;
                case Isa.LDX:
                    live.Remove(inst.Dst);
                    Need(inst.Src);
                    break;
                case Isa.LD:
                    live.Remove(inst.Dst);
                    break;
                case Isa.ST:
                    Need(inst.Dst);
                    break;
                case Isa.STX:
                    if ((inst.Opcode & 0xE0) == Isa.ATOMIC && (inst.Imm & Isa.AtomicFetch) != 0)
                        live.Remove(inst.Src); // the old value comes back in it
                    Need(inst.Dst);
                    if (wide)
                        Need(inst.Src);
                    break;
                case Isa.JMP when inst.IsJump && !inst.IsUnconditionalJump:
                    Need(inst.Dst);
                    if (fromRegister)
                        Need(inst.Src);
                    break;
            }
        }

        return live;
    }

    // ------------------------------------------------------------------ coalescing

    internal static void Run(MFunction function)
    {
        var interference = Interference(function);
        var merged = new Dictionary<int, int>();
        int Of(int register)
        {
            while (merged.TryGetValue(register, out var into))
                register = into;
            return register;
        }

        bool Interfere(int a, int b) => interference.TryGetValue(a, out var with) && with.Contains(b);

        foreach (var block in function.Blocks)
        {
            foreach (var inst in block.Insts.Where(IsCopy))
            {
                var (keep, gone) = (Of(inst.Src), Of(inst.Dst));
                if (keep == gone || Interfere(keep, gone))
                    continue;

                // One register from here on: whatever either was kept apart from, it is.
                merged[gone] = keep;
                if (interference.Remove(gone, out var apart))
                {
                    var mine = interference.TryGetValue(keep, out var existing) ? existing : interference[keep] = [];
                    foreach (var other in apart)
                    {
                        mine.Add(other);
                        var theirs = interference[other];
                        theirs.Remove(gone);
                        theirs.Add(keep);
                    }
                }
            }
        }

        if (merged.Count == 0)
            return;

        foreach (var block in function.Blocks)
        {
            foreach (var inst in block.Insts)
            {
                if (MFunction.IsVirtual(inst.Dst))
                    inst.Dst = Of(inst.Dst);
                if (MFunction.IsVirtual(inst.Src))
                    inst.Src = Of(inst.Src);
                for (var i = 0; i < inst.Args.Count; i++)
                {
                    if (inst.Args[i].Kind == ArgKind.Reg && MFunction.IsVirtual(inst.Args[i].Reg))
                        inst.Args[i] = inst.Args[i] with { Reg = Of(inst.Args[i].Reg) };
                }

                for (var i = 0; i < inst.Params.Count; i++)
                    inst.Params[i] = (Of(inst.Params[i].Reg), inst.Params[i].Index);
            }

            block.Insts.RemoveAll(i => IsCopy(i) && i.Dst == i.Src);
        }
    }

    /// <summary>
    /// For each virtual register, the ones it cannot share a register with: those that hold a value read later at a point where it is written. The register a
    /// copy reads is left out at that copy, which is what lets the two be merged.
    /// </summary>
    private static Dictionary<int, HashSet<int>> Interference(MFunction function)
    {
        var liveness = new Liveness(function);
        var interference = new Dictionary<int, HashSet<int>>();
        void Apart(int a, int b)
        {
            (interference.TryGetValue(a, out var first) ? first : interference[a] = []).Add(b);
            (interference.TryGetValue(b, out var second) ? second : interference[b] = []).Add(a);
        }

        foreach (var block in function.Blocks)
        {
            liveness.Walk(block, (inst, live, writes) =>
            {
                var copied = IsCopy(inst) ? inst.Src : MFunction.NoReg;
                foreach (var written in writes)
                {
                    foreach (var other in live)
                    {
                        if (other != written && other != copied)
                            Apart(written, other);
                    }

                    // What one instruction writes besides (the entry's parameters) cannot share either.
                    foreach (var other in writes)
                    {
                        if (other != written)
                            Apart(written, other);
                    }
                }
            });
        }

        return interference;
    }
}
/// <summary>
/// Which virtual registers hold a value that is read later, at the start and the end of each block, and at every instruction in between.
/// <para>A block is not a straight line: a packet check jumps out of the middle of one to where the read failed, and a comparison made into a value jumps
/// forward over a move, to a label further down the same block. So a block is walked backward from its end, taking in at each jump what is live where the
/// jump goes.</para>
/// </summary>
internal sealed class Liveness
{
    private readonly Dictionary<MBlock, HashSet<int>> _in;

    internal Liveness(MFunction function)
    {
        _in = function.Blocks.ToDictionary(b => b, _ => new HashSet<int>());
        bool changed;
        do
        {
            changed = false;
            foreach (var block in Enumerable.Reverse(function.Blocks))
            {
                var live = Walk(block, null);
                if (live.Count != _in[block].Count)
                {
                    _in[block] = live;
                    changed = true;
                }
            }
        }
        while (changed);
    }

    /// <summary>The registers live where <paramref name="block"/> starts.</summary>
    internal IReadOnlySet<int> In(MBlock block) => _in[block];

    /// <summary>The registers live where control leaves <paramref name="block"/>, by any of its jumps.</summary>
    internal HashSet<int> Out(MBlock block)
    {
        var live = new HashSet<int>();
        foreach (var successor in block.Successors)
            live.UnionWith(_in[successor]);
        return live;
    }

    /// <summary>
    /// Walks a block backward and returns what is live at its start. <paramref name="visit"/> is given each instruction with what is live after it, and the
    /// registers it writes.
    /// </summary>
    internal HashSet<int> Walk(MBlock block, Action<MInst, HashSet<int>, List<int>>? visit)
    {
        var live = new HashSet<int>();
        var atLabel = new Dictionary<int, HashSet<int>>();
        var reads = new List<int>();
        var writes = new List<int>();
        for (var i = block.Insts.Count - 1; i >= 0; i--)
        {
            var inst = block.Insts[i];
            if (inst.Kind == MKind.Label)
            {
                atLabel[inst.LabelId] = [.. live];
                continue;
            }

            if (inst.IsJump)
            {
                // What is live after a jump is what is live where it goes, and for a conditional one where it falls through to as well.
                HashSet<int> there;
                if (inst.Target is not null)
                    there = _in[inst.Target];
                else if (!atLabel.TryGetValue(inst.LabelId, out there!))
                    throw new InvalidOperationException("internal compiler error: a jump inside a block goes backward to its label.");
                if (inst.IsUnconditionalJump)
                    live = [.. there];
                else
                    live.UnionWith(there);
            }
            else if (inst.Kind == MKind.Return)
            {
                live.Clear();
            }

            reads.Clear();
            writes.Clear();
            inst.RegisterUse(reads, writes);
            writes.RemoveAll(w => !MFunction.IsVirtual(w));
            visit?.Invoke(inst, live, writes);
            foreach (var written in writes)
                live.Remove(written);
            foreach (var read in reads.Where(MFunction.IsVirtual))
                live.Add(read);
        }

        return live;
    }
}
