using System.Buffers.Binary;
using Nbpf.Core.Insns;

namespace Nbpf.Compiler.Tests.Machine;

/// <summary>Raised when a program does something the kernel's verifier would have rejected, or that would crash it.</summary>
internal sealed class BpfFault(string message) : Exception(message);

/// <summary>A program for the interpreter: its instructions, and what each relocated slot refers to by name.</summary>
internal sealed class BpfCode(string name, BpfInsn[] instructions, Dictionary<int, (string Kind, string Name)> relocations)
{
    internal string Name { get; } = name;
    internal BpfInsn[] Instructions { get; } = instructions;

    /// <summary>Kind is "map", "global" or "call".</summary>
    internal Dictionary<int, (string Kind, string Name)> Relocations { get; } = relocations;
}

/// <summary>One chunk of the interpreter's address space.</summary>
internal sealed class Region(string name, long start, int size, bool writable, bool strictAlignment, bool trackInit = false)
{
    internal string Name { get; } = name;
    internal long Start { get; } = start;
    internal byte[] Data { get; } = new byte[size];
    internal bool Writable { get; } = writable;
    internal bool StrictAlignment { get; } = strictAlignment;
    internal bool[]? Initialized { get; } = trackInit ? new bool[size] : null;
    internal bool Contains(long address, int length) => address >= Start && address + length <= Start + Data.Length;
}

