using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>How the compiler represents a C# type.</summary>
internal enum ClassKind
{
    Void,

    /// <summary>An integer, enum, bool, pointer or managed reference: one SSA value.</summary>
    Scalar,

    /// <summary>
    /// A kernel-surface struct that is really one value (<c>XdpContext</c>, <c>Packet</c>,
    /// <c>MapValue&lt;T&gt;</c>). Its locals are SSA variables, not memory, and taking its
    /// address is only meaningful as the receiver of one of its own methods.
    /// </summary>
    Wrapper,

    /// <summary>A struct with a memory layout (a packet header): its locals live in stack slots.</summary>
    Aggregate,

    /// <summary>A map object: only ever the value of a static field.</summary>
    Map,

    Unsupported,
}

internal sealed record TypeClass(
    ClassKind Kind,
    IrShape Shape = IrShape.Void,
    TypeLayout? Layout = null,
    bool IsMapValue = false,
    string? Reason = null)
{
    internal static readonly TypeClass Void = new(ClassKind.Void);

    internal static TypeClass Scalar(IrShape shape) => new(ClassKind.Scalar, shape);

    internal static TypeClass Unsupported(string reason) => new(ClassKind.Unsupported, Reason: reason);

    /// <summary>True for the sockets, which are a pointer that may be null and, unlike the other wrappers of one, can be kept in a field of a struct.</summary>
    internal static bool IsSocket(TypeSig type) => type switch
    {
        ModifiedSig m => IsSocket(m.Unmodified),
        NamedSig { FullName: "Nbpf.Kernel.BpfSocket" or "Nbpf.Kernel.BpfTcpSocket" } => true,
        _ => false,
    };

    internal static TypeClass Classify(TypeSig type)
    {
        switch (type)
        {
            case ModifiedSig m:
                return Classify(m.Unmodified);
            case ByRefSig or PointerSig:
                return Scalar(IrShape.Ptr);
            case var map when MapSurface.IsMapType(map):
                return new TypeClass(ClassKind.Map, IrShape.Map);
            case GenericInstSig { Generic.FullName: MapSurface.InnerMapWrapper }: // a map that may be null, checked like a map value
                return new TypeClass(ClassKind.Wrapper, IrShape.Ptr, IsMapValue: true);
            case PrimitiveSig p:
                return p.Code switch
                {
                    System.Reflection.Metadata.PrimitiveTypeCode.Void => Void,
                    System.Reflection.Metadata.PrimitiveTypeCode.Boolean or System.Reflection.Metadata.PrimitiveTypeCode.Byte
                        or System.Reflection.Metadata.PrimitiveTypeCode.SByte or System.Reflection.Metadata.PrimitiveTypeCode.Char
                        or System.Reflection.Metadata.PrimitiveTypeCode.Int16 or System.Reflection.Metadata.PrimitiveTypeCode.UInt16
                        or System.Reflection.Metadata.PrimitiveTypeCode.Int32 or System.Reflection.Metadata.PrimitiveTypeCode.UInt32 => Scalar(IrShape.I32),
                    System.Reflection.Metadata.PrimitiveTypeCode.Int64 or System.Reflection.Metadata.PrimitiveTypeCode.UInt64
                        or System.Reflection.Metadata.PrimitiveTypeCode.IntPtr or System.Reflection.Metadata.PrimitiveTypeCode.UIntPtr => Scalar(IrShape.I64),
                    _ => Unsupported($"'{type}' has no BPF representation (no floating point, strings or objects)"),
                };
            case NamedSig { FullName: "Nbpf.Kernel.BpfSocket" or "Nbpf.Kernel.BpfTcpSocket" }: // a pointer that may be null, checked like a map value
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.PercpuPtr`1" }:
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.MapValue`1" }:
                return new TypeClass(ClassKind.Wrapper, IrShape.Ptr, IsMapValue: true);
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.KPtr`1" }:
                return new TypeClass(ClassKind.Wrapper, IrShape.Ptr);
            case NamedSig { FullName: "Nbpf.Kernel.BpfFlowKeys" or "Nbpf.Kernel.LircContext" or "Nbpf.Kernel.TracepointContext" or "Nbpf.Kernel.KprobeContext" or KernelSurface.UsdtContext or "Nbpf.Kernel.FentryContext" or "Nbpf.Kernel.FexitContext"
                or "Nbpf.Kernel.RawTracepointContext" or "Nbpf.Kernel.FmodRetContext" or "Nbpf.Kernel.LsmContext" or "Nbpf.Kernel.IteratorContext" or "Nbpf.Kernel.PerfEventContext" or "Nbpf.Kernel.SeqOutput" }:
                return new TypeClass(ClassKind.Wrapper, IrShape.Ptr);
            case NamedSig { FullName: "Nbpf.Kernel.Packet" }:
                return new TypeClass(ClassKind.Wrapper, IrShape.Packet);
            case NamedSig context when ContextFields.StructureOf(context) is not null || TracepointFields.EventOf(context) is not null:
                return new TypeClass(ClassKind.Wrapper, IrShape.Ptr);
            case NamedSig named when TypeLayouts.EnumUnderlying(named) is { } underlying:
                return Classify(underlying);
            case NamedSig { IsValueType: true } named:
                var layout = TypeLayouts.Of(named, out var reason);
                return layout is null ? Unsupported(reason!) : new TypeClass(ClassKind.Aggregate, IrShape.Void, layout);
            case GenericInstSig { Generic.IsValueType: true } generic when TypeLayouts.Of(generic, out _) is { Array: not null } array:
                // An array in a kernel structure (`Array6<byte>`): a struct with a layout, like any other.
                return new TypeClass(ClassKind.Aggregate, IrShape.Void, array);
            default:
                return Unsupported($"'{type}' has no BPF representation");
        }
    }
}
