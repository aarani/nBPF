using System.Text;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Core.Insns;

namespace Nbpf.Compiler.Backend;

/// <summary>
/// Writes BPF instructions as text in the style of <c>llvm-objdump</c>, so compiled output reads like the
/// clang oracle's: <c>w0 = 0x2</c>, <c>if w4 != 0x8 goto +0x1d</c>, <c>*(u32 *)(r10 - 0x4) = w1</c>.
/// Relocations are shown by name where the instruction's own bits would only say "0".
/// </summary>
public static class Disassembler
{
    /// <summary>Writes the functions of a module, each followed by its relocations: what the <c>asm</c> command prints for an object.</summary>
    public static void Write(CompiledModule module, TextWriter output, bool withLines = false, Func<CompiledFunction, bool>? include = null)
    {
        foreach (var function in module.Functions.Where(f => include is null || include(f)))
        {
            output.WriteLine();
            output.Write(Format(function, withLines));
            foreach (var reloc in function.Relocations)
                output.WriteLine($"        ; {reloc}");
        }
    }

    public static string Format(CompiledFunction function, bool withLines = false)
    {
        var text = new StringBuilder();
        text.AppendLine($"{function.Name}:  ; {function.Instructions.Length} slots, stack {function.FrameBytes} bytes ({function.SpillBytes} spilled)");
        var relocs = function.Relocations.ToDictionary(r => r.Index);
        for (var i = 0; i < function.Instructions.Length; i++)
        {
            var insn = function.Instructions[i];
            var line = $"{i,5}: {Format(insn, i, i + 1 < function.Instructions.Length ? function.Instructions[i + 1] : default, relocs.GetValueOrDefault(i))}";
            if (insn.OpCode == Isa.LdImm64)
            {
                text.AppendLine(withLines ? Annotate(line, function.Lines[i]) : line);
                i++; // the second half of the instruction
                continue;
            }

            text.AppendLine(withLines ? Annotate(line, function.Lines[i]) : line);
        }

        return text.ToString();
    }

    private static string Annotate(string line, SourceLocation? location) =>
        location is { } l ? $"{line,-52} ; {Path.GetFileName(l.File)}:{l.Line}" : line;

