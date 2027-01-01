using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Backend;

/// <summary>What a relocation will name when the object is written (M5): a map, a global, or a function.</summary>
public enum RelocKind
{
    /// <summary>An LD_IMM64 that loads a map pointer (pseudo map fd).</summary>
    MapFd,

    /// <summary>An LD_IMM64 that loads the address of a global in .rodata/.data/.bss (pseudo map value).</summary>
    GlobalData,

    /// <summary>An <c>ld_imm64</c> of a kernel variable's address. The target is its <c>KernelVariable</c>.</summary>
    Ksym,

    /// <summary>An LD_IMM64 that loads the address of another function (pseudo func), for a callback.</summary>
    Function,

    /// <summary>A call of a kernel function (a kfunc), by name: an ELF relocation against an undefined symbol.</summary>
    Kfunc,

    /// <summary>A BPF-to-BPF call to another function.</summary>
    Call,

    /// <summary>
    /// An instruction whose immediate is the byte offset of a kernel structure's field: a CO-RE relocation
    /// (<c>FIELD_BYTE_OFFSET</c>) in <c>.BTF.ext</c>, not an ELF relocation. The target is a <c>KernelFieldRead</c>.
    /// </summary>
    CoreFieldOffset,

    /// <summary>A <c>mov</c> of the id a kernel type has in the running kernel's BTF (<c>TYPE_ID_TARGET</c>). The target is the type's name.</summary>
    CoreTypeId,

    /// <summary>A <c>mov</c> of the id a type has in the object's own BTF (<c>TYPE_ID_LOCAL</c>). The target is its <c>TypeSig</c>.</summary>
    CoreTypeIdLocal,

    /// <summary>A <c>mov</c> of a constant that is a CO-RE field byte size (<c>FIELD_BYTE_SIZE</c>), for reading a bit-field.</summary>
    CoreFieldSize,

    /// <summary>A <c>mov</c> of a constant that says whether a field exists in the target kernel (<c>FIELD_EXISTS</c>): 1, or 0.</summary>
    CoreFieldExists,

    /// <summary>A <c>mov</c> of a constant that is a CO-RE left shift (<c>FIELD_LSHIFT_U64</c>).</summary>
    CoreFieldLShift,

    /// <summary>A <c>mov</c> of a constant that is a CO-RE right shift (<c>FIELD_RSHIFT_U64</c>).</summary>
    CoreFieldRShift,
}

internal static class RelocKindExtensions
{
    /// <summary>True for the kinds that are CO-RE relocations in .BTF.ext, not ELF relocations.</summary>
    internal static bool IsCore(this RelocKind kind) => kind is RelocKind.CoreTypeIdLocal or RelocKind.CoreTypeId or RelocKind.CoreFieldOffset or RelocKind.CoreFieldSize or RelocKind.CoreFieldExists or RelocKind.CoreFieldLShift or RelocKind.CoreFieldRShift;

    /// <summary>The <c>enum bpf_core_relo_kind</c> value of a CO-RE relocation.</summary>
    internal static uint CoreKind(this RelocKind kind) => kind switch
    {
        RelocKind.CoreTypeIdLocal => 6,
        RelocKind.CoreTypeId => 7,
        RelocKind.CoreFieldOffset => 0,
        RelocKind.CoreFieldSize => 1,
        RelocKind.CoreFieldExists => 2,
        RelocKind.CoreFieldLShift => 4,
        RelocKind.CoreFieldRShift => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}

public sealed record Relocation(int Index, RelocKind Kind, object Target)
{
    public override string ToString() => $"insn {Index}: {Kind} {Target switch { MapInfo m => m.Name, GlobalInfo g => g.Name, IrFunction f => f.Name, KernelFieldRead k => $"{k.Field.Struct}.{k.Field.Member}", _ => Target }}";
}

/// <summary>Something a call sequence puts into an argument register.</summary>
internal readonly record struct ArgSource(ArgKind Kind, int Reg = -1, long Imm = 0, object? Symbol = null)
{
    internal static ArgSource Register(int reg) => new(ArgKind.Reg, Reg: reg);
    internal static ArgSource Constant(long value) => new(ArgKind.Imm, Imm: value);
    internal static ArgSource Map(MapInfo map) => new(ArgKind.Map, Symbol: map);

    /// <summary>The address <c>r10 + offset</c>.</summary>
    internal static ArgSource Frame(int offset) => new(ArgKind.FrameAddress, Imm: offset);
}

internal enum ArgKind
{
    Reg,
    Imm,
    Map,
    FrameAddress,
}

internal enum MKind
{
    /// <summary>A real BPF instruction, on virtual or physical registers.</summary>
    Insn,

    /// <summary>A position a local jump can target, inside one instruction selection pattern.</summary>
    Label,

    /// <summary>Arguments into R1..R5, a call, and R0 left holding the result. Expanded after allocation.</summary>
    Call,

    /// <summary>The parameters arriving in R1.. copied into their virtual registers. Expanded after allocation.</summary>
    EntryMoves,

