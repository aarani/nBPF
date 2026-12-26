using System.Runtime.InteropServices;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.ObjectFile;

/// <summary>One program after relocation: a self-contained instruction stream the
/// kernel can verify, with any called subprograms appended.</summary>
internal sealed record LinkedProgram(
    string Name,          // ELF function symbol, e.g. "handle_exec"
    string SectionName,   // e.g. "tracepoint/syscalls/sys_enter_execve"
    BpfProgType Type,
    BpfInsn[] Insns,
    IReadOnlyList<BpfInsnSegment> Segments); // where each run of Insns came from in the object

/// <summary>
/// A run of a linked program's instructions and where it came from in the object file: the program itself, then each
/// subprogram appended after it. The verifier's log numbers instructions in the linked program, so this is what turns
/// one of those numbers back into a position in a section (and, through <c>.BTF.ext</c>, a source line).
/// </summary>
/// <param name="FirstInsn">Index of the run's first instruction in the linked program.</param>
/// <param name="Section">The ELF section the run was copied from (a program's own, or <c>.text</c>).</param>
/// <param name="SectionInsn">Index in that section, in instructions, of the run's first instruction.</param>
/// <param name="Count">Instructions in the run.</param>
public readonly record struct BpfInsnSegment(int FirstInsn, string Section, int SectionInsn, int Count);

/// <summary>Where an object's <c>__arena</c> globals are: its arena map, and the offset in it that their section starts at.</summary>
internal readonly record struct ArenaPlace(int MapFd, long Offset);

/// <summary>
/// The relocation engine (DESIGN §4.4, steps 1–3): patches map fds and global-data
/// references into ld_imm64 instructions and statically links subprogram calls.
/// Pure — takes fds as data, performs no syscalls, so it is testable anywhere.
/// </summary>
internal static class BpfLinker
{
    /// <summary>
    /// Relocates every program in the object. <paramref name="mapFds"/> is keyed by
    /// <see cref="BpfMapSpec.Name"/>: user maps by symbol name ("counts"), global
    /// data by section name (".rodata", ".data.foo"). CO-RE relocations are applied before this runs
    /// (<see cref="CoreRelocator"/>); <paramref name="externs"/> is what the object's externs resolved to.
    /// </summary>
    internal static IReadOnlyList<LinkedProgram> Link(
        IElfObject elf, IReadOnlyDictionary<string, int> mapFds, Externs? externs = null, ArenaPlace? arena = null)
    {
        Check(elf);
        if (!BitConverter.IsLittleEndian)
            throw new NotSupportedException(
                "Relocation assumes a little-endian host to reinterpret instruction bytes.");

        var programs = new List<LinkedProgram>();
        foreach (var section in ProgramSections(elf))
        {
            if (!ProgSections.TryResolve(section.Name, out var progType))
                throw new NotSupportedException(
                    $"Program section '{section.Name}' has no known type; " +
                    $"supported prefixes: {ProgSections.SupportedPrefixes};" +
                    $" or exact names: {ProgSections.SupportedFixedNames}.");

            foreach (var symbol in elf.Symbols)
            {
                if (symbol.Type == ElfSymbolType.Func && symbol.SectionIndex == section.Index)
                    programs.Add(LinkProgram(elf, mapFds, externs, arena, section, symbol, progType));
            }
        }

        return programs;
    }

    /// <summary>
    /// What an object is refused for as soon as its ELF is read, as libbpf refuses it when it opens it: a byte order other than this loader's, and
    /// a static function in a program section, which is neither a program (nothing outside the object names it) nor a subprogram (those are in
    /// <c>.text</c>).
    /// </summary>
    internal static void Check(IElfObject elf)
    {
        if (elf.Endianness == ElfEndianness.Big)
            throw new NotSupportedException(
                "The object is big-endian (built for bpfeb), and only little-endian BPF objects can be loaded: compile it with clang -target bpfel.");
        if (elf.Class != ElfClass.Elf64 || elf.Endianness != ElfEndianness.Little)
            throw new NotSupportedException("Only little-endian ELF64 BPF objects are supported.");

        foreach (var section in ProgramSections(elf))
        {
            foreach (var symbol in elf.Symbols)
            {
                if (symbol.Type == ElfSymbolType.Func && symbol.SectionIndex == section.Index && symbol.Binding == ElfSymbolBinding.Local)
                    throw new NotSupportedException(
                        $"Section '{section.Name}': program '{symbol.Name}' is static and not supported. A program is a global function; one that " +
                        "programs call goes in .text, with no SEC().");
            }
        }
    }

