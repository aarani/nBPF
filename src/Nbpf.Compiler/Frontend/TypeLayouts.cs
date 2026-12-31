using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>Size and alignment of a type as it lies in memory, and where its fields are.</summary>
public sealed class TypeLayout(int size, int align, IReadOnlyDictionary<string, FieldLayout> fields, InlineArrayLayout? array = null)
{
    public int Size { get; } = size;
    public int Align { get; } = align;
    public IReadOnlyDictionary<string, FieldLayout> Fields { get; } = fields;

    /// <summary>For an <c>[InlineArray]</c> struct: what it holds. Its one declared field stands for every element.</summary>
    public InlineArrayLayout? Array { get; } = array;
}

public sealed record FieldLayout(int Offset, TypeSig Type);

public sealed record InlineArrayLayout(TypeSig Element, int Length);

/// <summary>
/// Computes the memory layout of the blittable types programs use: primitives, enums, kernel pointers and structs of those, honoring <c>StructLayout</c>
/// packing and explicit offsets, and <c>[InlineArray]</c> (which is what an array in a kernel structure is). Tests check the answers
/// against the runtime's own <c>Unsafe.SizeOf</c> and <c>Marshal.OffsetOf</c>.
/// </summary>
public static class TypeLayouts
{
    /// <summary>A kernel pointer in a structure (<c>KPtr&lt;T&gt;</c>) is the address it holds.</summary>
    private const string KernelPointer = "Nbpf.Kernel.KPtr`1";

    /// <summary>The kernel pointers a map value keeps (<c>Kptr&lt;T&gt;</c>, <c>PercpuKptr&lt;T&gt;</c>).</summary>
    private const string StoredPointer = "Nbpf.Kernel.Kptr`1", StoredPerCpuPointer = "Nbpf.Kernel.PercpuKptr`1";

    /// <summary>True for the kernel pointers a map value keeps.</summary>
    internal static bool IsStoredPointer(TypeSig type) => type is GenericInstSig { Generic.FullName: StoredPointer or StoredPerCpuPointer };

    /// <summary>A kernel structure embeds dozens of others, and each access to a field asks for its layout: they are computed once per definition and set of arguments.</summary>
    private static readonly ConditionalWeakTable<LoadedAssembly, ConcurrentDictionary<(TypeDefinitionHandle, string), (TypeLayout?, string?)>> Cache = new();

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
            case GenericInstSig { Generic.FullName: KernelPointer or StoredPointer or StoredPerCpuPointer }:
                return new TypeLayout(8, 8, EmptyFields);
            case GenericInstSig { Generic.FullName: "Nbpf.Kernel.BpfListHead`1" or "Nbpf.Kernel.BpfRbRoot`1" }:
                return new TypeLayout(16, 8, EmptyFields);
            // A socket is the pointer to it, in a struct as in a register.
            case NamedSig { FullName: "Nbpf.Kernel.BpfSocket" or "Nbpf.Kernel.BpfTcpSocket" }:
                return new TypeLayout(8, 8, EmptyFields);
            case NamedSig { Definition: { } definition, IsValueType: true }:
                return Cached(definition, [], out reason);
            case GenericInstSig { Generic: { Definition: { } definition, IsValueType: true } } generic when InlineArrayLength(definition) is not null:
                return Cached(definition, generic.Arguments, out reason);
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

    /// <summary>How many elements the <c>[InlineArray]</c> on a struct says it has, or null when it has no such attribute.</summary>
    private static int? InlineArrayLength(TypeDefinitionRef definition) =>
        definition.Assembly.GetType(definition.Handle).CustomAttributes
            .FirstOrDefault(a => a.TypeName == "System.Runtime.CompilerServices.InlineArrayAttribute") is { FixedArguments: [{ Value: int length }] }
            ? length
            : null;

    private static readonly IReadOnlyDictionary<string, FieldLayout> EmptyFields = new Dictionary<string, FieldLayout>();

    private static int PrimitiveSize(PrimitiveTypeCode code) => code switch
    {
        PrimitiveTypeCode.Boolean or PrimitiveTypeCode.Byte or PrimitiveTypeCode.SByte => 1,
        PrimitiveTypeCode.Char or PrimitiveTypeCode.Int16 or PrimitiveTypeCode.UInt16 => 2,
        PrimitiveTypeCode.Int32 or PrimitiveTypeCode.UInt32 => 4,
        PrimitiveTypeCode.Int64 or PrimitiveTypeCode.UInt64 or PrimitiveTypeCode.IntPtr or PrimitiveTypeCode.UIntPtr => 8,
        _ => 0,
    };