    /// <summary>One instruction. <paramref name="next"/> is the slot after it, which an LD_IMM64 needs.</summary>
    public static string Format(BpfInsn insn, int index, BpfInsn next, Relocation? reloc = null)
    {
        var op = insn.OpCode;
        var cls = Isa.Class(op);
        var dst = insn.Dst;
        var src = insn.Src;
        string R(Reg r, bool is32) => (is32 ? "w" : "r") + (int)r;
        string Hex(long v) => v < 0 ? $"-0x{-v:x}" : $"0x{v:x}";
        string Signed(int v) => v < 0 ? $"-0x{-(long)v:x}" : $"+0x{v:x}";
        string Mem(Reg b, int off) => $"({R(b, false)} {(off < 0 ? "-" : "+")} 0x{Math.Abs(off):x})";
        string Type(byte o) => (o & 0x18) switch { Isa.B => "u8", Isa.H => "u16", Isa.W => "u32", _ => "u64" };

        if (op == Isa.LdImm64)
        {
            return reloc switch
            {
                { Kind: RelocKind.MapFd } r => $"{R(dst, false)} = map[{((MapInfo)r.Target).Name}] ll",
                { Kind: RelocKind.GlobalData } r => $"{R(dst, false)} = global[{((GlobalInfo)r.Target).Name}] ll",
                { Kind: RelocKind.Ksym } r => $"{R(dst, false)} = ksym[{((KernelVariable)r.Target).Name}] ll",
                { Kind: RelocKind.Function } r => $"{R(dst, false)} = func {((IrFunction)r.Target).Name} ll",
                _ => $"{R(dst, false)} = {Hex((long)(uint)insn.Imm | ((long)next.Imm << 32))} ll",
            };
        }

        switch (cls)
        {
            case Isa.ALU or Isa.ALU64:
                var is32 = cls == Isa.ALU;
                var alu = op & 0xF0;
                var rhs = (op & Isa.X) != 0 ? R(src, is32) : Hex(insn.Imm);
                return alu switch
                {
                    Isa.MOV when insn.Offset == Isa.AddrSpaceCast => $"{R(dst, false)} = addr_space_cast({R(src, false)}, {insn.Imm >> 16}, {insn.Imm & 0xFFFF})",
                    Isa.MOV => $"{R(dst, is32)} = {rhs}",
                    Isa.NEG => $"{R(dst, is32)} = -{R(dst, is32)}",
                    Isa.END => $"{R(dst, false)} = {((op & Isa.X) != 0 ? "be" : "le")}{insn.Imm} {R(dst, false)}",
                    _ => $"{R(dst, is32)} {AluSymbol(alu)} {rhs}",
                };
            case Isa.LDX:
                return $"{R(dst, (op & 0x18) != Isa.DW)} = *({Type(op)} *){Mem(src, insn.Offset)}";
            case Isa.ST:
                return $"*({Type(op)} *){Mem(dst, insn.Offset)} = {Hex(insn.Imm)}";
            case Isa.STX when (op & 0xE0) == Isa.ATOMIC:
                var wide = (op & 0x18) == Isa.DW;
                return (insn.Imm & Isa.AtomicFetch) != 0
                    ? $"{R(src, !wide)} = atomic_fetch_add(({Type(op)} *){Mem(dst, insn.Offset)}, {R(src, !wide)})"
                    : $"lock *({Type(op)} *){Mem(dst, insn.Offset)} += {R(src, !wide)}";
            case Isa.STX:
                return $"*({Type(op)} *){Mem(dst, insn.Offset)} = {R(src, (op & 0x18) != Isa.DW)}";
            default:
                var jump = op & 0xF0;
                var narrow = cls == Isa.JMP32;
                var target = $"goto {Signed(insn.Offset)}";
                switch (jump)
                {
                    case Isa.JA:
                        return target;
                    case Isa.EXIT:
                        return "exit";
                    case Isa.CALL when reloc is { Kind: RelocKind.Kfunc } kfunc:
                        return $"call kfunc {kfunc.Target}";
                    case Isa.CALL when reloc is { Kind: RelocKind.Call } call:
                        return $"call {((IrFunction)call.Target).Name}";
                    case Isa.CALL when src == (Reg)Isa.PseudoCall:
                        return $"call {Signed(insn.Imm)}";
                    case Isa.CALL:
                        return $"call {Hex(insn.Imm)}";
                }

                var right = (op & Isa.X) != 0 ? R(src, narrow) : Hex(insn.Imm);
                return $"if {R(dst, narrow)} {JumpSymbol(jump)} {right} {target}";
        }
    }

    private static string AluSymbol(int alu) => alu switch
    {
        Isa.ADD => "+=",
        Isa.SUB => "-=",
        Isa.MUL => "*=",
        Isa.DIV => "/=",
        Isa.OR => "|=",
        Isa.AND => "&=",
        Isa.LSH => "<<=",
        Isa.RSH => ">>=",
        Isa.MOD => "%=",
        Isa.XOR => "^=",
        Isa.ARSH => "s>>=",
        _ => "?=",
    };

    private static string JumpSymbol(int jump) => jump switch
    {
        Isa.JEQ => "==",
        Isa.JNE => "!=",
        Isa.JGT => ">",
        Isa.JGE => ">=",
        Isa.JLT => "<",
        Isa.JLE => "<=",
        Isa.JSGT => "s>",
        Isa.JSGE => "s>=",
        Isa.JSLT => "s<",
        Isa.JSLE => "s<=",
        Isa.JSET => "&",
        _ => "?",
    };
}