    /// <summary>The executable sections that hold programs: all but <c>.text</c>, which holds the subprograms.</summary>
    private static IEnumerable<IElfSection> ProgramSections(IElfObject elf) =>
        elf.Sections.Where(s => s.Type == ElfSectionType.ProgBits && (s.Flags & ElfSectionFlags.Execute) != 0 && s.Name != ".text");

    private static LinkedProgram LinkProgram(
        IElfObject elf, IReadOnlyDictionary<string, int> mapFds, Externs? externs, ArenaPlace? arena,
        IElfSection section, in ElfSymbol program, BpfProgType progType)
    {
        var insns = new List<BpfInsn>();
        insns.AddRange(SliceInsns(section, program));
        var segments = new List<BpfInsnSegment> { new(0, section.Name, (int)(program.Value / 8), insns.Count) };

        // Relocations to apply, keyed by instruction index in the combined stream.
        // Appending a subprogram enqueues that subprogram's own relocations too, so
        // .text-internal map/data/call references keep working.
        var pending = new Queue<PendingPatch>();
        Enqueue(pending, section, program, combinedBase: 0);

        // Functions already in the stream, by symbol index → combined start insn.
        var appended = new Dictionary<int, int> { [program.Index] = 0 };

        while (pending.Count > 0)
        {
            var (index, pendingRelocation, callSection, callTarget) = pending.Dequeue();
            if (pendingRelocation is not { } relocation)
            {
                // A call clang resolved itself, inside one section.
                Call(elf, program.Name, insns, index, callSection, callTarget, pending, appended, segments);
                continue;
            }

            var symbol = ResolveSymbol(elf, relocation);
            // An extern (__ksym, __kconfig) is in no section of the object.
            if (symbol.SectionIndex == 0 && externs is not null && externs.TryGet(symbol.Name, out var found))
            {
                PatchExtern(program.Name, insns, index, relocation.Type, symbol.Name, found, mapFds);
                continue;
            }

            var target = ResolveSection(elf, program.Name, symbol);

            switch (relocation.Type)
            {
                // The address of a function, for a helper that calls it back.
                case BpfRelocationType.Bpf64_64 when target.Name == ".text":
                    PatchFunctionAddress(elf, program.Name, insns, index, symbol, target, pending, appended, segments);
                    break;

                case BpfRelocationType.Bpf64_64:
                    PatchLdImm64(program.Name, insns, index, symbol, target, mapFds, arena);
                    break;

                case BpfRelocationType.Bpf64_32:
                    PatchCall(elf, program.Name, insns, index, symbol, target, pending, appended, segments);
                    break;

                default:
                    throw new NotSupportedException(
                        $"Program '{program.Name}': relocation type {relocation.Type} " +
                        $"against '{symbol.Name}' is not supported.");
            }
        }

        return new LinkedProgram(program.Name, section.Name, progType, insns.ToArray(), segments);
    }

