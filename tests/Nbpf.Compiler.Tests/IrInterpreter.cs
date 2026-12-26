using System.Buffers.Binary;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Runs IR on the host. It exists to be an independent oracle for the front end: the same
/// inputs go through the real C# method (by reflection) and through the IR built from its IL,
/// and the answers must match; and it is the reference the fuzzer holds the backend to. It covers the integer, memory, atomic and control-flow
/// operations, the packet cursor, and what the test gives a meaning to (<see cref="Helper"/>, <see cref="Lookup"/>); the other BPF-specific operations throw.
/// Integers of shape I32 are kept sign-extended in a long, the way IL treats them. Division by zero is BPF's: a quotient of 0, a remainder of the dividend.
/// </summary>
internal sealed class IrInterpreter
{
    private const int StepLimit = 5_000_000;

    private readonly byte[] _memory = new byte[1 << 16];
    private int _stackPointer = 64;
    private int _steps;

    /// <summary>Puts bytes in memory at an address, for a program to read through a pointer the test hands it.</summary>
    internal void Poke(int address, ReadOnlySpan<byte> bytes) => bytes.CopyTo(_memory.AsSpan(address));

    internal byte[] Peek(int address, int length) => _memory.AsSpan(address, length).ToArray();

    /// <summary>What a helper call returns, given the call and its arguments; what it writes it writes with <see cref="Poke"/>.</summary>
    internal Func<IrInst, long[], long>? Helper { get; init; }

    /// <summary>The address of the map's value for a key, or 0.</summary>
    internal Func<MapInfo, long, long>? Lookup { get; init; }

    internal long Run(IrFunction function, params long[] arguments)
    {
        var frameBase = _stackPointer;
        var slots = new Dictionary<IrSlot, long>();
        foreach (var slot in function.Slots)
        {
            _stackPointer = (_stackPointer + slot.Align - 1) / slot.Align * slot.Align;
            slots[slot] = _stackPointer;
            Array.Clear(_memory, _stackPointer, slot.Size);
            _stackPointer += slot.Size;
        }

        try
        {
            return Execute(function, arguments, slots);
        }
        finally
        {
            _stackPointer = frameBase;
        }
    }

