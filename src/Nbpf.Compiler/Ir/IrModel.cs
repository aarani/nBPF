using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Ir;

/// <summary>
/// What a value is, structurally. <see cref="Ptr"/> says nothing about what it points to:
/// that is <see cref="PtrKind"/>, which the analysis fills in afterwards.
/// </summary>
public enum IrShape
{
    Void,
    I32,
    I64,
    Ptr,

    /// <summary>A packet cursor: the (data, data_end) pair of an XDP context. Two machine registers at lowering.</summary>
    Packet,

    /// <summary>A map object: a compile-time handle, not a runtime value.</summary>
    Map,
}

/// <summary>What a pointer points into. Computed by <c>KindAnalysis</c>; "None" for non-pointers.</summary>
public enum PtrKind
{
    None,
    Null,
    Ctx,
    Packet,

    /// <summary><c>ctx-&gt;data_end</c>: a packet pointer is compared with it, and it is not dereferenced or moved.</summary>
    PacketEnd,
    Stack,
    Global,

    /// <summary>A kernel pointer the verifier knows the type of (from the arguments of an fentry or fexit program), which a plain load reads.</summary>
    KernelBtf,

    /// <summary>A map value known to be non-null.</summary>
    MapValue,

    /// <summary>The result of a lookup: may be null until checked.</summary>
    MapValueOrNull,

    /// <summary>A pointer into an arena: loads and stores through it, and arithmetic on it, need no check.</summary>
    Arena,

    /// <summary>Paths disagree, or the source is not understood.</summary>
    Mixed,
}

public enum Op
{
    // Values
    Const,

    /// <summary>A value that is never read, standing in for a variable that is not yet assigned on some path (a packet cursor, a map).</summary>
    Undef,
    Param,
    Phi,
    Binary,
    Unary,
    Convert,
    Compare,
    Bswap,

    // Pointers and memory
    StackAddr,
    GlobalAddr,

    /// <summary>The address of the kernel variable in <c>Aux</c> (a <c>KernelVariable</c>), which the loader fills in.</summary>
    KsymAddr,

    /// <summary>The address of a function of the program (an <see cref="IrFunction"/> in <c>Aux</c>), for a helper that calls it back.</summary>
    FuncAddr,

    /// <summary>A call of a kernel function (a <see cref="Frontend.KfuncCall"/> in <c>Aux</c>), with the operands as its arguments.</summary>
    CallKfunc,

    /// <summary>The id in the running kernel's BTF of the structure named in <c>Aux</c>, which the loader fills in (<c>TYPE_ID_TARGET</c>).</summary>
    KernelTypeId,

    /// <summary>The id the object's own BTF gives the type in <c>Aux</c> (a <see cref="IL.TypeSig"/>), for <c>bpf_obj_new</c>.</summary>
    LocalTypeId,
    Load,
    Store,
    MemZero,

    /// <summary>A copy of a pointer on the edge where a null check proved it non-null.</summary>
    Refine,

    // Surface intrinsics

    /// <summary>
    /// A cursor over the bytes between two pointers of the context (<c>ctx.Packet</c>): operand the context, <see cref="IrInst.Imm"/> the first one's offset in it,
    /// <see cref="IrInst.Sub"/> the width of each; for the metadata before a packet, a <c>PacketMetadata</c> in <see cref="IrInst.Aux"/> says where the end is.
    /// </summary>
    PacketOf,

    /// <summary><c>ctx-&gt;data</c> as a pointer (<c>ctx.Data</c>): operand the context, <see cref="IrInst.Imm"/> the field's offset in it.</summary>
    PacketData,

    /// <summary><c>ctx-&gt;data_end</c> (<c>ctx.DataEnd</c>), which packet pointers are compared with; the offset as for <see cref="PacketData"/>.</summary>
    PacketDataEnd,
    PacketHas,
    PacketRefAt,
    PacketTryRead,
    MapRef,
    MapLookup,

    /// <summary>A record reserved in a ring buffer: operand the map, <see cref="IrInst.Imm"/> its size. Null when the buffer is full.</summary>
    RingbufReserve,
    MapUpdate,
    MapDelete,

    /// <summary>The address <c>MapValue.Value</c> refers to; legal only on a non-null pointer.</summary>
    MapValueRef,

    /// <summary>The map a lookup in a map of maps found (<c>InnerMap.Map</c>): the operand's pointer, with the inner maps' template in <c>Aux</c>; legal only on a non-null pointer.</summary>
    InnerMap,

    /// <summary>
    /// An address in an arena as a pointer a program can use (<c>addr_space_cast</c> from the arena's address space): operands the arena (a <see cref="MapRef"/>)
    /// and the address.
    /// </summary>
    ArenaCast,

    /// <summary>
    /// The address of a field of a kernel structure: the operand plus <see cref="IrInst.Imm"/>, which a CO-RE
    /// relocation (<see cref="IrInst.Aux"/>, a <c>KernelFieldRead</c>) corrects at load time. Never dereferenced
    /// by a plain load: it is the source of a <c>bpf_probe_read_kernel</c>.
    /// </summary>
    KernelFieldAddr,