    /// <summary>A call of a kfunc, or an ld_imm64 of a kernel function, variable, symbol or configuration value.</summary>
    private static void PatchExtern(
        string programName, List<BpfInsn> insns, int index, BpfRelocationType type, string name, in Extern found, IReadOnlyDictionary<string, int> mapFds)
    {
        if (type == BpfRelocationType.Bpf64_32)
        {
            if (insns[index].OpCode != Asm.CallOpCode || found.Kind != ExternKind.Function)
                throw new InvalidDataException($"Program '{programName}': the call of '{name}' is not a call of a kernel function.");
            // A weak kfunc the kernel lacks leaves a call that no verifier takes, to be skipped by the program's own check (bpf_ksym_exists).
            insns[index] = found.Missing ? insns[index].WithSrcImm(0, MissingKfunc) : insns[index].WithSrcImm(Asm.PseudoKfuncCall, found.BtfId);
            return;
        }

        if (type != BpfRelocationType.Bpf64_64 || index + 1 >= insns.Count || insns[index].OpCode != Asm.LdImm64OpCode)
            throw new InvalidDataException($"Program '{programName}': the reference to '{name}' does not land on a two-slot ld_imm64 instruction.");

        var addend = insns[index].Imm;
        var (source, low, high) = found.Kind switch
        {
            _ when found.Missing => ((byte)0, 0, 0),
            ExternKind.Function or ExternKind.Variable => (Asm.PseudoBtfId, found.BtfId, 0),
            ExternKind.Address => ((byte)0, unchecked((int)(found.Address + (ulong)addend)), unchecked((int)((found.Address + (ulong)addend) >> 32))),
            _ => (Asm.PseudoMapValue, mapFds[".kconfig"], found.Offset + addend),
        };
        insns[index] = insns[index].WithSrcImm(source, low);
        insns[index + 1] = insns[index + 1].WithImm(high);
    }

    /// <summary>The helper number a call of a missing weak kfunc is given: none has it, so the verifier refuses it only if it can be reached.</summary>
    private const int MissingKfunc = 0x0bad2310;

    /// <summary>Map and global-data references: a two-slot ld_imm64 whose imm gets
    /// the map fd — and, for data, whose high slot gets the offset into the value.</summary>
    private static void PatchLdImm64(
        string programName, List<BpfInsn> insns, int index, in ElfSymbol symbol,
        IElfSection target, IReadOnlyDictionary<string, int> mapFds, ArenaPlace? arena)
    {
        if (index + 1 >= insns.Count || insns[index].OpCode != Asm.LdImm64OpCode)
            throw new InvalidDataException(
                $"Program '{programName}': Bpf64_64 relocation against '{symbol.Name}' does " +
                "not land on a two-slot ld_imm64 instruction.");

        if (target.Name == ".maps")
        {
            if (!mapFds.TryGetValue(symbol.Name, out int fd))
                throw new InvalidDataException(
                    $"Program '{programName}' references map '{symbol.Name}', " +
                    "which has no created map.");
            insns[index] = insns[index].WithSrcImm(Asm.PseudoMapFd, fd);
            return;
        }

        if (GlobalDataSections.Classify(target.Name) is not null)
        {
            if (!mapFds.TryGetValue(target.Name, out int sectionFd))
                throw new InvalidDataException(
                    $"Program '{programName}' references '{symbol.Name}' in '{target.Name}', " +
                    "but no map was created for that section.");
            // Global variable: fd of the section's array map in the low slot, byte
            // offset of the variable within the value in the high slot. The offset
            // is the symbol's position plus whatever addend clang left in the
            // instruction (SHT_REL puts the addend in the patched field itself).
            long offset = (long)symbol.Value + insns[index].Imm;
            insns[index] = insns[index].WithSrcImm(Asm.PseudoMapValue, sectionFd);
            insns[index + 1] = insns[index + 1].WithImm(checked((int)offset));
            return;
        }

        if (target.Name == BpfMapPlanner.ArenaSection && arena is { } place)
        {
            // An __arena variable: like a global, at its place in the arena map's memory. An arena is up to 4 GB and the kernel reads the offset as
            // unsigned, so it is not held to the positive half of the instruction's immediate.
            long offset = place.Offset + (long)symbol.Value + insns[index].Imm;
            if (offset < 0 || offset > uint.MaxValue)
                throw new InvalidDataException($"Program '{programName}': '{symbol.Name}' is at offset {offset} of the arena, which is not inside its 4 GB.");
            insns[index] = insns[index].WithSrcImm(Asm.PseudoMapValue, place.MapFd);
            insns[index + 1] = insns[index + 1].WithImm(unchecked((int)(uint)offset));
            return;
        }

        throw new NotSupportedException(
            $"Program '{programName}': cannot relocate '{symbol.Name}' in section " +
            $"'{target.Name}' — only .maps and global-data references are supported.");
    }