    private static TypeLayout? Cached(TypeDefinitionRef definition, ImmutableArray<TypeSig> arguments, out string? reason)
    {
        var cache = Cache.GetOrCreateValue(definition.Assembly);
        var key = (definition.Handle, string.Join(",", arguments.Select(Identity)));
        if (!cache.TryGetValue(key, out var known))
        {
            var computed = OfDefinition(definition, arguments, out var why);
            known = cache[key] = (computed, why);
        }

        reason = known.Item2;
        return known.Item1;
    }

    /// <summary>A name for a type that tells two of one simple name apart (their assemblies and arguments).</summary>
    private static string Identity(TypeSig type) => type switch
    {
        NamedSig named => $"{named.Definition?.Assembly.Name ?? named.Assembly}:{named.FullName}",
        GenericInstSig generic => $"{Identity(generic.Generic)}<{string.Join(",", generic.Arguments.Select(Identity))}>",
        ModifiedSig m => Identity(m.Unmodified),
        _ => type.ToString(),
    };

    private static TypeLayout? OfDefinition(TypeDefinitionRef definition, ImmutableArray<TypeSig> arguments, out string? reason)
    {
        reason = null;
        var clr = definition.Assembly.GetType(definition.Handle);

        if (EnumUnderlying(new NamedSig(null, clr.FullName, true, definition)) is { } underlying)
            return Of(underlying, out reason);

        var reader = definition.Assembly.Metadata;
        var declared = reader.GetTypeDefinition(clr.Handle).GetLayout();
        // StructLayout(Pack = 0) leaves packing to the default, which for blittable data is natural alignment.
        var pack = declared.PackingSize is 0 ? int.MaxValue : declared.PackingSize;
        var instance = clr.Fields.Where(f => !f.IsStatic).ToList();

        if (InlineArrayLength(definition) is { } length)
        {
            if (instance is not [var one] || Substitute(one.FieldType, arguments) is not { } element || Of(element, out reason) is not { } each)
            {
                reason ??= $"'{clr.FullName}' is not an inline array the compiler can use";
                return null;
            }

            return new TypeLayout(checked(each.Size * length), each.Align, EmptyFields, new InlineArrayLayout(element, length));
        }

        // The runtime may put an auto-layout struct's fields in another order than they are written, so the host and the program would not agree where each one is.
        // A struct C# writes for itself (what a local function captures) is auto too, and only the program that made it ever sees it.
        if ((clr.Attributes & TypeAttributes.LayoutMask) == TypeAttributes.AutoLayout
            && !clr.CustomAttributes.Any(a => a.TypeName == "System.Runtime.CompilerServices.CompilerGeneratedAttribute"))
        {
            reason = $"'{clr.FullName}' is LayoutKind.Auto, so the runtime chooses where its fields are: remove that [StructLayout], or make it LayoutKind.Sequential";
            return null;
        }

        var isExplicit = (clr.Attributes & TypeAttributes.LayoutMask) == TypeAttributes.ExplicitLayout;
        var offset = 0;
        var end = 0;
        var align = 1;
        var fields = new Dictionary<string, FieldLayout>();
        foreach (var field in instance)
        {
            var type = Substitute(field.FieldType, arguments);
            var layout = type is null ? null : Of(type, out reason);
            if (layout is null)
            {
                reason = $"field '{field.Name}' of '{clr.FullName}': {reason ?? "its type is a generic parameter"}";
                return null;
            }

            var fieldAlign = Math.Min(layout.Align, pack);
            offset = isExplicit ? reader.GetFieldDefinition(field.Handle).GetOffset() : RoundUp(offset, fieldAlign);
            fields[field.Name] = new FieldLayout(offset, type!);
            offset += layout.Size;
            end = Math.Max(end, offset);
            align = Math.Max(align, fieldAlign);
        }

        var size = Math.Max(RoundUp(end, align), declared.Size);
        if (size == 0)
            size = 1; // an empty struct occupies a byte
        return new TypeLayout(size, align, fields);
    }

    /// <summary>The type a field has in an instantiation of the generic struct that declares it, or null when it is a parameter nothing was given for.</summary>
    private static TypeSig? Substitute(TypeSig type, ImmutableArray<TypeSig> arguments) => type switch
    {
        GenericParamSig { IsMethod: false } parameter => parameter.Index < arguments.Length ? arguments[parameter.Index] : null,
        _ => type,
    };

    private static int RoundUp(int value, int align) => (value + align - 1) / align * align;
}
