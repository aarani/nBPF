using System.Reflection.Metadata;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

/// <summary>
/// Where a field of a program's context is, from the <c>[ContextField]</c> on its property or accessor (written by eng/gen-helpers.cs from the UAPI header).
/// An array has <see cref="Count"/> elements of <see cref="Size"/> bytes, and its accessors take an index.
/// </summary>
internal sealed record ContextFieldInfo(int Offset, int Size, int Count, bool Writes);

/// <summary>The part of a pair of packet pointers a member reads, from its <c>[ContextPacket]</c>.</summary>
internal enum PacketPart
{
    Cursor,
    Start,
    End,
}

/// <summary>Where the pair of pointers is in the context: the offset of the first, the width of each load, and for the metadata before a packet the offset of its end.</summary>
internal sealed record ContextPacketInfo(PacketPart Part, int Offset, int Width, int? EndOffset)
{
    /// <summary>The offset of the pointer one past the bytes: the one that follows the first, unless the context says where it is.</summary>
    internal int End => EndOffset ?? Offset + Width;
}

/// <summary>
/// Marks a cursor or a pointer (<c>Aux</c>) as of the metadata before the packet, a region of its own for the bounds check: it ends where the packet starts, at
/// <see cref="End"/> in the context.
/// </summary>
internal sealed record PacketMetadata(int End);

/// <summary>Marks a load of a pointer the context holds (<c>ctx-&gt;sk</c>, <c>ctx-&gt;flow_keys</c>); the kernel may give a null socket, and the program checks it.</summary>
internal sealed record ContextPointer(bool Nullable);

/// <summary>Marks a store to the context, which the verifier takes from a register only, never as an immediate.</summary>
internal sealed class ContextStore
{
    internal static readonly ContextStore Instance = new();
}

/// <summary>Reads the attributes of the context types in <c>Nbpf.Kernel</c>: what a program calls on a context (<c>ctx.Len</c>, <c>ctx.Data</c>), or null for any other call.</summary>
internal static class ContextFields
{
    private const string FieldAttribute = "Nbpf.Kernel.ContextFieldAttribute", PacketAttribute = "Nbpf.Kernel.ContextPacketAttribute", ContextAttribute = "Nbpf.Kernel.ProgramContextAttribute";

    /// <summary>The kernel structure a type is a program's context of (<c>[ProgramContext]</c>), or null.</summary>
    internal static string? StructureOf(TypeSig type)
    {
        if (type is ModifiedSig modified)
            return StructureOf(modified.Unmodified);
        if (type is not NamedSig { Definition: { } definition })
            return null;
        var attribute = definition.Assembly.GetType(definition.Handle).CustomAttributes.FirstOrDefault(a => a.TypeName == ContextAttribute);
        return attribute is null ? null : (string)attribute.FixedArguments[0].Value!;
    }

    internal static ContextFieldInfo? Find(MethodRef method) => Callee(method) is { } callee ? Find(callee) : null;

    internal static ContextPacketInfo? FindPacket(MethodRef method) => Callee(method) is { } callee ? FindPacket(callee) : null;

    /// <summary>The same, from the method definition itself: the attribute is on the property of an accessor, or on the method of an array's.</summary>
    internal static ContextFieldInfo? Find(ClrMethod callee) =>
        AttributeOf(callee, FieldAttribute) is not { } attribute
            ? null
            : new ContextFieldInfo(
                (int)attribute.FixedArguments[0].Value!,
                (int)attribute.FixedArguments[1].Value!,
                attribute.NamedArguments.FirstOrDefault(n => n.Name == "Count").Value as int? ?? 1,
                callee.Signature.ReturnType is PrimitiveSig { Code: PrimitiveTypeCode.Void });

    internal static ContextPacketInfo? FindPacket(ClrMethod callee) =>
        AttributeOf(callee, PacketAttribute) is not { } attribute
            ? null
            : new ContextPacketInfo(
                (PacketPart)(int)attribute.FixedArguments[0].Value!,
                (int)attribute.FixedArguments[1].Value!,
                (int)attribute.FixedArguments[2].Value!,
                attribute.NamedArguments.FirstOrDefault(n => n.Name == "EndOffset").Value as int?);

