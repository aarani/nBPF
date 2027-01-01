using System.Numerics;
using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Backend;

internal sealed partial class Selector
{
    private const int MaxPacketOffset = 0xFFFF;

    /// <summary>A pointer the context holds: read from it, or copied from an earlier read the bounds analysis says to use (<see cref="IrInst.Reuses"/>).</summary>
    private void ContextPointer(IrInst inst, int dst)
    {
        if (inst.Reuses is { } earlier)
            Mov(dst, Reg(earlier), false);
        else
            Emit(Isa.Load(inst.Sub), dst, Reg(inst.Operands[0]), (int)inst.Imm);
    }

    private void Select(IrInst inst, IrBlock block)
    {
        switch (inst.Op)
        {
            case Op.Param or Op.Phi or Op.MapRef:
                break;
            case Op.Undef or Op.Refine or Op.MapValueRef or Op.InnerMap:
                RegsOf(inst);
                break;
            case Op.Const:
                MovImm(Reg(inst), inst.Imm, Is32(inst));
                break;
            case Op.Binary:
                SelectBinary(inst);
                break;
            case Op.Unary:
                SelectUnary(inst);
                break;
            case Op.Convert:
                SelectConvert(inst);
                break;
            case Op.Compare:
                // A program that ignores whether a map update or delete worked pays nothing for the answer.
                var ignored = inst.Operands[0].Op is Op.MapUpdate or Op.MapDelete && !_uses.ContainsKey(inst);
                if (!ignored && !_fusedCompares.Contains(inst))
                    SelectCompareValue(inst);
                break;
            case Op.Bswap:
                var swapped = Reg(inst);
                // A swap to 16 or 32 bits reads the low bits alone and clears the rest itself, so the copy need not.
                Mov(swapped, Reg(inst.Operands[0]), inst.Imm != 64 && !_fn.Optimize);
                Emit((byte)(Isa.ALU | Isa.END | Isa.X), swapped, imm: (int)inst.Imm);
                break;
            case Op.StackAddr:
                var address = Reg(inst);
                Mov(address, Reg10, false);
                var frame = _m.SlotOffsets[(IrSlot)inst.Aux!] + (int)inst.Imm;
                if (frame != 0)
                    AluImm(Isa.ADD, address, frame, false);
                break;
            case Op.GlobalAddr:
                Add(new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = Reg(inst), RelocKind = RelocKind.GlobalData, RelocTarget = inst.Aux });
                break;
            case Op.KsymAddr:
                Add(new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = Reg(inst), RelocKind = RelocKind.Ksym, RelocTarget = inst.Aux });
                break;
            case Op.LocalTypeId:
                var localId = Emit(Isa.Alu64(Isa.MOV, Isa.K), Reg(inst), imm: 0); // the object writer puts the id in
                localId.RelocKind = RelocKind.CoreTypeIdLocal;
                localId.RelocTarget = inst.Aux;
                break;
            case Op.KernelTypeId:
                var typeId = Emit(Isa.Alu64(Isa.MOV, Isa.K), Reg(inst), imm: 0);
                typeId.RelocKind = RelocKind.CoreTypeId;
                typeId.RelocTarget = inst.Aux;
                break;
            case Op.FuncAddr:
                Add(new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = Reg(inst), RelocKind = RelocKind.Function, RelocTarget = inst.Aux });
                break;
            case Op.KernelFieldValue:
                // A constant the loader replaces: a mov of the pinned kernel's value, carrying the relocation.
                var relocated = Emit(Isa.Alu64(Isa.MOV, Isa.K), Reg(inst), imm: checked((int)inst.Imm));
                relocated.RelocKind = inst.Sub switch { 1 => RelocKind.CoreFieldSize, 2 => RelocKind.CoreFieldExists, 4 => RelocKind.CoreFieldLShift, _ => RelocKind.CoreFieldRShift };
                relocated.RelocTarget = inst.Aux;
                break;
            case Op.KernelFieldAddr:
                // pointer + offset, where the offset is the one the loader's CO-RE relocation rewrites. The add stays
                // even for offset 0: it is what the relocation names.
                var fieldAddress = Reg(inst);
                Mov(fieldAddress, Reg(inst.Operands[0]), false);
                var offsetAdd = Emit(Isa.Alu64(Isa.ADD, Isa.K), fieldAddress, imm: checked((int)inst.Imm));
                offsetAdd.RelocKind = RelocKind.CoreFieldOffset;
                offsetAdd.RelocTarget = inst.Aux;
                break;
            case Op.Load:
                SelectLoad(inst);
                break;
            case Op.Store:
                SelectStore(inst);
                break;
            case Op.MemZero:
                Zero(inst.Operands[0], (int)inst.Imm);
                break;
            case Op.PacketOf:
                var data = RegsOf(inst);
                ContextPointer(inst, data[0]); // the first of the context's two pointers
                // One past the end: the next field, or for the metadata before a packet the packet's start.
                Emit(Isa.Load(inst.Sub), data[1], Reg(inst.Operands[0]), inst.Aux is Frontend.PacketMetadata metadata ? metadata.End : (int)inst.Imm + inst.Sub);
                break;
            case Op.PacketHas or Op.PacketTryRead:
                SelectPacketCheck(inst, block);
                break;
            case Op.PacketData or Op.PacketDataEnd:
                ContextPointer(inst, Reg(inst));
                break;
            case Op.PacketRefAt:
                var cursor = RegsOf(inst.Operands[0]);
                var at = Reg(inst);
                if (inst.Aux is Analysis.PacketCover cover && !TryImm(inst.Operands[1], out _))
                {
                    // The pointer the check compared, plus how far past it this is: the verifier knows the range of that pointer, not of one built again.
                    var (compared, past) = _checked[cover.Check];
                    Mov(at, compared, false);
                    if (past + cover.Delta != 0)
                        AluImm(Isa.ADD, at, checked((int)(past + cover.Delta)), false);
                }
                else if (TryImm(inst.Operands[1], out var constant))
                {
                    Mov(at, cursor[0], false);
                    if (constant != 0)
                        AluImm(Isa.ADD, at, constant, false);
                }
                else
                {
                    var wide = _m.NewVirtual();
                    Mov(wide, Reg(inst.Operands[1]), true);
                    Mov(at, cursor[0], false);
                    AluReg(Isa.ADD, at, wide, false);
                }

                break;
            case Op.MapLookup:
                SelectMapCall(inst, helper: 1, withValue: false);
                break;
            case Op.RingbufReserve:
                SelectRingbufReserve(inst);
                break;
            case Op.MapUpdate:
                SelectMapCall(inst, helper: 2, withValue: true);
                break;
            case Op.MapDelete:
                SelectMapCall(inst, helper: 3, withValue: false);
                break;
            case Op.ArenaCast:
                SelectArenaCast(inst);
                break;
            case Op.AtomicAdd:
                SelectAtomic(inst);
                break;
            case Op.CallKfunc:
                SelectKfuncCall(inst);
                break;
            case Op.CallHelper:
                SelectHelperCall(inst);
                break;
            case Op.Call:
                SelectCall(inst);
                break;
            case Op.Jump:
                EmitPhiCopies(block, inst.Targets[0], OccurrenceOf(inst, 0));
                JumpToBlock(Isa.Jmp(Isa.JA, Isa.K, false), _blocks[inst.Targets[0]]);
                break;
            case Op.Branch:
                SelectBranch(inst, block);
                break;
            case Op.Switch:
                var selector = Reg(inst.Operands[0]);
                for (var i = 0; i < inst.Targets.Count - 1; i++)
                    JumpToBlock(Isa.Jmp(Isa.JEQ, Isa.K, true), EdgeTarget(block, inst.Targets[i], OccurrenceOf(inst, i)), selector, imm: i);
                JumpToBlock(Isa.Jmp(Isa.JA, Isa.K, false), EdgeTarget(block, inst.Targets[^1], OccurrenceOf(inst, inst.Targets.Count - 1)));
                break;
            case Op.Return:
                var returned = inst.Operands.Count > 0 ? inst.Operands[0] : null;
                var hasImm = returned is not null && TryImm(returned, out _);
                Add(new MInst
                {
                    Kind = MKind.Return,
                    Src = returned is null || hasImm ? MFunction.NoReg : Reg(returned),
                    Imm = hasImm && TryImm(returned!, out var immediate) ? immediate : 0,
                    Is32Return = returned is not null && Is32(returned),
                });
                break;
            case Op.Unreachable:
                Add(new MInst { Kind = MKind.Return, Src = MFunction.NoReg });
                break;
            default:
                Fail(DiagnosticCodes.BackendLimit, $"the backend cannot lower the IR operation {inst.Op}.");
                break;
        }
    }

    // ------------------------------------------------------------------ arithmetic

    /// <summary>
    /// <c>dst = value</c>. A register copied as the left side of a 32-bit operation needs no zero-extension:
    /// the 32-bit ALU instruction that follows clears the upper half itself. A conversion, which exists to
    /// clear it, asks for the 32-bit move.
    /// </summary>
    private void LoadOperand(int dst, IrInst value, bool is32, bool zeroExtend = true)
    {
        if (value.Op == Op.Const)
            MovImm(dst, value.Imm, is32);
        else
            Mov(dst, Reg(value), is32 && zeroExtend);
    }

    private void SelectBinary(IrInst inst)
    {
        var is32 = Is32(inst);
        // C# divides a pointer difference by the size of the element, signed, even when that is 1, and a signed division by a power of two is shifts.
        // A divisor narrowed to 32 bits from 2^31 or more is not that power of two any more: it is left to the division below.
        if (inst.BinOp == BinOp.SDiv && ShiftOf(inst.Operands[1]) is { } shift && shift < (is32 ? 31 : 63))
        {
            DivideByPowerOfTwo(inst, shift);
            return;
        }

        if (inst.BinOp is BinOp.SDiv or BinOp.SRem)
        {
            Fail(DiagnosticCodes.SignedDivision,
                "signed division and remainder need ISA v4 (kernel 6.6): eBPF v3 can only divide unsigned values. Divide unsigned operands (cast to uint or ulong), or compile for v4.");
            return;
        }

        var op = inst.BinOp switch
        {
            BinOp.Add => Isa.ADD,
            BinOp.Sub => Isa.SUB,
            BinOp.Mul => Isa.MUL,
            BinOp.UDiv => Isa.DIV,
            BinOp.URem => Isa.MOD,
            BinOp.And => Isa.AND,
            BinOp.Or => Isa.OR,
            BinOp.Xor => Isa.XOR,
            BinOp.Shl => Isa.LSH,
            BinOp.SShr => Isa.ARSH,
            _ => Isa.RSH,
        };

        var (a, b) = (inst.Operands[0], inst.Operands[1]);
        if (op is Isa.ADD or Isa.MUL or Isa.AND or Isa.OR or Isa.XOR && a.Op == Op.Const && b.Op != Op.Const)
            (a, b) = (b, a);

        var dst = Reg(inst);
        LoadOperand(dst, a, is32, zeroExtend: false);
        if (op == Isa.AND && is32 && b.Op == Op.Const && KeptWhole(a, inst.Block, (uint)(int)b.Imm))
            return; // a comparison the program made left nothing for the mask to clear

        if (op == Isa.SUB && inst is { Shape: IrShape.Ptr, Kind: PtrKind.Stack or PtrKind.Mixed })
        {
            MoveBack(dst, b);
        }
        // A division by the immediate 0 is refused by the verifier; by a register that holds 0 it is defined (the quotient is 0, the remainder the dividend).
        // No C# program divides by a literal zero, but a divisor the optimizer folded to one has to keep meaning what it meant.
        else if (TryImm(b, out var imm) && !(op is Isa.DIV or Isa.MOD && imm == 0))
        {
            if (op is Isa.LSH or Isa.RSH or Isa.ARSH)
                imm &= is32 ? 31 : 63;
            AluImm(op, dst, imm, is32);
        }
        else
        {
            AluReg(op, dst, Reg(b), is32);
        }
    }

    /// <summary>
    /// Moves a pointer into the stack back by <paramref name="by"/>. The verifier refuses a subtraction from a stack pointer ("subtraction from stack
    /// pointer prohibited"), so the negated value is added: a constant as an immediate, and another value as what subtracting it from zero gives, which is how
    /// the verifier keeps its bounds (it forgets those of a negated register before 6.x). A pointer of mixed kinds, such as a callee's parameter, may be into
    /// the stack; a packet pointer is left alone, whose checked range a subtraction keeps and an addition of an unknown value does not.
    /// </summary>
    private void MoveBack(int pointer, IrInst by)
    {
        if (ConstantOf(by) is { } constant && constant is > int.MinValue and <= int.MaxValue)
        {
            AluImm(Isa.ADD, pointer, (int)-constant, false);
            return;
        }

        var negated = _m.NewVirtual();
        MovImm(negated, 0, false);
        AluReg(Isa.SUB, negated, Reg(by), false);
        AluReg(Isa.ADD, pointer, negated, false);
    }

    /// <summary>The value of a constant, through the conversions C# widens one with.</summary>
    private static long? ConstantOf(IrInst value) => value.Op switch
    {
        Op.Const => value.Shape == IrShape.I32 ? (int)value.Imm : value.Imm,
        Op.Convert when value.ConvKind is ConvKind.SExt64 => ConstantOf(value.Operands[0]),
        Op.Convert when value.ConvKind is ConvKind.ZExt64 => ConstantOf(value.Operands[0]) is { } inner ? (uint)inner : null,
        _ => null,
    };

    private void SelectUnary(IrInst inst)
    {
        var is32 = Is32(inst);
        var dst = Reg(inst);
        LoadOperand(dst, inst.Operands[0], is32, zeroExtend: false);
        if (inst.UnOp == UnOp.Neg)
            Emit(is32 ? Isa.Alu32(Isa.NEG, Isa.K) : Isa.Alu64(Isa.NEG, Isa.K), dst);
        else
            AluImm(Isa.XOR, dst, -1, is32);
    }

    private void SelectConvert(IrInst inst)
    {
        var dst = Reg(inst);
        var source = inst.Operands[0];
        if (source.Op == Op.Const)
        {
            // The conversion of a constant is a constant (C# widens `1` to `1L` this way).
            var value = source.Imm;
            MovImm(dst, inst.ConvKind switch
            {
                ConvKind.ToI32 => (int)value,
                ConvKind.SExt64 => (int)value,
                ConvKind.ZExt64 => (uint)value,
                ConvKind.SExt8 => (sbyte)value,
                ConvKind.SExt16 => (short)value,
                ConvKind.ZExt8 => (byte)value,
                _ => (ushort)value,
            }, Is32(inst));
            return;
        }

        switch (inst.ConvKind)
        {
            case ConvKind.ToI32 or ConvKind.ZExt64:
                LoadOperand(dst, source, true);
                break;
            // The shifts and the mask below discard or clear the upper half themselves: the copy before them need not.
            case ConvKind.SExt64:
                LoadOperand(dst, source, true, zeroExtend: !_fn.Optimize);
                AluImm(Isa.LSH, dst, 32, false);
                AluImm(Isa.ARSH, dst, 32, false);
                break;
            case ConvKind.SExt8 or ConvKind.SExt16:
                var bits = inst.ConvKind == ConvKind.SExt8 ? 24 : 16;
                LoadOperand(dst, source, true, zeroExtend: !_fn.Optimize);
                AluImm(Isa.LSH, dst, bits, true);
                AluImm(Isa.ARSH, dst, bits, true);
                break;
            default:
                LoadOperand(dst, source, true, zeroExtend: !_fn.Optimize);
                if (!KeptWhole(source, inst.Block, inst.ConvKind == ConvKind.ZExt8 ? 0xFFu : 0xFFFFu))
                    AluImm(Isa.AND, dst, inst.ConvKind == ConvKind.ZExt8 ? 0xFF : 0xFFFF, true);
                break;
        }
    }

    /// <summary>The <c>k</c> of a constant <c>2^k</c>, possibly widened or narrowed, or null.</summary>
    private static int? ShiftOf(IrInst divisor)
    {
        var constant = divisor is { Op: Op.Convert, ConvKind: ConvKind.SExt64 or ConvKind.ZExt64 or ConvKind.ToI32 } ? divisor.Operands[0] : divisor;
        return constant.Op == Op.Const && constant.Imm > 0 && BitOperations.IsPow2(constant.Imm) ? BitOperations.Log2((ulong)constant.Imm) : null;
    }

    /// <summary>
    /// <c>x / 2^k</c>, rounding toward zero as C# does: an arithmetic shift rounds down, so a negative <c>x</c> first has <c>2^k - 1</c> added, which is its
    /// sign bit spread over the register and shifted down.
    /// </summary>
    private void DivideByPowerOfTwo(IrInst inst, int shift)
    {
        var is32 = Is32(inst);
        var width = is32 ? 32 : 64;
        var dst = Reg(inst);
        LoadOperand(dst, inst.Operands[0], is32, zeroExtend: false);
        if (shift == 0)
            return;

        var bias = _m.NewVirtual();
        LoadOperand(bias, inst.Operands[0], is32, zeroExtend: false);
        AluImm(Isa.ARSH, bias, width - 1, is32);
        AluImm(Isa.RSH, bias, width - shift, is32);
        AluReg(Isa.ADD, dst, bias, is32);
        AluImm(Isa.ARSH, dst, shift, is32);
    }

    /// <summary>
    /// Whether <paramref name="mask"/> clears no bit <paramref name="value"/> can have where <paramref name="at"/> runs, by what the verifier knows there too
    /// (a mask is often written for the verifier, so it goes only where the verifier has the bound without it).
    /// </summary>
    private bool KeptWhole(IrInst value, IrBlock at, uint mask)
    {
        if (!_fn.Optimize || _fn.IsCallback || value.Shape != IrShape.I32)
            return false;
        var max = _verifierRanges.Max(value, at);
        if (max == uint.MaxValue)
            return false;
        var bits = max == 0 ? 0 : uint.MaxValue >> System.Numerics.BitOperations.LeadingZeroCount(max);
        return (mask & bits) == bits;
    }

    // ------------------------------------------------------------------ comparisons and branches

    private static byte JumpFor(CmpOp op) => op switch
    {
        CmpOp.Eq => Isa.JEQ,
        CmpOp.Ne => Isa.JNE,
        CmpOp.Slt => Isa.JSLT,
        CmpOp.Sle => Isa.JSLE,
        CmpOp.Sgt => Isa.JSGT,
        CmpOp.Sge => Isa.JSGE,
        CmpOp.Ult => Isa.JLT,
        CmpOp.Ule => Isa.JLE,
        CmpOp.Ugt => Isa.JGT,
        _ => Isa.JGE,
    };

    /// <summary>A conditional jump on <paramref name="compare"/>: to a block, or to a label in this one.</summary>
    private void EmitCompareJump(IrInst compare, MBlock? block, int label)
    {
        var (a, b) = (compare.Operands[0], compare.Operands[1]);
        var jump = JumpFor(compare.CmpOp);
        if (a.Op == Op.Const && b.Op != Op.Const)
        {
            (a, b) = (b, a);
            jump = Isa.Swap(jump);
        }

        var is32 = Is32(a) && Is32(b);
        MInst inst;
        if (TryImm(b, out var imm))
            inst = Emit(Isa.Jmp(jump, Isa.K, is32), Reg(a), imm: imm);
        else
            inst = Emit(Isa.Jmp(jump, Isa.X, is32), Reg(a), Reg(b));

        inst.Target = block;
        inst.LabelId = label;
        _compareJumps[compare] = inst;
    }

    private void SelectCompareValue(IrInst compare)
    {
        var dst = Reg(compare);
        var done = NewLabel();
        MovImm(dst, 1, true);
        EmitCompareJump(compare, null, done);
        MovImm(dst, 0, true);
        Label(done);
    }

    private void SelectBranch(IrInst inst, IrBlock block)
    {
        if (_branchesDone.Contains(inst))
            return; // the packet check before it already jumped to both targets

        var condition = inst.Operands[0];
        var whenTrue = EdgeTarget(block, inst.Targets[0], OccurrenceOf(inst, 0));
        var whenFalse = EdgeTarget(block, inst.Targets[1], OccurrenceOf(inst, 1));
        if (_fusedCompares.Contains(condition))
            EmitCompareJump(condition, whenTrue, -1);
        else
            JumpToBlock(Isa.Jmp(Isa.JNE, Isa.K, Is32(condition)), whenTrue, Reg(condition), imm: 0);
        JumpToBlock(Isa.Jmp(Isa.JA, Isa.K, false), whenFalse);
    }

    // ------------------------------------------------------------------ memory

    private static int SizeOf(MemType type) => type switch
    {
        MemType.U8 or MemType.S8 => 1,
        MemType.U16 or MemType.S16 => 2,
        MemType.U32 or MemType.S32 => 4,
        _ => 8,
    };

    /// <summary>Folds constant offsets and stack addresses into one base register and offset.</summary>
    private (int Base, long Off) Fold(IrInst pointer, long extra)
    {
        switch (pointer.Op)
        {
            case Op.StackAddr:
                return (Reg10, _m.SlotOffsets[(IrSlot)pointer.Aux!] + pointer.Imm + extra);
            case Op.Refine or Op.MapValueRef or Op.InnerMap:
                return Fold(pointer.Operands[0], extra);
            // A place in the packet is the pointer its check compared and an offset: the cursor's own register at a constant offset, so a field is read
            // as `*(data + offset + field)` with no pointer made for it.
            case Op.PacketRefAt when TryImm(pointer.Operands[1], out var constant) && constant >= 0:
                return (RegsOf(pointer.Operands[0])[0], constant + extra);
            case Op.PacketRefAt when pointer.Aux is Analysis.PacketCover cover && _checked.TryGetValue(cover.Check, out var compared):
                return (compared.Reg, compared.Off + cover.Delta + extra);
            case Op.Binary when pointer.Shape == IrShape.Ptr && pointer.BinOp is BinOp.Add or BinOp.Sub
                                && pointer.Operands[1].Op == Op.Const:
                var step = pointer.BinOp == BinOp.Add ? pointer.Operands[1].Imm : -pointer.Operands[1].Imm;
                return Fold(pointer.Operands[0], extra + step);
            default:
                return (Reg(pointer), extra);
        }
    }

    /// <summary>
    /// An address a load or store of <paramref name="size"/> bytes can use: the offset must fit 16 bits (of every piece, when it is split),
    /// or the base absorbs it, all but the low three bits, which keep the alignment.
    /// </summary>
    private (int Base, int Off) Address(IrInst pointer, long extra, int size = 1)
    {
        var (baseReg, offset) = Fold(pointer, extra);
        var last = offset % size != 0 && StrictAlignment(pointer, baseReg) ? offset + size - 1 : offset;
        if (offset >= short.MinValue && last <= short.MaxValue)
            return (baseReg, (int)offset);

        var rest = (int)(offset & 7);
        var wide = _m.NewVirtual();
        Mov(wide, baseReg, false);
        MovImmAdd(wide, offset - rest);
        return (wide, rest);
    }

    /// <summary>In a chunked copy, moves the base up to the chunk at <c>off + at</c> once its offset no longer fits 16 bits.</summary>
    private void Reach(ref int baseReg, ref int off, int at)
    {
        if (off + at <= short.MaxValue)
            return;

        var next = _m.NewVirtual();
        Mov(next, baseReg, false);
        AluImm(Isa.ADD, next, off + at, false);
        (baseReg, off) = (next, -at);
    }

    private void MovImmAdd(int reg, long value)
    {
        if (value is >= int.MinValue and <= int.MaxValue)
        {
            AluImm(Isa.ADD, reg, (int)value, false);
            return;
        }

        var temp = _m.NewVirtual();
        MovImm(temp, value, false);
        AluReg(Isa.ADD, reg, temp, false);
    }

    /// <summary>
    /// The verifier requires stack accesses to be aligned to their size. Struct fields at odd offsets are
    /// therefore read as smaller aligned pieces, whenever the base may be the stack.
    /// </summary>
    private bool StrictAlignment(IrInst pointer, int baseReg) =>
        baseReg == Reg10 || pointer.Kind is PtrKind.Stack or PtrKind.Mixed;

    /// <summary>The widest access, of 8 bytes or less, that <paramref name="left"/> bytes at <paramref name="offset"/> can start with.</summary>
    private static int Chunk(int left, int offset, bool strict)
    {
        var chunk = left >= 8 ? 8 : left >= 4 ? 4 : left >= 2 ? 2 : 1;
        while (strict && offset % chunk != 0)
            chunk /= 2;
        return chunk;
    }

    private void LoadSized(int dst, int baseReg, int off, int size, bool strict)
    {
        if (!strict || off % size == 0)
        {
            Emit(Isa.Load(size), dst, baseReg, off);
            return;
        }

        var half = size / 2;
        var high = _m.NewVirtual();
        LoadSized(dst, baseReg, off, half, true);
        LoadSized(high, baseReg, off + half, half, true);
        AluImm(Isa.LSH, high, half * 8, size <= 4);
        AluReg(Isa.OR, dst, high, size <= 4);
    }

    private void StoreSized(int baseReg, int off, int src, int size, bool strict)
    {
        if (!strict || off % size == 0)
        {
            Emit(Isa.Store(size), baseReg, src, off);
            return;
        }

        var half = size / 2;
        var high = _m.NewVirtual();
        Mov(high, src, size <= 4);
        AluImm(Isa.RSH, high, half * 8, size <= 4);
        StoreSized(baseReg, off, src, half, true);
        StoreSized(baseReg, off + half, high, half, true);
    }

    private void SelectLoad(IrInst inst)
    {
        var pointer = inst.Operands[0];
        var size = SizeOf(inst.MemType);
        var dst = Reg(inst);
        if (inst.Aux is KernelFieldRead field)
        {
            // A field of a tracepoint's record: the offset in the load is what the CO-RE relocation rewrites, so it stays one load.
            var load = Emit(Isa.Load(size), dst, Reg(pointer), checked((short)inst.Imm));
            load.RelocKind = RelocKind.CoreFieldOffset;
            load.RelocTarget = field;
        }
        else
        {
            var (baseReg, off) = Address(pointer, inst.Imm, size);
            LoadSized(dst, baseReg, off, size, StrictAlignment(pointer, baseReg));
        }

        if (inst.MemType is MemType.S8 or MemType.S16)
        {
            var bits = inst.MemType == MemType.S8 ? 24 : 16;
            AluImm(Isa.LSH, dst, bits, true);
            AluImm(Isa.ARSH, dst, bits, true);
        }
    }

    private void SelectStore(IrInst inst)
    {
        var pointer = inst.Operands[0];
        var value = inst.Operands[1];
        var size = SizeOf(inst.MemType);
        var (baseReg, off) = Address(pointer, inst.Imm, size);
        var strict = StrictAlignment(pointer, baseReg);
        // The verifier takes a store to the context from a register only.
        if (inst.Aux is not Frontend.ContextStore && pointer.Kind != PtrKind.Ctx && TryImm(value, out var imm) && (!strict || off % size == 0))
            Emit(Isa.StoreImm(size), baseReg, off: off, imm: imm);
        else
            StoreSized(baseReg, off, Reg(value), size, strict);
    }

    private void Zero(IrInst destination, int size)
    {
        var (baseReg, off) = Address(destination, 0);
        var strict = StrictAlignment(destination, baseReg);
        var remaining = size;
        // The context is written from a register only.
        var zero = destination.Kind == PtrKind.Ctx ? _m.NewVirtual() : -1;
        if (zero >= 0)
            MovImm(zero, 0, false);
        for (var at = 0; remaining > 0;)
        {
            var chunk = Chunk(remaining, off + at, strict);
            Reach(ref baseReg, ref off, at);
            if (zero >= 0)
                Emit(Isa.Store(chunk), baseReg, zero, off + at);
            else
                Emit(Isa.StoreImm(chunk), baseReg, off: off + at, imm: 0);
            at += chunk;
            remaining -= chunk;
        }
    }

    private void SelectAtomic(IrInst inst)
    {
        var pointer = inst.Operands[0];
        var size = SizeOf(inst.MemType);
        var (baseReg, off) = Address(pointer, 0);
        var fetch = inst.Imm == 1;
        if (_fn.Optimize && !fetch && inst.Operands[1].Op != Op.Const)
        {
            // A plain add leaves its source as it was, and reads as many bits of it as it adds: the value's own register serves.
            Emit(Isa.Atomic(size), baseReg, Reg(inst.Operands[1]), off, Isa.AtomicAdd);
            return;
        }

        var value = _m.NewVirtual();
        LoadOperand(value, inst.Operands[1], size == 4);
        Emit(Isa.Atomic(size), baseReg, value, off, fetch ? Isa.AtomicAdd | Isa.AtomicFetch : Isa.AtomicAdd);
        if (fetch)
            Mov(Reg(inst), value, size == 4);
    }

    // ------------------------------------------------------------------ packets

    private void SelectPacketCheck(IrInst inst, IrBlock block)
    {
        var cursor = RegsOf(inst.Operands[0]);
        var offset = inst.Operands[1];
        var size = (int)inst.Imm;
        var fail = NewLabel();
        var done = NewLabel();
        var pointer = _m.NewVirtual();

        // When only the next branch looks at the result, fail jumps straight to its false target.
        MBlock? failBlock = null, successBlock = null;
        if (_fusedChecks.TryGetValue(inst, out var branch))
        {
            successBlock = EdgeTarget(block, branch.Targets[0], OccurrenceOf(branch, 0));
            failBlock = EdgeTarget(block, branch.Targets[1], OccurrenceOf(branch, 1));
            _branchesDone.Add(branch);
            // A failed TryRead leaves default(T) in its out value: the false target is reached through a block that zeroes it.
            if (inst.Op == Op.PacketTryRead && !inst.DeadOnFailure)
                failBlock = ZeroingBlock(inst.Operands[2], size, failBlock);
        }

        void FailJump(byte opcode, int dst, int src = MFunction.NoReg, int imm = 0)
        {
            if (failBlock is not null)
                JumpToBlock(opcode, failBlock, dst, src, imm);
            else
                JumpToLabel(opcode, fail, dst, src, imm);
        }

        // What was compared, as a register and an offset from it: what a covered RefAt and the copy read through.
        var (from, fromOff) = (pointer, 0);
        if (TryImm(offset, out var constant) && constant >= 0 && constant <= MaxPacketOffset - size)
        {
            // The verifier gives the range to the cursor's register too, so no pointer is made for the offset: only the limit is.
            (from, fromOff) = (cursor[0], constant);
        }
        else
        {
            // The verifier rejects packet arithmetic with an unbounded register, so bound it first, as an unsigned compare (a negative offset
            // becomes huge and fails too). The bound leaves room for the size: past MAX_PACKET_OFF a check teaches the verifier nothing.
            // Where the verifier works the bound out for itself (a byte, a masked value, such a value times four plus a constant), the comparison is not made.
            var variable = Reg(offset);
            Mov(pointer, cursor[0], false);
            // Not in a function the kernel calls back: there a newer verifier widens what it knew of a scalar between rounds, so the comparison stays.
            // (No program can get a cursor into a callback today: a callback's context is an unmanaged struct, and a cursor and every program context are
            // ref structs. This is for the day one can.)
            if (!_fn.Optimize || _fn.IsCallback || _verifierRanges.Max(offset, block) > MaxPacketOffset - size)
                FailJump(Isa.Jmp(Isa.JGT, Isa.K, true), variable, imm: MaxPacketOffset - size);
            var wide = _m.NewVirtual();
            Mov(wide, variable, true);
            AluReg(Isa.ADD, pointer, wide, false);
        }

        _checked[inst] = (from, fromOff);

        // The check the verifier understands: the packet pointer plus the size, against data_end.
        var limit = _m.NewVirtual();
        Mov(limit, from, false);
        AluImm(Isa.ADD, limit, fromOff + size, false);
        FailJump(Isa.Jmp(Isa.JGT, Isa.X, false), limit, cursor[1]);

        if (inst.Op == Op.PacketTryRead)
            CopyFromPacket(from, fromOff, inst.Operands[2], size);

        if (successBlock is not null)
        {
            JumpToBlock(Isa.Jmp(Isa.JA, Isa.K, false), successBlock);
            return;
        }

        var result = Reg(inst);
        MovImm(result, 1, true);
        JumpToLabel(Isa.Jmp(Isa.JA, Isa.K, false), done);
        Label(fail);
        if (inst.Op == Op.PacketTryRead && !inst.DeadOnFailure)
            Zero(inst.Operands[2], size);
        MovImm(result, 0, true);
        Label(done);
    }

    /// <summary>A block that zeroes <paramref name="destination"/> and goes on to <paramref name="next"/>. It goes last, out of the way of the fall-throughs.</summary>
    private MBlock ZeroingBlock(IrInst destination, int size, MBlock next)
    {
        var block = new MBlock($"zero->{next.Name}");
        _m.Blocks.Add(block);
        var saved = _cur;
        _cur = block;
        Zero(destination, size);
        JumpToBlock(Isa.Jmp(Isa.JA, Isa.K, false), next);
        _cur = saved;
        return block;
    }

    private void CopyFromPacket(int source, int sourceOff, IrInst destination, int size)
    {
        var (baseReg, off) = Address(destination, 0);
        var strict = StrictAlignment(destination, baseReg);
        for (var at = 0; at < size;)
        {
            var chunk = Chunk(size - at, off + at, strict);
            var temp = _m.NewVirtual();
            Reach(ref source, ref sourceOff, at);
            Reach(ref baseReg, ref off, at);
            Emit(Isa.Load(chunk), temp, source, sourceOff + at);
            Emit(Isa.Store(chunk), baseReg, temp, off + at);
            at += chunk;
        }
    }

    // ------------------------------------------------------------------ maps, helpers and calls

    private int KeySize(MapInfo map)
    {
        var size = TypeLayouts.Of(map.Key, out _)?.Size ?? 0;
        if (size is not (1 or 2 or 4 or 8))
        {
            Fail(DiagnosticCodes.BackendLimit, $"map '{map.Name}' has a key of type '{map.Key}'; the backend supports 1, 2, 4 and 8 byte integer keys so far.");
            return 8;
        }

        return size;
    }

    private ArgSource ArgFor(IrInst value)
    {
        if (value.Op == Op.MapRef)
            return ArgSource.Map((MapInfo)value.Aux!);
        if (TryImm(value, out var imm))
            return ArgSource.Constant(imm);
        if (value.Shape == IrShape.Ptr && Fold(value, 0) is (Reg10, var frame) && frame is >= int.MinValue and <= int.MaxValue)
            return ArgSource.Frame((int)frame);
        return ArgSource.Register(Reg(value));
    }

    private IEnumerable<ArgSource> ArgsFor(IrInst value) =>
        value.Shape == IrShape.Packet ? RegsOf(value).Select(ArgSource.Register) : [ArgFor(value)];

    private void SelectMapCall(IrInst inst, int helper, bool withValue)
    {
        var map = (MapInfo)(inst.Operands[0].Aux ?? inst.Aux)!;
        var key = inst.Operands[1];
        var keyAt = _m.ScratchOffset;
        // A key that is a struct arrives as the address of it (a trie's prefix and data are more than a register holds): the helper is given that address. A scalar key is
        // stored in the scratch area first, as the helper needs memory.
        var keyIsAddress = !StackAccounting.SpillsMapKey(inst);
        if (!keyIsAddress)
        {
            var keySize = KeySize(map);
            if (TryImm(key, out var imm))
                Emit(Isa.StoreImm(keySize), Reg10, off: keyAt, imm: imm);
            else
                Emit(Isa.Store(keySize), Reg10, Reg(key), keyAt);
        }

        var call = new MInst { Kind = MKind.Call, HelperId = helper };
        call.Args.Add(ArgFor(inst.Operands[0])); // the map: a map of the object, or one a map of maps gave
        call.Args.Add(keyIsAddress ? ArgFor(key) : ArgSource.Frame(keyAt));
        if (withValue)
        {
            call.Args.Add(ArgFor(inst.Operands[2]));
            // The flags of a map update: the program's own (BPF_ANY, BPF_NOEXIST, BPF_EXIST, BPF_F_LOCK).
            call.Args.Add(inst.Operands.Count > 3 ? ArgFor(inst.Operands[3]) : ArgSource.Constant(0));
        }

        Add(call);
        if (inst.Shape != IrShape.Void)
            Mov(Reg(inst), 0, false);
    }

    private void SelectRingbufReserve(IrInst inst)
    {
        // bpf_ringbuf_reserve(ringbuf, size, flags): the pointer, or null when the buffer is full, comes back in R0.
        var call = new MInst { Kind = MKind.Call, HelperId = HelperTable.FindByKernelName("bpf_ringbuf_reserve")!.Id };
        call.Args.Add(ArgFor(inst.Operands[0]));
        call.Args.Add(ArgSource.Constant(inst.Imm));
        call.Args.Add(ArgSource.Constant(0));
        Add(call);
        Mov(Reg(inst), 0, false);
    }

    /// <summary>
    /// <c>r = addr_space_cast(address, 0, 1)</c>, which makes the verifier see an arena pointer. A program may cast only if it refers to the arena, so the first
    /// cast of a function also loads the map's address.
    /// </summary>
    private void SelectArenaCast(IrInst inst)
    {
        if (!_arenaReferenced)
        {
            Add(new MInst { Kind = MKind.Insn, Opcode = Isa.LdImm64, Dst = _m.NewVirtual(), RelocKind = RelocKind.MapFd, RelocTarget = inst.Operands[0].Aux });
            _arenaReferenced = true;
        }

        Emit(Isa.Alu64(Isa.MOV, Isa.X), Reg(inst), Reg(inst.Operands[1]), Isa.AddrSpaceCast, imm: Isa.ArenaToKernel);
    }

    private void SelectHelperCall(IrInst inst)
    {
        var name = (string)inst.Aux!;
        if (HelperTable.FindByKernelName(name) is not { } helper)
        {
            Fail(DiagnosticCodes.UnknownHelper, $"'{name}' is not a helper in the kernel's table (ids 1 to {HelperTable.All.Length}).");
            return;
        }

        var call = new MInst { Kind = MKind.Call, HelperId = helper.Id };
        foreach (var argument in inst.Operands)
            call.Args.AddRange(ArgsFor(argument));
        Add(call);
        if (inst.Shape != IrShape.Void)
            Mov(Reg(inst), 0, false);
    }

    private void SelectKfuncCall(IrInst inst)
    {
        // The loader puts the function's id in the running kernel's BTF into the call.
        var call = new MInst { Kind = MKind.Call, RelocKind = RelocKind.Kfunc, RelocTarget = ((KfuncCall)inst.Aux!).Name };
        foreach (var argument in inst.Operands)
            call.Args.AddRange(ArgsFor(argument));
        if (call.Args.Count > 5)
        {
            Fail(DiagnosticCodes.BackendLimit, $"the call of {call.RelocTarget} passes {call.Args.Count} register arguments; BPF passes at most 5.");
            return;
        }

        Add(call);
        if (inst.Shape != IrShape.Void)
            Mov(Reg(inst), 0, false);
    }

    private void SelectCall(IrInst inst)
    {
        var call = new MInst { Kind = MKind.Call, RelocKind = RelocKind.Call, RelocTarget = inst.Aux };
        foreach (var argument in inst.Operands)
            call.Args.AddRange(ArgsFor(argument));
        if (call.Args.Count > 5)
        {
            Fail(DiagnosticCodes.BackendLimit, $"the call passes {call.Args.Count} register arguments; BPF passes at most 5.");
            return;
        }

        Add(call);
        if (inst.Shape != IrShape.Void)
            Mov(Reg(inst), 0, false);
    }
}
