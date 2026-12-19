using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace Nbpf.Compiler.IL;

/// <summary>
/// A decoded type signature. Names are symbolic: a type from another assembly keeps the
/// assembly it was referenced through, and <see cref="NamedSig.Definition"/> says where it
/// is defined when that assembly was loadable.
/// </summary>
public abstract class TypeSig
{
    /// <summary>C#-flavored display: <c>ulong&amp;</c>, <c>Nbpf.Kernel.ArrayMap&lt;uint, ulong&gt;</c>.</summary>
    public abstract override string ToString();
}

/// <summary>Helpers over signatures.</summary>
public static class TypeSigExtensions
{
    /// <summary>True for <c>void</c>, including <c>void modreq(...)</c> as on <c>init</c> setters.</summary>
    public static bool IsVoid(this TypeSig type) => type switch
    {
        ModifiedSig m => m.Unmodified.IsVoid(),
        PrimitiveSig { Code: System.Reflection.Metadata.PrimitiveTypeCode.Void } => true,
        _ => false,
    };
}

/// <summary>A primitive such as <c>int</c>, <c>ulong</c>, <c>void</c>, <c>string</c> or <c>object</c>.</summary>
public sealed class PrimitiveSig(PrimitiveTypeCode code) : TypeSig
{
    public PrimitiveTypeCode Code { get; } = code;

    public override string ToString() => Code switch
    {
        PrimitiveTypeCode.Boolean => "bool",
        PrimitiveTypeCode.Byte => "byte",
        PrimitiveTypeCode.SByte => "sbyte",
        PrimitiveTypeCode.Char => "char",
        PrimitiveTypeCode.Int16 => "short",
        PrimitiveTypeCode.UInt16 => "ushort",
        PrimitiveTypeCode.Int32 => "int",
        PrimitiveTypeCode.UInt32 => "uint",
        PrimitiveTypeCode.Int64 => "long",
        PrimitiveTypeCode.UInt64 => "ulong",
        PrimitiveTypeCode.IntPtr => "nint",
        PrimitiveTypeCode.UIntPtr => "nuint",
        PrimitiveTypeCode.Single => "float",
        PrimitiveTypeCode.Double => "double",
        PrimitiveTypeCode.String => "string",
        PrimitiveTypeCode.Object => "object",
        PrimitiveTypeCode.Void => "void",
        PrimitiveTypeCode.TypedReference => "typedref",
        _ => Code.ToString(),
    };

    public override bool Equals(object? obj) => obj is PrimitiveSig other && other.Code == Code;

    public override int GetHashCode() => (int)Code;
}

/// <summary>Where a type is defined, once a reference to it has been chased into a loaded assembly.</summary>
public readonly record struct TypeDefinitionRef(LoadedAssembly Assembly, TypeDefinitionHandle Handle);

/// <summary>A class, struct, enum or interface, by assembly and full name (nested types joined with <c>+</c>).</summary>
public sealed class NamedSig(string? assembly, string fullName, bool? isValueType, TypeDefinitionRef? definition) : TypeSig
{
    /// <summary>The assembly the type was referenced through (not necessarily where it ends up defined).</summary>
    public string? Assembly { get; } = assembly;

    /// <summary>Namespace, name and generic arity, e.g. <c>Nbpf.Kernel.ArrayMap`2</c>.</summary>
    public string FullName { get; } = fullName;

    /// <summary>Null when it could not be determined: a reference into an assembly that wasn't loaded.</summary>
    public bool? IsValueType { get; } = isValueType;

    /// <summary>The definition, when the defining assembly was loaded.</summary>
    public TypeDefinitionRef? Definition { get; } = definition;

    /// <summary><see cref="FullName"/> without the generic arity suffixes.</summary>
    public string DisplayName => StripArity(FullName);

    public override string ToString() => DisplayName;

    internal static string StripArity(string name)
    {
        var tick = name.IndexOf('`');
        if (tick < 0)
            return name;

        // Nested generic types carry an arity per level: Outer`1+Inner`2.
        var parts = name.Split('+');
        for (var i = 0; i < parts.Length; i++)
        {
            var t = parts[i].IndexOf('`');
            if (t >= 0)
                parts[i] = parts[i][..t];
        }

        return string.Join('+', parts);
    }

    public override bool Equals(object? obj) =>
        obj is NamedSig other && other.FullName == FullName && other.Assembly == Assembly;

    public override int GetHashCode() => HashCode.Combine(Assembly, FullName);
}

/// <summary>A generic type applied to arguments.</summary>
public sealed class GenericInstSig(NamedSig generic, ImmutableArray<TypeSig> arguments) : TypeSig
{
    public NamedSig Generic { get; } = generic;
    public ImmutableArray<TypeSig> Arguments { get; } = arguments;

    public override string ToString() => $"{Generic}<{string.Join(", ", Arguments)}>";

    public override bool Equals(object? obj) =>
        obj is GenericInstSig other && other.Generic.Equals(Generic) && other.Arguments.SequenceEqual(Arguments);

    public override int GetHashCode() => HashCode.Combine(Generic, Arguments.Length);
}