/// <summary>
/// An eBPF interpreter, written from the instruction-set specification and nothing else. It is the
/// stand-in for the kernel until the programs can be loaded (M6): the same program, compiled from C# and
/// by clang, runs on it against the same packets. It is deliberately strict where the verifier is: a
/// register must be written before it is read, R1 to R5 are lost after a call, stack accesses must be
/// aligned and read bytes that were written, packets can be read only inside their bounds, and the
/// context only through its 32-bit fields.
/// </summary>
internal sealed class BpfInterpreter(
    Func<int, ulong[], BpfInterpreter, ulong> helpers, Func<string, ulong> resolveMap, Func<string, ulong> resolveGlobal, Func<string, BpfCode> resolveCall,
    Func<byte, int, int, ulong>? resolvePseudo = null)
{
    internal const long StackTop = 0x6000_0000;
    private const int MaxFrames = 8;

    /// <summary>
    /// The stack of one frame. The kernel gives a whole call chain 512 bytes, which the compiler checks; the interpreter is roomier, so that code whose
    /// register spills would not fit can still be run, and gives every call a frame of its own, none of which has been written yet.
    /// </summary>
    private const int FrameBytes = 4096;
    private const long InstructionLimit = 5_000_000;

    private readonly List<Region> _regions = [];
    private long _executed;

    internal void Map(Region region) => _regions.Add(region);

    internal Region RegionOf(long address, int length) =>
        _regions.FirstOrDefault(r => r.Contains(address, length))
        ?? throw new BpfFault($"access of {length} bytes at 0x{address:x} is outside every region the program may touch");

    // ------------------------------------------------------------------ memory

    internal ulong Read(long address, int size, bool fromHelper = false)
    {
        var region = RegionOf(address, size);
        var offset = (int)(address - region.Start);
        if (region.StrictAlignment && !fromHelper && address % size != 0)
            throw new BpfFault($"misaligned {size}-byte read from {region.Name} at 0x{address:x}");
        if (region.Initialized is { } init)
        {
            for (var i = 0; i < size; i++)
            {
                if (!init[offset + i])
                    throw new BpfFault($"read of uninitialized {region.Name} byte at offset {offset + i - region.Data.Length}");
            }
        }

        var span = region.Data.AsSpan(offset);
        return size switch
        {
            1 => span[0],
            2 => BinaryPrimitives.ReadUInt16LittleEndian(span),
            4 => BinaryPrimitives.ReadUInt32LittleEndian(span),
            _ => BinaryPrimitives.ReadUInt64LittleEndian(span),
        };
    }

    internal void Write(long address, int size, ulong value)
    {
        var region = RegionOf(address, size);
        if (!region.Writable)
            throw new BpfFault($"write to read-only {region.Name} at 0x{address:x}");
        if (region.StrictAlignment && address % size != 0)
            throw new BpfFault($"misaligned {size}-byte write to {region.Name} at 0x{address:x}");

        var offset = (int)(address - region.Start);
        var span = region.Data.AsSpan(offset);
        switch (size)
        {
            case 1: span[0] = (byte)value; break;
            case 2: BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)value); break;
            case 4: BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)value); break;
            default: BinaryPrimitives.WriteUInt64LittleEndian(span, value); break;
        }

        if (region.Initialized is { } init)
            Array.Fill(init, true, offset, size);
    }

    /// <summary>What a helper reads through a pointer: the bytes must exist and, on the stack, have been written.</summary>
    internal byte[] ReadBytes(ulong address, int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
            bytes[i] = (byte)Read((long)address + i, 1, fromHelper: true);
        return bytes;
    }

    // ------------------------------------------------------------------ execution

    /// <summary>Runs <paramref name="code"/> with R1 to R5 set from <paramref name="arguments"/>; returns R0.</summary>
    internal ulong Run(BpfCode code, params ulong[] arguments)
    {
        var stack = new Region("stack", StackTop - FrameBytes * MaxFrames, FrameBytes * MaxFrames, true, true, trackInit: true);
        _regions.Add(stack);
        try
        {
            var regs = new ulong[11];
            var ready = new bool[11];
            for (var i = 0; i < arguments.Length; i++)
            {
                regs[i + 1] = arguments[i];
                ready[i + 1] = true;
            }

            regs[10] = (ulong)StackTop;
            ready[10] = true;
            return Execute(code, regs, ready, depth: 0);
        }
        finally
        {
            _regions.Remove(stack);
        }
    }

    private ulong Execute(BpfCode code, ulong[] regs, bool[] ready, int depth)
    {
        if (depth >= MaxFrames)
            throw new BpfFault("call depth exceeded");

        var program = code.Instructions;
        var pc = 0;
        while (true)
        {
            if (++_executed > InstructionLimit)
                throw new BpfFault("instruction limit exceeded: an infinite loop?");
            if (pc < 0 || pc >= program.Length)
                throw new BpfFault($"{code.Name}: fell off the end of the program at {pc}");

            var insn = program[pc];
            var op = insn.OpCode;
            var cls = op & 0x07;
            int dst = (int)insn.Dst, src = (int)insn.Src;

            ulong Reg(int r)
            {
                if (!ready[r])
                    throw new BpfFault($"{code.Name}@{pc}: R{r} is read before it is written");
                return regs[r];
            }

            void Set(int r, ulong v)
            {
                if (r == 10)
                    throw new BpfFault($"{code.Name}@{pc}: R10 is read-only");
                regs[r] = v;
                ready[r] = true;
            }

            switch (cls)
            {
                case 0x07 or 0x04: // ALU64, ALU
                {
                    var is64 = cls == 0x07;
                    var alu = op & 0xF0;
                    var useReg = (op & 0x08) != 0;
                    ulong b = alu is 0x80 or 0xd0 ? 0 : useReg ? Reg(src) : (ulong)(long)insn.Imm;
                    if (alu == 0xb0) // MOV
                    {
                        Set(dst, is64 ? b : (uint)b);
                        pc++;
                        continue;
                    }

                    var a = Reg(dst);
                    ulong result;
                    if (alu == 0xd0) // END: to little endian (K) or big endian (X)
                    {
                        var bits = insn.Imm;
                        var value = bits switch { 16 => (ulong)(ushort)a, 32 => (uint)a, _ => a };
                        if (useReg)
                            value = bits switch
                            {
                                16 => BinaryPrimitives.ReverseEndianness((ushort)value),
                                32 => BinaryPrimitives.ReverseEndianness((uint)value),
                                _ => BinaryPrimitives.ReverseEndianness(value),
                            };
                        Set(dst, value);
                        pc++;
                        continue;
                    }

                    if (is64)
                    {
                        result = alu switch
                        {
                            0x00 => a + b,
                            0x10 => a - b,
                            0x20 => a * b,
                            0x30 => b == 0 ? 0 : a / b,
                            0x40 => a | b,
                            0x50 => a & b,
                            0x60 => a << (int)(b & 63),
                            0x70 => a >> (int)(b & 63),
                            0x80 => (ulong)(-(long)a),
                            0x90 => b == 0 ? a : a % b,
                            0xa0 => a ^ b,
                            0xc0 => (ulong)((long)a >> (int)(b & 63)),
                            _ => throw new BpfFault($"unknown ALU64 operation 0x{alu:x2}"),
                        };
                    }
                    else
                    {
                        uint x = (uint)a, y = (uint)b;
                        result = alu switch
                        {
                            0x00 => x + y,
                            0x10 => x - y,
                            0x20 => x * y,
                            0x30 => y == 0 ? 0 : x / y,
                            0x40 => x | y,
                            0x50 => x & y,
                            0x60 => x << (int)(y & 31),
                            0x70 => x >> (int)(y & 31),
                            0x80 => (uint)(-(int)x),
                            0x90 => y == 0 ? x : x % y,
                            0xa0 => x ^ y,
                            0xc0 => (uint)((int)x >> (int)(y & 31)),
                            _ => throw new BpfFault($"unknown ALU operation 0x{alu:x2}"),
                        };
                    }

                    Set(dst, result);
                    pc++;
                    continue;
                }

                case 0x00: // LD: only the two-slot immediate load
                {
                    if (op != 0x18)
                        throw new BpfFault($"{code.Name}@{pc}: unsupported LD opcode 0x{op:x2}");
                    var high = program[pc + 1].Imm;
                    ulong value;
                    if (code.Relocations.TryGetValue(pc, out var reloc))
                    {
                        value = reloc.Kind switch
                        {
                            "map" => resolveMap(reloc.Name),
                            "global" => resolveGlobal(reloc.Name),
                            _ => throw new BpfFault($"{code.Name}@{pc}: relocation of kind {reloc.Kind} on an LD_IMM64"),
                        };
                    }
                    else if (src is 1 or 2 && resolvePseudo is not null)
                    {
                        // A linked program: the loader has put a map descriptor, or a map descriptor and an offset, in the instruction.
                        value = resolvePseudo((byte)src, insn.Imm, high);
                    }
                    else
                    {
                        value = (uint)insn.Imm | ((ulong)(uint)high << 32);
                    }

                    Set(dst, value);
                    pc += 2;
                    continue;
                }

                case 0x01: // LDX
                {
                    var size = SizeOf(op);
                    var address = (long)Reg(src) + insn.Offset;
                    CheckContextAccess(address, size, write: false, pc);
                    Set(dst, Read(address, size));
                    pc++;
                    continue;
                }

                case 0x02: // ST
                {
                    var size = SizeOf(op);
                    var value = (ulong)(long)insn.Imm;
                    Write((long)Reg(dst) + insn.Offset, size, value);
                    pc++;
                    continue;
                }

                case 0x03: // STX, and the atomics
                {
                    var size = SizeOf(op);
                    var address = (long)Reg(dst) + insn.Offset;
                    if ((op & 0xE0) == 0xc0)
                    {
                        if (size is not (4 or 8) || (insn.Imm & ~0x01) != 0)
                            throw new BpfFault($"{code.Name}@{pc}: unsupported atomic operation 0x{insn.Imm:x}");
                        var add = Reg(src);
                        var old = Read(address, size);
                        Write(address, size, size == 4 ? (uint)(old + add) : old + add);
                        if ((insn.Imm & 0x01) != 0)
                            Set(src, old);
                    }
                    else
                    {
                        Write(address, size, Reg(src));
                    }

                    pc++;
                    continue;
                }

                default: // JMP, JMP32
                {
                    var jump = op & 0xF0;
                    if (jump == 0x80) // CALL
                    {
                        if (src == 1)
                        {
                            var callee = code.Relocations.TryGetValue(pc, out var target) && target.Kind == "call" ? resolveCall(target.Name) : null;
                            var calleeRegs = new ulong[11];
                            var calleeReady = new bool[11];
                            for (var r = 1; r <= 5; r++)
                            {
                                calleeRegs[r] = regs[r];
                                calleeReady[r] = ready[r];
                            }

                            calleeRegs[10] = regs[10] - FrameBytes;
                            calleeReady[10] = true;
                            Forget((long)calleeRegs[10] - FrameBytes, FrameBytes);
                            var returned = callee is null
                                ? Execute(new BpfCode(code.Name, program[(pc + 1 + insn.Imm)..], code.Relocations.ToDictionary(r => r.Key - (pc + 1 + insn.Imm), r => r.Value)), calleeRegs, calleeReady, depth + 1)
                                : Execute(callee, calleeRegs, calleeReady, depth + 1);
                            // R6 to R9 are the caller's again; R1 to R5 are gone; R0 is the result.
                            for (var r = 1; r <= 5; r++)
                                ready[r] = false;
                            Set(0, returned);
                        }
                        else
                        {
                            var args = new ulong[5];
                            for (var r = 1; r <= 5; r++)
                                args[r - 1] = ready[r] ? regs[r] : 0;
                            var result = helpers(insn.Imm, args, this);
                            for (var r = 1; r <= 5; r++)
                                ready[r] = false;
                            Set(0, result);
                        }

                        pc++;
                        continue;
                    }

                    if (jump == 0x90) // EXIT
                        return Reg(0);

                    if (jump == 0x00)
                    {
                        pc += 1 + insn.Offset;
                        continue;
                    }

                    var narrow = cls == 0x06;
                    var left = Reg(dst);
                    var right = (op & 0x08) != 0 ? Reg(src) : (ulong)(long)insn.Imm;
                    if (narrow)
                    {
                        left = (uint)left;
                        right = (uint)right;
                    }

                    long sl = narrow ? (int)left : (long)left, sr = narrow ? (int)right : (long)right;
                    var taken = jump switch
                    {
                        0x10 => left == right,
                        0x20 => left > right,
                        0x30 => left >= right,
                        0x40 => (left & right) != 0,
                        0x50 => left != right,
                        0x60 => sl > sr,
                        0x70 => sl >= sr,
                        0xa0 => left < right,
                        0xb0 => left <= right,
                        0xc0 => sl < sr,
                        0xd0 => sl <= sr,
                        _ => throw new BpfFault($"{code.Name}@{pc}: unknown jump 0x{op:x2}"),
                    };
                    pc += taken ? 1 + insn.Offset : 1;
                    continue;
                }
            }
        }
    }

    /// <summary>What an earlier call left on the stack is not this one's to read.</summary>
    private void Forget(long address, int length)
    {
        var stack = RegionOf(address, length);
        Array.Fill(stack.Initialized!, false, (int)(address - stack.Start), length);
    }

    private void CheckContextAccess(long address, int size, bool write, int pc)
    {
        var region = _regions.FirstOrDefault(r => r.Contains(address, size));
        if (region?.Name == "ctx" && (size != 4 || address % 4 != 0))
            throw new BpfFault($"@{pc}: the context may only be read through its 32-bit fields, not {size} bytes at +{address - region.Start}");
    }

    private static int SizeOf(byte op) => (op & 0x18) switch { 0x00 => 4, 0x08 => 2, 0x10 => 1, _ => 8 };
}
