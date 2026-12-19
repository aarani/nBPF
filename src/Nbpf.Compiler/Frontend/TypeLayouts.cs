using System.Reflection;
using System.Reflection.Metadata;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>Size and alignment of a type as it lies in memory, and where its fields are.</summary>
public sealed class TypeLayout(int size, int align, IReadOnlyDictionary<string, FieldLayout> fields)
{
    public int Size { get; } = size;
    public int Align { get; } = align;
    public IReadOnlyDictionary<string, FieldLayout> Fields { get; } = fields;
}

public sealed record FieldLayout(int Offset, TypeSig Type);

/// <summary>
/// Computes the memory layout of the blittable types programs use: primitives, enums
/// and structs of those, honoring <c>StructLayout</c> packing. Tests check the answers
/// against the runtime's own <c>Unsafe.SizeOf</c> and <c>Marshal.OffsetOf</c>.
/// </summary>
public static class TypeLayouts
{
    /// <summary>The layout of <paramref name="type"/>, or null with <paramref name="reason"/> when it has none the compiler can use.</summary>
    public static TypeLayout? Of(TypeSig type, out string? reason)
    {
        reason = null;
        switch (type)
        {
            case PrimitiveSig p:
                var size = PrimitiveSize(p.Code);
                if (size == 0)
                {
                    reason = $"'{type}' has no BPF representation";
                    return null;
                }

                return new TypeLayout(size, size, EmptyFields);
            case ByRefSig or PointerSig:
                return new TypeLayout(8, 8, EmptyFields);
            case ModifiedSig m:
                return Of(m.Unmodified, out reason);
            case NamedSig { Definition: { } definition, IsValueType: true }:
                return OfDefinition(definition, out reason);
            case NamedSig { IsValueType: true }:
                reason = $"the layout of '{type}' is unknown: its assembly was not found";
                return null;
            default:
                reason = $"'{type}' is not a value type, so it has no fixed layout";
                return null;
        }
    }

    /// <summary>The underlying integer type of an enum, or null when <paramref name="type"/> is not an enum we can see.</summary>
    public static PrimitiveSig? EnumUnderlying(TypeSig type)
    {
        if (type is not NamedSig { Definition: { } definition })
            return null;

        var clr = definition.Assembly.GetType(definition.Handle);
        if (clr.BaseType is not NamedSig { FullName: "System.Enum" })
            return null;

        return clr.Fields.FirstOrDefault(f => !f.IsStatic)?.FieldType as PrimitiveSig;
    }

    private static readonly IReadOnlyDictionary<string, FieldLayout> EmptyFields = new Dictionary<string, FieldLayout>();

    private static int PrimitiveSize(PrimitiveTypeCode code) => code switch
    {
        PrimitiveTypeCode.Boolean or PrimitiveTypeCode.Byte or PrimitiveTypeCode.SByte => 1,
        PrimitiveTypeCode.Char or PrimitiveTypeCode.Int16 or PrimitiveTypeCode.UInt16 => 2,
        PrimitiveTypeCode.Int32 or PrimitiveTypeCode.UInt32 => 4,
        PrimitiveTypeCode.Int64 or PrimitiveTypeCode.UInt64 or PrimitiveTypeCode.IntPtr or PrimitiveTypeCode.UIntPtr => 8,
        _ => 0,
    };

    private static TypeLayout? OfDefinition(TypeDefinitionRef definition, out string? reason)
    {
        reason = null;
        var clr = definition.Assembly.GetType(definition.Handle);

        if (TypeLayouts.EnumUnderlying(new NamedSig(null, clr.FullName, true, definition)) is { } underlying)
            return Of(underlying, out reason);

        if ((clr.Attributes & TypeAttributes.LayoutMask) == TypeAttributes.ExplicitLayout)
        {
            reason = $"'{clr.FullName}' uses explicit field offsets, which the compiler does not read yet";
            return null;
        }

        var reader = definition.Assembly.Metadata;
        var declared = reader.GetTypeDefinition(clr.Handle).GetLayout();
        // StructLayout(Pack = 0) leaves packing to the default, which for blittable data is natural alignment.
        var pack = declared.PackingSize is 0 ? int.MaxValue : declared.PackingSize;

        var offset = 0;
        var align = 1;
        var fields = new Dictionary<string, FieldLayout>();
        foreach (var field in clr.Fields.Where(f => !f.IsStatic))
        {
            var layout = Of(field.FieldType, out reason);
            if (layout is null)
            {
                reason = $"field '{field.Name}' of '{clr.FullName}': {reason}";
                return null;
            }

            var fieldAlign = Math.Min(layout.Align, pack);
            offset = RoundUp(offset, fieldAlign);
            fields[field.Name] = new FieldLayout(offset, field.FieldType);
            offset += layout.Size;
            align = Math.Max(align, fieldAlign);
        }

        var size = Math.Max(RoundUp(offset, align), declared.Size);
        if (size == 0)
            size = 1; // an empty struct occupies a byte
        return new TypeLayout(size, align, fields);
    }

    private static int RoundUp(int value, int align) => (value + align - 1) / align * align;
}
