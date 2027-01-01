using System.Buffers.Binary;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Elf;

namespace Nbpf.Compiler.Tests;

/// <summary>How big one function is: its instruction slots (an <c>ld_imm64</c> is two) and the bytes of stack it uses.</summary>
internal readonly record struct CodeSize(int Slots, int Stack)
{
    public override string ToString() => $"{Slots} slots, {Stack} bytes of stack";
}

/// <summary>
/// The sizes of the fixtures' programs as this compiler writes them, and of the clang oracles' programs, measured the same way for both where that is
/// possible: a program's slots are its own plus those of every function it calls (clang inlines what this compiler calls), and its stack is its own frame plus
/// the deepest chain of frames below it.
/// </summary>
internal static class ProgramSizes
{
    /// <summary>Every function of every fixture, compiled: the object's class name, and its functions with the programs first.</summary>
    /// <param name="optimize">False for the plain translation.</param>
    internal static SortedDictionary<string, CompiledModule> CompileFixtures(bool optimize = true)
    {
        var diagnostics = new DiagnosticBag();
        var modules = new SortedDictionary<string, CompiledModule>(StringComparer.Ordinal);
        foreach (var model in ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics))
        {
            var module = new IlToIr(model, diagnostics, new Nbpf.Compiler.Helpers.CompilerOptions { Optimize = optimize }).BuildModule();
            modules.Add(model.Type.FullName.Split('.', '+')[^1], BackendCompiler.Compile(module, diagnostics));
        }

        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
            throw new InvalidOperationException("the fixtures did not compile:\n" + string.Join('\n', errors));
        return modules;
    }

    /// <summary>A compiled function alone: its slots and its frame, spills included.</summary>
    internal static CodeSize Own(CompiledFunction function) => new(function.Instructions.Length, function.FrameBytes);

    /// <summary>A compiled function with everything it calls: the slots of all of them, and the frames along the deepest chain.</summary>
    internal static CodeSize WithCalls(CompiledFunction function, CompiledModule module)
    {
        var bySource = module.Functions.ToDictionary(f => f.Source);
        IEnumerable<CompiledFunction> Calls(CompiledFunction from) => from.Relocations
            .Where(r => r.Kind is RelocKind.Call or RelocKind.Function && r.Target is IrFunction target && bySource.ContainsKey(target))
            .Select(r => bySource[(IrFunction)r.Target])
            .Distinct();

        return Closure(function, Calls, Own);
    }

    private static CodeSize Closure<T>(T root, Func<T, IEnumerable<T>> calls, Func<T, CodeSize> own) where T : notnull
    {
        var reached = new HashSet<T>();
        var work = new Stack<T>([root]);
        while (work.Count > 0)
        {
            var next = work.Pop();
            if (!reached.Add(next))
                continue;
            foreach (var callee in calls(next))
                work.Push(callee);
        }

        int Deepest(T function, HashSet<T> path)
        {
            if (!path.Add(function))
                return 0; // recursion is refused elsewhere; a cycle is cut, not followed
            var below = calls(function).Select(c => Deepest(c, path)).DefaultIfEmpty(0).Max();
            path.Remove(function);
            return own(function).Stack + below;
        }

        return new CodeSize(reached.Sum(f => own(f).Slots), Deepest(root, []));
    }

    // ------------------------------------------------------------------ clang's objects

    /// <summary>A function of a clang-built object: where it is, and its instructions.</summary>
    private sealed record ObjectFunction(string Name, string Section, int SectionIndex, int First, int Count, bool Program);

    /// <summary>
    /// The programs of a clang-built object, by name, each with what it calls: the functions of the program sections (every section of code but <c>.text</c>,
    /// which holds the functions clang did not inline). An object with no code, such as the one that only describes structures, has none.
    /// </summary>
    internal static SortedDictionary<string, CodeSize> OfObject(byte[] bytes)
    {
        var elf = ElfReader.Read(bytes);
        var functions = new List<ObjectFunction>();
        foreach (var symbol in elf.Symbols.Where(s => s.Type == ElfSymbolType.Func && s.Size > 0))
        {
            var section = elf.Sections[symbol.SectionIndex];
            functions.Add(new ObjectFunction(symbol.Name, section.Name, section.Index, (int)(symbol.Value / 8), (int)(symbol.Size / 8), section.Name != ".text"));
        }

        ObjectFunction? At(int sectionIndex, long slot) => functions.FirstOrDefault(f => f.SectionIndex == sectionIndex && slot >= f.First && slot < f.First + f.Count);

        IEnumerable<ObjectFunction> Calls(ObjectFunction function)
        {
            var section = elf.Sections[function.SectionIndex];
            var relocations = section.Relocations.ToDictionary(r => (int)(r.Offset / 8));
            for (var i = function.First; i < function.First + function.Count; i++)
            {
                var slot = section.Data.AsSpan(i * 8, 8);
                // A call of another function of the object: BPF_JMP | BPF_CALL with BPF_PSEUDO_CALL in the source register.
                if (slot[0] != 0x85 || slot[1] >> 4 != 1)
                    continue;
                var imm = BinaryPrimitives.ReadInt32LittleEndian(slot[4..]);
                ObjectFunction? target;
                if (relocations.TryGetValue(i, out var relocation))
                {
                    // Against a section: the instruction says how far into it. Against a function: that function.
                    var symbol = elf.Symbols[(int)relocation.SymbolIndex];
                    target = symbol.Type == ElfSymbolType.Func
                        ? functions.FirstOrDefault(f => f.Name == symbol.Name && f.SectionIndex == symbol.SectionIndex)
                        : At(symbol.SectionIndex, imm + 1);
                }
                else
                {
                    target = At(function.SectionIndex, i + imm + 1);
                }

                if (target is null)
                    throw new InvalidDataException($"{function.Name}: the call at instruction {i - function.First} goes to no function of the object");
                yield return target;
            }
        }

        CodeSize Own(ObjectFunction function) =>
            new(function.Count, StackOf(elf.Sections[function.SectionIndex].Data.AsSpan(function.First * 8, function.Count * 8)));

        var sizes = new SortedDictionary<string, CodeSize>(StringComparer.Ordinal);
        foreach (var program in functions.Where(f => f.Program))
            sizes.Add(program.Name, Closure(program, f => Calls(f).Distinct(), Own));
        return sizes;
    }

    /// <summary>
    /// The stack a function's instructions reach: the lowest offset from R10 that one of them reads or writes, or takes the address of
    /// (<c>r2 = r10; r2 += -8</c>, a key handed to a helper). An object file does not say how deep a frame is, so this is what the verifier would count.
    /// </summary>
    internal static int StackOf(ReadOnlySpan<byte> code)
    {
        const int frame = 10;
        var lowest = 0;
        var copies = new HashSet<int>(); // the registers holding R10 itself
        for (var at = 0; at < code.Length; at += 8)
        {
            var opcode = code[at];
            int dst = code[at + 1] & 0xF, src = code[at + 1] >> 4;
            var off = BinaryPrimitives.ReadInt16LittleEndian(code[(at + 2)..]);
            var imm = BinaryPrimitives.ReadInt32LittleEndian(code[(at + 4)..]);
            var cls = opcode & 0x07;
            switch (cls)
            {
                case 0x01 when src == frame: // BPF_LDX: a load through R10
                case 0x02 or 0x03 when dst == frame: // BPF_ST, BPF_STX: a store through R10
                    lowest = Math.Min(lowest, off);
                    break;
            }

            if (opcode == 0xBF && src == frame)
            {
                copies.Add(dst); // r = r10
            }
            else if (opcode == 0x07 && copies.Contains(dst))
            {
                lowest = Math.Min(lowest, imm); // r += imm
                copies.Remove(dst);
            }
            else if (cls is 0x04 or 0x07 or 0x01 or 0x00)
            {
                copies.Remove(dst); // any other write of the register
            }

            if (opcode == 0x18)
                at += 8; // ld_imm64 is two slots
        }

        return -lowest;
    }
}