/// <summary>A managed reference (<c>ref T</c>, <c>in T</c>, <c>out T</c>).</summary>
public sealed class ByRefSig(TypeSig element) : TypeSig
{
    public TypeSig Element { get; } = element;
    public override string ToString() => Element + "&";
    public override bool Equals(object? obj) => obj is ByRefSig other && other.Element.Equals(Element);
    public override int GetHashCode() => HashCode.Combine(1, Element);
}

/// <summary>An unmanaged pointer.</summary>
public sealed class PointerSig(TypeSig element) : TypeSig
{
    public TypeSig Element { get; } = element;
    public override string ToString() => Element + "*";
    public override bool Equals(object? obj) => obj is PointerSig other && other.Element.Equals(Element);
    public override int GetHashCode() => HashCode.Combine(2, Element);
}

/// <summary>A single-dimension, zero-based array.</summary>
public sealed class SzArraySig(TypeSig element) : TypeSig
{
    public TypeSig Element { get; } = element;
    public override string ToString() => Element + "[]";
    public override bool Equals(object? obj) => obj is SzArraySig other && other.Element.Equals(Element);
    public override int GetHashCode() => HashCode.Combine(3, Element);
}

/// <summary>A multi-dimensional array.</summary>
public sealed class ArraySig(TypeSig element, int rank) : TypeSig
{
    public TypeSig Element { get; } = element;
    public int Rank { get; } = rank;
    public override string ToString() => Element + "[" + new string(',', Rank - 1) + "]";
    public override bool Equals(object? obj) => obj is ArraySig other && other.Rank == Rank && other.Element.Equals(Element);
    public override int GetHashCode() => HashCode.Combine(4, Element, Rank);
}

/// <summary>A generic parameter of the enclosing type (<c>!0</c>) or method (<c>!!0</c>).</summary>
public sealed class GenericParamSig(int index, bool isMethod) : TypeSig
{
    public int Index { get; } = index;
    public bool IsMethod { get; } = isMethod;
    public override string ToString() => (IsMethod ? "!!" : "!") + Index;
    public override bool Equals(object? obj) => obj is GenericParamSig other && other.Index == Index && other.IsMethod == IsMethod;
    public override int GetHashCode() => HashCode.Combine(5, Index, IsMethod);
}

/// <summary>A function pointer (<c>delegate*</c>).</summary>
public sealed class FunctionPointerSig(MethodSig signature) : TypeSig
{
    public MethodSig Signature { get; } = signature;
    public override string ToString() => $"delegate*<{string.Join(", ", Signature.Parameters.Select(p => p.ToString()).Append(Signature.ReturnType.ToString()))}>";
    public override bool Equals(object? obj) => obj is FunctionPointerSig other && other.Signature.Equals(Signature);
    public override int GetHashCode() => HashCode.Combine(6, Signature);
}

/// <summary>A <c>modreq</c> or <c>modopt</c> wrapping another type, as in <c>in</c> parameters (<c>modreq(InAttribute)</c>).</summary>
public sealed class ModifiedSig(TypeSig modifier, TypeSig unmodified, bool isRequired) : TypeSig
{
    public TypeSig Modifier { get; } = modifier;
    public TypeSig Unmodified { get; } = unmodified;
    public bool IsRequired { get; } = isRequired;
    public override string ToString() => $"{Unmodified} {(IsRequired ? "modreq" : "modopt")}({Modifier})";
    public override bool Equals(object? obj) =>
        obj is ModifiedSig other && other.IsRequired == IsRequired && other.Modifier.Equals(Modifier) && other.Unmodified.Equals(Unmodified);
    public override int GetHashCode() => HashCode.Combine(7, Modifier, Unmodified);
}

/// <summary>A pinned local (<c>fixed</c>).</summary>
public sealed class PinnedSig(TypeSig element) : TypeSig
{
    public TypeSig Element { get; } = element;
    public override string ToString() => Element + " pinned";
    public override bool Equals(object? obj) => obj is PinnedSig other && other.Element.Equals(Element);
    public override int GetHashCode() => HashCode.Combine(8, Element);
}

/// <summary>A method's shape: <c>this</c> or not, return type, parameter types, generic arity.</summary>
public sealed class MethodSig(bool hasThis, TypeSig returnType, ImmutableArray<TypeSig> parameters, int genericParameterCount)
{
    public bool HasThis { get; } = hasThis;
    public TypeSig ReturnType { get; } = returnType;
    public ImmutableArray<TypeSig> Parameters { get; } = parameters;
    public int GenericParameterCount { get; } = genericParameterCount;

    public override string ToString() => $"{ReturnType}({string.Join(", ", Parameters)})";

    public override bool Equals(object? obj) =>
        obj is MethodSig other && other.HasThis == HasThis && other.ReturnType.Equals(ReturnType)
        && other.GenericParameterCount == GenericParameterCount && other.Parameters.SequenceEqual(Parameters);

    public override int GetHashCode() => HashCode.Combine(HasThis, ReturnType, Parameters.Length);
}
