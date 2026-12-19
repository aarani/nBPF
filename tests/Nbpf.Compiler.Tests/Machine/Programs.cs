using System.Buffers.Binary;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Core.Insns;
using Nbpf.Elf;

namespace Nbpf.Compiler.Tests.Machine;

/// <summary>Turns compiler output and clang objects into programs the interpreter can run.</summary>
internal static class Programs
{
    /// <summary>One compiled function as interpreter code. Relocations are named, so a map is its field name.</summary>
    internal static BpfCode FromCompiled(CompiledFunction function)
    {
        var relocations = function.Relocations.ToDictionary(
            r => r.Index,
            r => r.Kind switch
            {
                RelocKind.MapFd => ("map", ((MapInfo)r.Target).Name),
                RelocKind.GlobalData => ("global", ((GlobalInfo)r.Target).Name),
                _ => ("call", ((IrFunction)r.Target).Name),
            });
        return new BpfCode(function.Name, function.Instructions, relocations);
    }

    /// <summary>A program section of a clang-built object, with its map and global relocations resolved by symbol name.</summary>
    internal static BpfCode FromObject(string path, string section, string name)
    {
        var elf = ElfReader.Read(File.ReadAllBytes(path));
        var text = elf.FindSection(section)!;
        var instructions = new BpfInsn[text.Data.Length / 8];
        for (var i = 0; i < instructions.Length; i++)
        {
            var slot = text.Data.AsSpan(i * 8, 8);
            instructions[i] = new BpfInsn(
                slot[0], (Reg)(slot[1] & 0xF), (Reg)(slot[1] >> 4),
                BinaryPrimitives.ReadInt16LittleEndian(slot[2..]), BinaryPrimitives.ReadInt32LittleEndian(slot[4..]));
        }

        var relocations = new Dictionary<int, (string, string)>();
        foreach (var reloc in text.Relocations)
        {
            var symbol = elf.Symbols[(int)reloc.SymbolIndex];
            var home = elf.Sections[symbol.SectionIndex].Name;
            relocations[(int)(reloc.Offset / 8)] = home == ".maps" ? ("map", symbol.Name) : ("global", symbol.Name);
        }

        return new BpfCode(name, instructions, relocations);
    }

    /// <summary>
    /// A function and what it calls, compiled: the codes by function name. Everything the root can reach
    /// through <c>call</c> is compiled too.
    /// </summary>
    internal static Dictionary<string, BpfCode> Closure(IrFunction root, DiagnosticBag diagnostics)
    {
        var codes = new Dictionary<string, BpfCode>();
        var work = new Stack<IrFunction>([root]);
        while (work.Count > 0)
        {
            var function = work.Pop();
            if (codes.ContainsKey(function.Name))
                continue;

            var compiled = BackendCompiler.Compile(function, diagnostics)
                ?? throw new InvalidOperationException($"{function.Name} did not compile:\n{string.Join('\n', diagnostics)}");
            codes[function.Name] = FromCompiled(compiled);
            foreach (var call in function.Instructions.Where(i => i.Op == Op.Call))
                work.Push((IrFunction)call.Aux!);
        }

        return codes;
    }
}