    /// <summary>Subprogram calls: append the callee (once) and point the call's imm
    /// at it, pc-relative. This is static linking, DESIGN §4.4 step 3.</summary>
    private static void PatchCall(
        IElfObject elf, string programName, List<BpfInsn> insns, int index,
        in ElfSymbol symbol, IElfSection text,
        Queue<PendingPatch> pending, Dictionary<int, int> appended, List<BpfInsnSegment> segments)
    {
        if (insns[index].OpCode != Asm.CallOpCode ||
            (byte)insns[index].Src != Asm.PseudoCall)
            throw new InvalidDataException(
                $"Program '{programName}': Bpf64_32 relocation against '{symbol.Name}' does " +
                "not land on a BPF_PSEUDO_CALL instruction.");

        if (text.Name != ".text")
            throw new NotSupportedException(
                $"Program '{programName}': call relocation targets section '{text.Name}'; " +
                "only .text subprogram calls are supported.");

        // libbpf's rule: the callee's insn index within .text is the symbol's offset
        // plus the call's existing imm plus one (clang leaves imm = -1, so a section
        // symbol resolves to index st_value/8 and a func symbol to its own start).
        long targetInsn = (long)(symbol.Value / 8) + insns[index].Imm + 1;

        Call(elf, programName, insns, index, text, targetInsn, pending, appended, segments);
    }

    /// <summary>Points the call at <paramref name="index"/> at instruction <paramref name="targetInsn"/> of
    /// <paramref name="section"/>, appending the function there to the stream if it is not in it yet.</summary>
    private static void Call(
        IElfObject elf, string programName, List<BpfInsn> insns, int index, IElfSection section, long targetInsn,
        Queue<PendingPatch> pending, Dictionary<int, int> appended, List<BpfInsnSegment> segments)
    {
        int combinedTarget = Append(elf, programName, insns, section, targetInsn, pending, appended, segments);
        insns[index] = insns[index].WithImm(combinedTarget - index - 1);
    }

    /// <summary>A function's address (a callback): the function is appended like a callee, and the ld_imm64 says how far from it that is (BPF_PSEUDO_FUNC).</summary>
    private static void PatchFunctionAddress(
        IElfObject elf, string programName, List<BpfInsn> insns, int index,
        in ElfSymbol symbol, IElfSection text,
        Queue<PendingPatch> pending, Dictionary<int, int> appended, List<BpfInsnSegment> segments)
    {
        if (index + 1 >= insns.Count || insns[index].OpCode != Asm.LdImm64OpCode)
            throw new InvalidDataException(
                $"Program '{programName}': Bpf64_64 relocation against '{symbol.Name}' does not land on a two-slot ld_imm64 instruction.");

        // The addend of a Bpf64_64 relocation is in bytes, as for data.
        long targetInsn = ((long)symbol.Value + insns[index].Imm) / 8;
        int combinedTarget = Append(elf, programName, insns, text, targetInsn, pending, appended, segments);
        insns[index] = insns[index].WithSrcImm(Asm.PseudoFunc, combinedTarget - index - 1);
        insns[index + 1] = insns[index + 1].WithImm(0);
    }

    /// <summary>Appends the function of <paramref name="section"/> that has <paramref name="targetInsn"/>, once, and says where that instruction is now.</summary>
    private static int Append(
        IElfObject elf, string programName, List<BpfInsn> insns, IElfSection section, long targetInsn,
        Queue<PendingPatch> pending, Dictionary<int, int> appended, List<BpfInsnSegment> segments)
    {
        var callee = FindFunction(elf, programName, section, targetInsn);
        if (!appended.TryGetValue(callee.Index, out int calleeBase))
        {
            calleeBase = insns.Count;
            appended[callee.Index] = calleeBase;
            var slice = SliceInsns(section, callee);
            insns.AddRange(slice);
            segments.Add(new BpfInsnSegment(calleeBase, section.Name, (int)(callee.Value / 8), insns.Count - calleeBase));
            Enqueue(pending, section, callee, calleeBase);
        }

        return calleeBase + (int)(targetInsn - (long)(callee.Value / 8));
    }

