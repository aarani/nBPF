using System.Reflection.Metadata;
using Nbpf.Btf;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>
/// What a load of the context of an fentry or fexit program gives, when the value is a pointer: a pointer the verifier knows the kernel type of, which is read
/// with a plain load instead of a probe read. It is the <see cref="IrInst.Aux"/> of that load.
/// </summary>
internal sealed class BtfPointerArgument
{
    internal static readonly BtfPointerArgument Instance = new();
}

/// <summary>What a load of an iterator's context gives for a map's key or value: a pointer that may be null, checked like a map value.</summary>
internal sealed class IteratorBuffer
{
    internal static readonly IteratorBuffer Instance = new();
}

/// <summary>
/// What a load of a writable raw tracepoint's first argument gives: the buffer the verifier types as <c>PTR_TO_TP_BUFFER</c>, which is read and written in place, at
/// constant offsets.
/// </summary>
internal sealed class TracepointBuffer
{
    internal static readonly TracepointBuffer Instance = new();
}

/// <summary>A load of what the modules or programs before an LSM or fmod_ret program decided, which the program may return as it is.</summary>
internal sealed class PreviousReturn
{
    internal static readonly PreviousReturn Instance = new();
}

internal sealed partial class FunctionBuilder
{
    /// <summary>
    /// The parameters of a program on a prototype of the kernel. The function the program is compiled to takes one, the context in R1; what the C# method declares is read from
    /// it at the start: a slot of the context, or for a kprobe a register of <c>struct pt_regs</c>.
    /// </summary>
    private List<IrInst> EmitKernelFunctionParameters(Frame frame)
    {
        var program = _fn.Program!;
        var context = Emit(Op.Param, IrShape.Ptr);
        context.Imm = 0;
        _fn.ParamShapes.Add(IrShape.Ptr);

        var bindings = ProgramParameters.Bind(_fn.Method, program, _owner.Options.TargetKernel, out var problems);
        if (bindings is null)
            throw Unsupported(DiagnosticCodes.Signature, problems.FirstOrDefault(p => !p.Warning)?.Message ?? $"the parameters of '{_fn.Method.Name}' cannot be read.");

        var result = new List<IrInst>();
        foreach (var binding in bindings.Parameters)
        {
            switch (binding.Source)
            {
                case ParameterSource.Context:
                    result.Add(context);
                    break;
                case ParameterSource.UsdtArgument:
                    result.Add(Narrow(ValueOf(InlineUsdt(frame, "ArgValue", context, Const(IrShape.I32, binding.Index))), binding));
                    break;
                case ParameterSource.Argument when program.Kind != ProgramKind.Kprobe:
                {
                    // Each slot is 8 bytes and is read as 8: what is above a narrower argument is whatever the register held.
                    var load = Load(context, MemType.U64, binding.Pointer ? IrShape.Ptr : IrShape.I64, binding.Index * 8);
                    load.Aux = binding switch
                    {
                        { Buffer: true } => IteratorBuffer.Instance,
                        { Writable: true } => TracepointBuffer.Instance,
                        { Pointer: true, Trusted: true } => BtfPointerArgument.Instance,
                        { Previous: true } => PreviousReturn.Instance,
                        _ => null,
                    };
                    result.Add(Narrow(load, binding));
                    break;
                }

                default:
                {
                    var value = EmitRegisterRead(context, binding.Source == ParameterSource.ReturnRegister ? null : binding.Index, binding.Pointer ? IrShape.Ptr : IrShape.I64);
                    result.Add(Narrow(value, binding));
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// The parameters of a netfilter program. Its context is <c>struct bpf_nf_ctx</c>, the hook's state and the packet, two pointers the verifier knows the kernel
    /// types of: the program is compiled to take the context, and each parameter is read from its slot.
    /// </summary>
    private List<IrInst> EmitNetfilterParameters(Frame frame)
    {
        var context = Emit(Op.Param, IrShape.Ptr);
        context.Imm = 0;
        _fn.ParamShapes.Add(IrShape.Ptr);

        var result = new List<IrInst>();
        for (var i = 0; i < frame.ArgClass.Length; i++)
        {
            var load = Load(context, MemType.U64, IrShape.Ptr, i * 8);
            load.Aux = BtfPointerArgument.Instance;
            result.Add(load);
        }

        return result;
    }

    /// <summary>An argument in a register, cut to its C# type where that is narrower than the register's low half.</summary>
    private IrInst NarrowArgument(IrInst value, TypeSig type)
    {
        var underlying = type is NamedSig named ? TypeLayouts.EnumUnderlying(named) ?? type : type;
        ConvKind? kind = underlying is PrimitiveSig primitive
            ? primitive.Code switch
            {
                PrimitiveTypeCode.Boolean or PrimitiveTypeCode.Byte => ConvKind.ZExt8,
                PrimitiveTypeCode.SByte => ConvKind.SExt8,
                PrimitiveTypeCode.Char or PrimitiveTypeCode.UInt16 => ConvKind.ZExt16,
                PrimitiveTypeCode.Int16 => ConvKind.SExt16,
                _ => null,
            }
            : null;
        return kind is { } conversion ? Convert(conversion, IrShape.I32, value) : value;
    }

    /// <summary>The low bytes of a 64-bit argument, as the C# type has them.</summary>
    private IrInst Narrow(IrInst value, ParameterBinding binding)
    {
        if (binding.Pointer || binding.Size == 8)
            return value;

        var low = Convert(ConvKind.ToI32, IrShape.I32, value);
        return (binding.Size, binding.Signed) switch
        {
            (1, false) => Convert(ConvKind.ZExt8, IrShape.I32, low),
            (1, true) => Convert(ConvKind.SExt8, IrShape.I32, low),
            (2, false) => Convert(ConvKind.ZExt16, IrShape.I32, low),
            (2, true) => Convert(ConvKind.SExt16, IrShape.I32, low),
            _ => low,
        };
    }

    /// <summary>The members of <c>struct pt_regs</c> that x86_64 passes the first six arguments in, and the one it returns in.</summary>
    private static readonly string[] X86ArgumentRegisters = ["di", "si", "dx", "cx", "r8", "r9"];

    /// <summary>
    /// One register a probed function was entered with (<paramref name="argument"/>), or returned in (null): what <c>ctx.Arg0</c> and <c>ctx.ReturnValue</c> read. A CO-RE
    /// "field exists" relocation chooses x86_64's register or arm64's (<c>x0</c> to <c>x5</c> of <c>regs</c>), and the verifier never looks at the other branch.
    /// </summary>
    private IrInst EmitRegisterRead(IrInst context, int? argument, IrShape shape)
    {
        var member = argument is { } n ? X86ArgumentRegisters[n] : "ax";
        var x86 = new KernelFieldInfo("pt_regs", member, PtRegsOffset(member));
        var arm64 = new KernelFieldInfo("pt_regs___arm64", "regs", 0, KernelFieldKind.Array, null, 31, 8, KernelFieldKind.Scalar);

        return PerArchitecture(shape,
            () => ReadRegister(context, x86, null, shape),
            () => ReadRegister(context, arm64, argument ?? 0, shape));
    }

    /// <summary>One value read one way on x86_64 and another on arm64.</summary>
    private IrInst PerArchitecture(IrShape shape, Func<IrInst> x86, Func<IrInst> arm64)
    {
        var di = new KernelFieldInfo("pt_regs", "di", PtRegsOffset("di"));
        var exists = Emit(Op.KernelFieldValue, IrShape.I32);
        exists.Imm = 1;
        exists.Sub = 2; // FIELD_EXISTS
        exists.Aux = new KernelFieldRead(di, 8, false);

        var onX86 = NewBlock();
        var onArm64 = NewBlock();
        var done = NewBlock();
        var branch = Emit(Op.Branch, IrShape.Void, exists);
        branch.Targets.Add(onX86);
        branch.Targets.Add(onArm64);
        AddEdge(_cur, onX86);
        AddEdge(_cur, onArm64);
        onX86.Sealed = onArm64.Sealed = true;

        _cur = onX86;
        var fromX86 = x86();
        EmitJump(done);

        _cur = onArm64;
        var fromArm64 = arm64();
        EmitJump(done);

        done.Sealed = true;
        _cur = done;
        var value = new IrInst(Op.Phi, shape) { Id = _nextInst++, Block = done, Loc = _loc };
        value.Operands.Add(fromX86);
        value.Operands.Add(fromArm64);
        done.Insts.Add(value);
        return value;
    }

    private IrInst ReadRegister(IrInst context, KernelFieldInfo field, int? element, IrShape shape)
    {
        var info = new KernelFieldRead(field, 8, false);
        var address = Emit(Op.KernelFieldAddr, IrShape.Ptr, context);
        address.Imm = field.Offset;
        address.Aux = info;
        if (element is > 0)
        {
            var next = Emit(Op.Binary, IrShape.Ptr, address, Const(IrShape.I64, element.Value * 8));
            next.Sub = (int)BinOp.Add;
            address = next;
        }

        var read = Emit(Op.KernelLoad, shape, address);
        read.Sub = (int)MemType.U64;
        read.Aux = info;
        return read;
    }

    private static readonly Lazy<Dictionary<string, int>> PtRegsMembers = new(() =>
        KernelPrototypes.Structure("pt_regs").Members.Where(m => m.Name.Length > 0).ToDictionary(m => m.Name, m => (int)m.BitOffset / 8));

    private static int PtRegsOffset(string member) => PtRegsMembers.Value[member];
}