    private long Execute(IrFunction function, long[] arguments, Dictionary<IrSlot, long> slots)
    {
        var values = new Dictionary<IrInst, long>();
        long V(IrInst v) => values[v];

        IrBlock? previous = null;
        var block = function.Entry;
        while (true)
        {
            if (++_steps > StepLimit)
                throw new InvalidOperationException("the interpreter ran too long: an infinite loop in the IR?");

            // Phis read their operands simultaneously, from the edge just taken.
            var phis = block.Insts.TakeWhile(i => i.Op == Op.Phi).ToList();
            if (phis.Count > 0)
            {
                var edge = block.Preds.IndexOf(previous!);
                Assert(edge >= 0, $"{block.Name} was entered from {previous?.Name}, which is not a predecessor");
                var incoming = phis.Select(p => V(p.Operands[edge])).ToList();
                for (var i = 0; i < phis.Count; i++)
                    values[phis[i]] = incoming[i];
            }

            foreach (var inst in block.Insts.Skip(phis.Count))
            {
                switch (inst.Op)
                {
                    case Op.Const:
                        values[inst] = Norm(inst.Shape, inst.Imm);
                        break;
                    case Op.Undef:
                        values[inst] = 0;
                        break;
                    case Op.Param:
                        values[inst] = Norm(inst.Shape, arguments[inst.Imm]);
                        break;
                    case Op.Binary:
                        values[inst] = Binary(inst, V(inst.Operands[0]), V(inst.Operands[1]));
                        break;
                    case Op.Unary:
                        values[inst] = Norm(inst.Shape, inst.UnOp == UnOp.Neg ? -V(inst.Operands[0]) : ~V(inst.Operands[0]));
                        break;
                    case Op.Convert:
                        values[inst] = Convert(inst.ConvKind, V(inst.Operands[0]));
                        break;
                    case Op.Compare:
                        values[inst] = Compare(inst, V(inst.Operands[0]), V(inst.Operands[1])) ? 1 : 0;
                        break;
                    case Op.Bswap:
                        values[inst] = inst.Imm switch
                        {
                            16 => BinaryPrimitives.ReverseEndianness((ushort)V(inst.Operands[0])),
                            32 => (int)BinaryPrimitives.ReverseEndianness((uint)V(inst.Operands[0])),
                            _ => BinaryPrimitives.ReverseEndianness(V(inst.Operands[0])),
                        };
                        break;
                    case Op.Refine or Op.MapValueRef:
                        values[inst] = V(inst.Operands[0]);
                        break;
                    case Op.AtomicAdd:
                        var at = (int)V(inst.Operands[0]);
                        var old = ReadMemory(inst.MemType, at);
                        WriteMemory(inst.MemType, at, old + V(inst.Operands[1]));
                        values[inst] = Norm(inst.Shape, old);
                        break;
                    case Op.MapRef:
                        values[inst] = 0;
                        break;
                    case Op.MapLookup when Lookup is not null:
                        values[inst] = Lookup((MapInfo)inst.Aux!, V(inst.Operands[1]));
                        break;
                    case Op.PacketOf:
                        // A cursor is its two 32-bit addresses in one value: data below, data_end above.
                        var context = (int)(V(inst.Operands[0]) + inst.Imm);
                        values[inst] = (uint)ReadMemory(MemType.U32, context) | (long)(uint)ReadMemory(MemType.U32, context + inst.Sub) << 32;
                        break;
                    case Op.PacketHas or Op.PacketTryRead:
                        var cursor = V(inst.Operands[0]);
                        var (data, end) = ((long)(uint)cursor, cursor >>> 32);
                        var offset = (long)(int)V(inst.Operands[1]);
                        var inside = offset >= 0 && offset <= 0xFFFF - inst.Imm && data + offset + inst.Imm <= end;
                        if (inst.Op == Op.PacketTryRead)
                        {
                            var into = _memory.AsSpan((int)V(inst.Operands[2]), (int)inst.Imm);
                            if (inside)
                                _memory.AsSpan((int)(data + offset), (int)inst.Imm).CopyTo(into);
                            else
                                into.Clear(); // out value = default
                        }

                        values[inst] = inside ? 1 : 0;
                        break;
                    case Op.PacketRefAt:
                        values[inst] = (uint)V(inst.Operands[0]) + (long)(int)V(inst.Operands[1]);
                        break;
                    case Op.StackAddr:
                        values[inst] = slots[(IrSlot)inst.Aux!] + inst.Imm;
                        break;
                    case Op.Load:
                        values[inst] = ReadMemory(inst.MemType, (int)(V(inst.Operands[0]) + inst.Imm));
                        break;
                    case Op.Store:
                        WriteMemory(inst.MemType, (int)(V(inst.Operands[0]) + inst.Imm), V(inst.Operands[1]));
                        break;
                    case Op.MemZero:
                        Array.Clear(_memory, (int)V(inst.Operands[0]), (int)inst.Imm);
                        break;
                    case Op.Call:
                        var callee = (IrFunction)inst.Aux!;
                        values[inst] = Run(callee, inst.Operands.Select(V).ToArray());
                        break;
                    case Op.KernelFieldAddr:
                        // Kernel memory is this memory: a test puts a structure somewhere and passes its address as the KPtr.
                        values[inst] = V(inst.Operands[0]) + inst.Imm;
                        break;
                    case Op.KernelFieldValue:
                        values[inst] = inst.Imm; // the pinned kernel's value, which is what the loader would leave if the kernel agreed
                        break;
                    case Op.CallHelper when (string)inst.Aux! == "bpf_probe_read_kernel":
                        // (dst, size, src): a copy, which the kernel would zero-fill on failure and this never fails.
                        Array.Copy(_memory, (int)V(inst.Operands[2]), _memory, (int)V(inst.Operands[0]), (int)V(inst.Operands[1]));
                        break;
                    case Op.CallHelper when Helper is not null:
                        values[inst] = Norm(inst.Shape, Helper(inst, inst.Operands.Select(V).ToArray()));
                        break;
                    case Op.Jump:
                        (previous, block) = (block, inst.Targets[0]);
                        goto nextBlock;
                    case Op.Branch:
                        (previous, block) = (block, V(inst.Operands[0]) != 0 ? inst.Targets[0] : inst.Targets[1]);
                        goto nextBlock;
                    case Op.Switch:
                        var selector = (uint)V(inst.Operands[0]);
                        var cases = inst.Targets.Count - 1;
                        (previous, block) = (block, selector < cases ? inst.Targets[(int)selector] : inst.Targets[^1]);
                        goto nextBlock;
                    case Op.Return:
                        return inst.Operands.Count == 0 ? 0 : V(inst.Operands[0]);
                    default:
                        throw new NotSupportedException($"the interpreter does not run {inst.Op}");
                }
            }

            throw new InvalidOperationException($"{block.Name} has no terminator");
            nextBlock: ;
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    /// <summary>The canonical form of a value of that shape: an I32 is a sign-extended 32-bit integer.</summary>
    private static long Norm(IrShape shape, long value) => shape == IrShape.I32 ? (int)value : value;

    private static long Binary(IrInst inst, long a, long b)
    {
        if (inst.Shape == IrShape.I32)
        {
            int x = (int)a, y = (int)b;
            return inst.BinOp switch
            {
                BinOp.Add => x + y,
                BinOp.Sub => x - y,
                BinOp.Mul => x * y,
                BinOp.SDiv => x / y,
                BinOp.UDiv => y == 0 ? 0 : (int)((uint)x / (uint)y),
                BinOp.SRem => x % y,
                BinOp.URem => y == 0 ? x : (int)((uint)x % (uint)y),
                BinOp.And => x & y,
                BinOp.Or => x | y,
                BinOp.Xor => x ^ y,
                BinOp.Shl => x << (y & 31),
                BinOp.SShr => x >> (y & 31),
                BinOp.UShr => (int)((uint)x >> (y & 31)),
                _ => throw new NotSupportedException(inst.BinOp.ToString()),
            };
        }

        return inst.BinOp switch
        {
            BinOp.Add => a + b,
            BinOp.Sub => a - b,
            BinOp.Mul => a * b,
            BinOp.SDiv => a / b,
            BinOp.UDiv => b == 0 ? 0 : (long)((ulong)a / (ulong)b),
            BinOp.SRem => a % b,
            BinOp.URem => b == 0 ? a : (long)((ulong)a % (ulong)b),
            BinOp.And => a & b,
            BinOp.Or => a | b,
            BinOp.Xor => a ^ b,
            BinOp.Shl => a << (int)(b & 63),
            BinOp.SShr => a >> (int)(b & 63),
            BinOp.UShr => (long)((ulong)a >> (int)(b & 63)),
            _ => throw new NotSupportedException(inst.BinOp.ToString()),
        };
    }

    private static long Convert(ConvKind kind, long v) => kind switch
    {
        ConvKind.ToI32 => (int)v,
        ConvKind.SExt64 => (int)v,
        ConvKind.ZExt64 => (uint)v,
        ConvKind.SExt8 => (sbyte)v,
        ConvKind.SExt16 => (short)v,
        ConvKind.ZExt8 => (byte)v,
        ConvKind.ZExt16 => (ushort)v,
        _ => throw new NotSupportedException(kind.ToString()),
    };

    private static bool Compare(IrInst inst, long a, long b)
    {
        // Both sides are I32 (sign-extended) or both 64-bit; the unsigned forms compare the raw bits.
        var narrow = inst.Operands[0].Shape == IrShape.I32;
        var (ua, ub) = narrow ? ((ulong)(uint)a, (ulong)(uint)b) : ((ulong)a, (ulong)b);
        return inst.CmpOp switch
        {
            CmpOp.Eq => a == b,
            CmpOp.Ne => a != b,
            CmpOp.Slt => a < b,
            CmpOp.Sle => a <= b,
            CmpOp.Sgt => a > b,
            CmpOp.Sge => a >= b,
            CmpOp.Ult => ua < ub,
            CmpOp.Ule => ua <= ub,
            CmpOp.Ugt => ua > ub,
            CmpOp.Uge => ua >= ub,
            _ => throw new NotSupportedException(inst.CmpOp.ToString()),
        };
    }

    private long ReadMemory(MemType type, int address) => type switch
    {
        MemType.U8 => _memory[address],
        MemType.S8 => (sbyte)_memory[address],
        MemType.U16 => BinaryPrimitives.ReadUInt16LittleEndian(_memory.AsSpan(address)),
        MemType.S16 => BinaryPrimitives.ReadInt16LittleEndian(_memory.AsSpan(address)),
        MemType.U32 => BinaryPrimitives.ReadInt32LittleEndian(_memory.AsSpan(address)),
        MemType.S32 => BinaryPrimitives.ReadInt32LittleEndian(_memory.AsSpan(address)),
        _ => BinaryPrimitives.ReadInt64LittleEndian(_memory.AsSpan(address)),
    };

    private void WriteMemory(MemType type, int address, long value)
    {
        var span = _memory.AsSpan(address);
        switch (type)
        {
            case MemType.U8 or MemType.S8:
                span[0] = (byte)value;
                break;
            case MemType.U16 or MemType.S16:
                BinaryPrimitives.WriteInt16LittleEndian(span, (short)value);
                break;
            case MemType.U32 or MemType.S32:
                BinaryPrimitives.WriteInt32LittleEndian(span, (int)value);
                break;
            default:
                BinaryPrimitives.WriteInt64LittleEndian(span, value);
                break;
        }
    }
}