    /// <summary>The FUNC symbol in the section whose byte range contains the given insn.</summary>
    private static ElfSymbol FindFunction(
        IElfObject elf, string programName, IElfSection section, long targetInsn)
    {
        long byteOffset = targetInsn * 8;
        foreach (var symbol in elf.Symbols)
        {
            if (symbol.Type == ElfSymbolType.Func && symbol.SectionIndex == section.Index &&
                (long)symbol.Value <= byteOffset && byteOffset < (long)(symbol.Value + symbol.Size))
                return symbol;
        }

        throw new InvalidDataException(
            $"Program '{programName}': call target at {section.Name} instruction {targetInsn} " +
            "is not inside any function symbol.");
    }

    /// <summary>The function's slice of its section, reinterpreted as instructions.</summary>
    private static ReadOnlySpan<BpfInsn> SliceInsns(IElfSection section, in ElfSymbol symbol)
    {
        if (symbol.Size == 0 || symbol.Size % 8 != 0 ||
            symbol.Value + symbol.Size > (ulong)section.Data.Length)
            throw new InvalidDataException(
                $"Function '{symbol.Name}' spans [{symbol.Value}, {symbol.Value + symbol.Size}) " +
                $"of '{section.Name}', which is not a whole number of instructions inside it.");

        return MemoryMarshal.Cast<byte, BpfInsn>(
            section.Data.AsSpan((int)symbol.Value, (int)symbol.Size));
    }

    /// <summary>One instruction to patch: by a relocation, or, for a call clang left without one, to
    /// the instruction of its own section it names.</summary>
    private readonly record struct PendingPatch(int Insn, ElfRelocation? Relocation, IElfSection Section, long Target);

    /// <summary>Queues what has to be patched in the function, rebased to its position in the combined
    /// stream: the section relocations that fall inside it, and its calls that have none. Clang writes
    /// no relocation for a call to a static function of the same section, only the distance to it,
    /// which appending the functions in another order breaks (libbpf follows these too).</summary>
    private static void Enqueue(
        Queue<PendingPatch> pending, IElfSection section, in ElfSymbol function,
        int combinedBase)
    {
        var insns = SliceInsns(section, function);
        var relocated = new HashSet<int>();
        foreach (var relocation in section.Relocations)
        {
            if (relocation.Offset < function.Value ||
                relocation.Offset >= function.Value + function.Size)
                continue;

            if (relocation.Offset % 8 != 0)
                throw new InvalidDataException(
                    $"Relocation at 0x{relocation.Offset:X} in '{section.Name}' is not on " +
                    "an instruction boundary.");

            int local = (int)((relocation.Offset - function.Value) / 8);
            relocated.Add(local);
            pending.Enqueue(new(combinedBase + local, relocation, section, 0));
        }

        for (int i = 0; i < insns.Length; i++)
        {
            if (insns[i].OpCode == Asm.CallOpCode && (byte)insns[i].Src == Asm.PseudoCall && !relocated.Contains(i))
                pending.Enqueue(new(combinedBase + i, null, section, (long)(function.Value / 8) + i + insns[i].Imm + 1));
        }
    }

    private static ElfSymbol ResolveSymbol(IElfObject elf, in ElfRelocation relocation)
    {
        if (relocation.SymbolIndex >= elf.Symbols.Count)
            throw new InvalidDataException(
                $"Relocation names symbol {relocation.SymbolIndex}, " +
                "which is outside the symbol table.");
        return elf.Symbols[(int)relocation.SymbolIndex];
    }

    /// <summary>The section a relocated symbol lives in. Undefined symbols are the
    /// extern case, which Phase 1 does not handle.</summary>
    private static IElfSection ResolveSection(IElfObject elf, string programName, in ElfSymbol symbol)
    {
        if (symbol.SectionIndex == 0 || symbol.SectionIndex >= elf.Sections.Count)
            throw new NotSupportedException(
                $"Program '{programName}': symbol '{symbol.Name}' is undefined or in a " +
                "special section — externs are not supported yet.");
        return elf.Sections[symbol.SectionIndex];
    }
}