    /// <summary>
    /// A constant the loader corrects with a CO-RE relocation, for reading a bit-field: <see cref="IrInst.Imm"/> is the pinned kernel's value,
    /// <see cref="IrInst.Sub"/> the relocation kind (1 byte size, 4 left shift, 5 right shift), <see cref="IrInst.Aux"/> a <c>KernelFieldRead</c>.
    /// </summary>
    KernelFieldValue,

    /// <summary>
    /// A read of a field at the address in the operand (<see cref="Op.KernelFieldAddr"/>, or an element of an array); <see cref="IrInst.Sub"/> is the <see cref="MemType"/> and
    /// <see cref="IrInst.Aux"/> the <c>KernelFieldRead</c>. It exists only until <c>KernelLoads</c> lowers it: to a load where the verifier knows the pointer's type, else to a <c>bpf_probe_read_kernel</c>.
    /// </summary>
    KernelLoad,

    /// <summary>Operands: (ptr, value). Result is void, or the old value when <see cref="IrInst.Imm"/> is 1.</summary>
    AtomicAdd,
    CallHelper,
    Call,

    // Terminators
    Jump,
    Branch,
    Switch,
    Return,
    Unreachable,
}

public enum BinOp { Add, Sub, Mul, SDiv, UDiv, SRem, URem, And, Or, Xor, Shl, SShr, UShr }

public enum UnOp { Neg, Not }

public enum CmpOp { Eq, Ne, Slt, Sle, Sgt, Sge, Ult, Ule, Ugt, Uge }

/// <summary>Integer conversions. The <c>Ext</c> kinds narrow to 8 or 16 bits and extend back, giving an I32.</summary>
public enum ConvKind { ToI32, SExt64, ZExt64, SExt8, SExt16, ZExt8, ZExt16 }

/// <summary>Width and signedness of a memory access. Loads of the small types produce an I32, U64 an I64 (or pointer).</summary>
public enum MemType { U8, S8, U16, S16, U32, S32, U64 }

/// <summary>What is known about a value on one edge of a branch.</summary>
public enum Fact { NonNull, Null }

public readonly record struct EdgeFact(IrInst Value, Fact Fact);

/// <summary>One operation. An instruction is also the value it produces; operands refer to other instructions.</summary>
public sealed class IrInst
{
    internal IrInst(Op op, IrShape shape)
    {
        Op = op;
        Shape = shape;
    }

    public int Id { get; internal set; }
    public Op Op { get; internal set; }
    public IrShape Shape { get; internal set; }
    public List<IrInst> Operands { get; } = [];

    /// <summary>The constant, offset, size or flag the operation carries.</summary>
    public long Imm { get; internal set; }

    /// <summary>The operation's variant: a <see cref="BinOp"/>, <see cref="UnOp"/>, <see cref="CmpOp"/>, <see cref="ConvKind"/> or <see cref="MemType"/>.</summary>
    public int Sub { get; internal set; }

    /// <summary>What the operation refers to: an <see cref="IrSlot"/>, <see cref="Frontend.GlobalInfo"/>, <see cref="Frontend.MapInfo"/>, <see cref="IrFunction"/>, a helper name, or a type name.</summary>
    public object? Aux { get; internal set; }

    /// <summary>Where this came from in the C# source. For inlined code, the call site.</summary>
    public SourceLocation? Loc { get; internal set; }

    /// <summary>The successors of a terminator; for a <see cref="Op.Switch"/> the default is last.</summary>
    public List<IrBlock> Targets { get; } = [];

    public IrBlock Block { get; internal set; } = null!;

    /// <summary>
    /// For a <see cref="Op.PacketData"/> or <see cref="Op.PacketOf"/>: an earlier load of the same field, on every path to here, whose register holds the pointer
    /// this one is given instead of reading the context again. The verifier knows the packet range of the register, which a check made since the earlier load gave
    /// it. Set by <c>PacketBounds</c>.
    /// </summary>
    internal IrInst? Reuses { get; set; }

    /// <summary>
    /// For a <see cref="Op.PacketTryRead"/>: nothing reads its destination on the path where the read failed, so the zeroes a failed read leaves there
    /// need not be written. Set by the optimizer's <c>DeadStores</c>.
    /// </summary>
    internal bool DeadOnFailure { get; set; }

    /// <summary>For a helper call: the operands that are memory the helper reads or writes, and how many bytes of each.</summary>
    internal IReadOnlyList<(int Operand, int Size)>? Buffers { get; set; }

    /// <summary>
    /// For a helper call: the operands the helper takes a literal null pointer for (<c>default</c>). A pointer that only may be null is checked as for any
    /// helper: up to Linux 7.0 the verifier takes what a sockmap lookup gave as a socket only after the check, and 5.15 takes no maybe-null socket at all.
    /// </summary>
    internal IReadOnlyList<int>? TakesNull { get; set; }