    /// <summary><c>r0 = src; exit</c>. Expanded after allocation.</summary>
    Return,
}

/// <summary>
/// One machine instruction. Registers are numbers: 0 to 10 are the physical registers, anything from
/// <see cref="MFunction.FirstVirtual"/> up is virtual until the allocator replaces it.
/// </summary>
internal sealed class MInst
{
    internal MKind Kind;
    internal byte Opcode;
    internal int Dst = MFunction.NoReg;
    internal int Src = MFunction.NoReg;
    internal int Off;
    internal int Imm;

    /// <summary>The 64-bit constant of an LD_IMM64 with no relocation.</summary>
    internal long Imm64;

    /// <summary>The block a jump goes to.</summary>
    internal MBlock? Target;

    /// <summary>For a <see cref="MKind.Label"/>, its id; for a jump, the label it goes to (inside its own block).</summary>
    internal int LabelId = -1;

    internal Relocation? Reloc;
    internal RelocKind? RelocKind;
    internal object? RelocTarget;

    internal List<ArgSource> Args = [];
    internal List<(int Reg, int Index)> Params = [];
    internal int HelperId;
    internal bool Is32Return;
    internal SourceLocation? Loc;

    internal bool IsJump => Kind == MKind.Insn && Isa.Class(Opcode) is Isa.JMP or Isa.JMP32 && (Opcode & 0xF0) is not (Isa.CALL or Isa.EXIT);
    internal bool IsUnconditionalJump => IsJump && (Opcode & 0xF0) == Isa.JA;

    /// <summary>Registers this reads and writes; a register can be both (the destination of <c>add</c>).</summary>
    internal void RegisterUse(List<int> reads, List<int> writes)
    {
        switch (Kind)
        {
            case MKind.Label:
                return;
            case MKind.Call:
                foreach (var arg in Args.Where(a => a.Kind == ArgKind.Reg))
                    reads.Add(arg.Reg);
                return;
            case MKind.EntryMoves:
                foreach (var (reg, _) in Params)
                    writes.Add(reg);
                return;
            case MKind.Return:
                if (Src != MFunction.NoReg)
                    reads.Add(Src);
                return;
        }

        var cls = Isa.Class(Opcode);
        var usesSourceRegister = (Opcode & Isa.X) != 0;
        switch (cls)
        {
            case Isa.ALU or Isa.ALU64:
                var op = Opcode & 0xF0;
                if (op == Isa.MOV)
                {
                    writes.Add(Dst);
                    if (usesSourceRegister)
                        reads.Add(Src);
                }
                else
                {
                    reads.Add(Dst);
                    writes.Add(Dst);
                    if (usesSourceRegister && op != Isa.NEG && op != Isa.END)
                        reads.Add(Src);
                }

                break;
            case Isa.LDX:
                reads.Add(Src);
                writes.Add(Dst);
                break;
            case Isa.LD:
                writes.Add(Dst);
                break;
            case Isa.ST:
                reads.Add(Dst);
                break;
            case Isa.STX:
                reads.Add(Dst);
                reads.Add(Src);
                if ((Opcode & 0xE0) == Isa.ATOMIC && (Imm & Isa.AtomicFetch) != 0)
                    writes.Add(Src); // the old value comes back in the source register
                break;
            case Isa.JMP or Isa.JMP32:
                if (IsJump && !IsUnconditionalJump)
                {
                    reads.Add(Dst);
                    if (usesSourceRegister)
                        reads.Add(Src);
                }

                break;
        }
    }
}

internal sealed class MBlock(string name)
{
    internal string Name { get; } = name;
    internal List<MInst> Insts { get; } = [];

    /// <summary>
    /// For the block of a loop's test: the test holds the first time it is made (a counter that starts at a constant below its constant limit), so the
    /// loop may as well be entered at its body.
    /// </summary>
    internal bool HoldsAtFirst { get; set; }

    /// <summary>Blocks this can jump to. Every block ends in explicit jumps, so the targets of its jump instructions are all of its successors.</summary>
    internal IEnumerable<MBlock> Successors => Insts.Where(i => i.Target is not null).Select(i => i.Target!).Distinct();

    public override string ToString() => Name;
}

/// <summary>A function on its way to machine code.</summary>
internal sealed class MFunction(IrFunction source)
{
    internal const int NoReg = -1;
    internal const int FirstVirtual = 16;

    /// <summary>The frame pointer.</summary>
    internal const int Reg10 = 10;

    internal IrFunction Source { get; } = source;
    internal List<MBlock> Blocks { get; } = [];
    internal int NextVirtual { get; set; } = FirstVirtual;
    internal int NextLabel { get; set; }

    /// <summary>Where each slot lives, as an offset from R10 (negative).</summary>
    internal Dictionary<IrSlot, int> SlotOffsets { get; } = [];

    /// <summary>The offset of the map-call scratch, from R10 (negative), and its size.</summary>
    internal int ScratchOffset { get; set; }

    internal int ScratchBytes { get; set; }

    /// <summary>Slots and scratch: everything the allocator will add spills below.</summary>
    internal int FixedFrameBytes { get; set; }

    internal int NewVirtual() => NextVirtual++;

    internal static bool IsVirtual(int reg) => reg >= FirstVirtual;
}