    private static ClrMethod? Callee(MethodRef method) =>
        KernelSurface.OwnerOf(method) is { } owner && KernelSurface.IsKernelAssembly(owner.Assembly)
        && method.Definition is { } definition && definition.Handle.Kind == HandleKind.MethodDefinition
            ? definition.Assembly.GetMethod((MethodDefinitionHandle)definition.Handle)
            : null;

    private static ClrAttribute? AttributeOf(ClrMethod callee, string name)
    {
        if (callee.CustomAttributes.FirstOrDefault(a => a.TypeName == name) is { } own)
            return own;
        if (!callee.Name.StartsWith("get_", StringComparison.Ordinal) && !callee.Name.StartsWith("set_", StringComparison.Ordinal))
            return null;

        var assembly = callee.DeclaringType.Assembly;
        var reader = assembly.Metadata;
        var propertyName = callee.Name["get_".Length..];
        foreach (var propertyHandle in callee.DeclaringType.Definition.GetProperties())
        {
            var property = reader.GetPropertyDefinition(propertyHandle);
            if (reader.GetString(property.Name) == propertyName)
                return ClrAttribute.Read(assembly, property.GetCustomAttributes()).FirstOrDefault(a => a.TypeName == name);
        }

        return null;
    }
}

internal sealed partial class FunctionBuilder
{
    /// <summary>
    /// A read or a write of a field of the program's context, or of a socket the kernel keeps in one (<c>ctx.Len</c>, <c>ctx.SetCb(1, x)</c>): one access at the
    /// field's own offset, of its own size, from the pointer. The verifier takes a constant offset only, so an array takes a constant index.
    /// </summary>
    private Entry? EmitContextField(MethodRef method, Entry[] args, ContextFieldInfo field)
    {
        var context = ValueOf(args[0]);
        var offset = (long)field.Offset;
        if (field.Count > 1)
        {
            var index = PopLike(args[1]);
            if (index.Op != Op.Const || index.Imm < 0 || index.Imm >= field.Count)
                throw Unsupported(DiagnosticCodes.DisallowedCall, $"'{Display(method)}' takes a constant index from 0 to {field.Count - 1}: the verifier reads the context at a fixed offset.");
            offset += index.Imm * field.Size;
        }

        var type = field.Writes ? method.Signature.Parameters[^1] : method.Signature.ReturnType;
        if (MemOf(type, out var shape) is not { } mem)
        {
            // A pointer the context holds: a socket, which may be null, or a flow dissector's keys.
            if (field.Writes || TypeClass.Classify(type) is not { Kind: ClassKind.Wrapper, Shape: IrShape.Ptr } pointee)
                throw Unsupported(DiagnosticCodes.UnsupportedType, $"a context field of type '{type}' cannot be accessed.");
            var pointer = Load(context, MemType.U64, IrShape.Ptr, offset);
            pointer.Aux = new ContextPointer(pointee.IsMapValue);
            return Entry.Of(pointer);
        }

        if (!field.Writes)
            return Entry.Of(Load(context, mem, shape, offset));

        Store(context, PopLike(args[^1]), mem, offset).Aux = ContextStore.Instance;
        return null; // a write gives nothing
    }

    /// <summary>The bytes between two pointers the context holds (<c>data</c> and <c>data_end</c>), which the verifier reads as packet pointers.</summary>
    private IrInst EmitContextPacket(Entry[] args, ContextPacketInfo packet)
    {
        var context = ValueOf(args[0]);
        var value = packet.Part switch
        {
            PacketPart.Cursor => Emit(Op.PacketOf, IrShape.Packet, context),
            PacketPart.Start => Emit(Op.PacketData, IrShape.Ptr, context),
            _ => Emit(Op.PacketDataEnd, IrShape.Ptr, context),
        };
        value.Imm = packet.Part == PacketPart.End ? packet.End : packet.Offset;
        value.Sub = packet.Width;
        if (packet.EndOffset is { } end)
            value.Aux = new PacketMetadata(end);
        return value;
    }
}