    /// <summary>What this pointer points into, once <c>KindAnalysis</c> has run.</summary>
    public PtrKind Kind { get; internal set; }

    public bool IsTerminator => Op is Op.Jump or Op.Branch or Op.Switch or Op.Return or Op.Unreachable;

    public BinOp BinOp => (BinOp)Sub;
    public UnOp UnOp => (UnOp)Sub;
    public CmpOp CmpOp => (CmpOp)Sub;
    public ConvKind ConvKind => (ConvKind)Sub;
    public MemType MemType => (MemType)Sub;

    public override string ToString() => $"{Op}#{Id}";
}

public sealed class IrBlock
{
    internal IrBlock(int id) => Id = id;

    public int Id { get; }

    /// <summary>The block's name in dumps, <c>b0</c>, <c>b1</c>... in reverse postorder once the function is finished.</summary>
    public string Name { get; internal set; } = "";

    public List<IrInst> Insts { get; } = [];
    public List<IrBlock> Preds { get; } = [];

    /// <summary>Facts about values that hold on entry, when entered along a single edge from a branch.</summary>
    public List<EdgeFact> EntryFacts { get; } = [];

    internal bool Sealed { get; set; }

    public IrInst? Terminator => Insts.Count > 0 && Insts[^1].IsTerminator ? Insts[^1] : null;

    public IEnumerable<IrBlock> Successors => Terminator?.Targets ?? Enumerable.Empty<IrBlock>();

    public override string ToString() => Name;
}

/// <summary>A piece of stack memory: an address-taken local, or a struct local.</summary>
public sealed class IrSlot(int index, string name, int size, int align, TypeSig? type)
{
    public int Index { get; } = index;
    public string Name { get; } = name;
    public int Size { get; } = size;
    public int Align { get; } = align;

    public TypeSig? Type { get; } = type;
}

public sealed class IrFunction(string name, ClrMethod method)
{
    public string Name { get; } = name;
    public ClrMethod Method { get; } = method;

    /// <summary>The attribute that makes this a program entry point, or null for a callee.</summary>
    public Frontend.ProgramInfo? Program { get; internal set; }

    public List<IrShape> ParamShapes { get; } = [];
    public IrShape ReturnShape { get; internal set; }

    /// <summary>True where <c>ctx.ReturnValue</c> is read, whose place in the context depends on how many parameters the traced function has.</summary>
    internal bool ReadsReturnSlot { get; set; }

    /// <summary>Whether the function is compiled to cost less where that changes nothing it does (<c>CompilerOptions.Optimize</c>); false for the plain translation.</summary>
    public bool Optimize { get; internal init; } = true;

    /// <summary>
    /// True for a function the kernel calls back (<c>bpf_loop</c>, <c>bpf_for_each_map_elem</c>, a timer, a comparison of tree nodes). The verifier walks such a
    /// function round by round and, from Linux 6.8, forgets between rounds what it knew of a scalar it did not need exactly.
    /// </summary>
    public bool IsCallback { get; internal set; }

    /// <summary>The register (from 0) the first parameter arrives in: not 0 for a callback whose kernel signature passes something first.</summary>
    public int FirstParameterRegister { get; internal init; }

    /// <summary>For a callback whose pointer parameters point at a node inside an object: where the node is, so that the method is given the object.</summary>
    public int NodeOffset { get; internal init; }

    public List<IrSlot> Slots { get; } = [];

    /// <summary>
    /// What this function itself needs on the stack, in bytes, before register spills: its slots (each
    /// rounded up to 8) plus the scratch the map calls need for their key and value. -1 until
    /// <c>StackAccounting</c> has run.
    /// </summary>
    public int FrameBytes { get; internal set; } = -1;

    /// <summary>The part of <see cref="FrameBytes"/> that is map-call scratch.</summary>
    public int TemporaryBytes { get; internal set; }

    /// <summary>This function's frame plus the deepest chain of calls below it. -1 until accounted.</summary>
    public int ChainBytes { get; internal set; } = -1;

    /// <summary>Reachable blocks in reverse postorder; the first is the entry.</summary>
    public List<IrBlock> Blocks { get; internal set; } = [];

    public IrBlock Entry => Blocks[0];

    public IEnumerable<IrInst> Instructions => Blocks.SelectMany(b => b.Insts);

    public override string ToString() => Name;
}

/// <summary>Everything compiled from one <c>[BpfObject]</c> class.</summary>
public sealed class IrModule(Frontend.BpfObjectModel obj)
{
    public Frontend.BpfObjectModel Object { get; } = obj;
    public List<IrFunction> Functions { get; } = [];

    /// <summary>The oldest kernel the object has to load on (<c>--target-kernel</c>), where what the object declares depends on it.</summary>
    public Helpers.KernelVersion TargetKernel { get; init; }

    /// <summary>Whether the object is compiled to cost less where that changes nothing it does (<c>CompilerOptions.Optimize</c>).</summary>
    public bool Optimize { get; init; } = true;
}
