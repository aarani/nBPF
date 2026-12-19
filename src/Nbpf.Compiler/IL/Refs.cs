using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace Nbpf.Compiler.IL;

/// <summary>Where a member is defined, once a reference to it has been chased into a loaded assembly.</summary>
public readonly record struct MemberDefinitionRef(LoadedAssembly Assembly, EntityHandle Handle);

/// <summary>A field operand: <c>ldfld</c>, <c>stsfld</c>, <c>ldflda</c> and so on.</summary>
public sealed class FieldRef(TypeSig declaringType, string name, TypeSig fieldType, MemberDefinitionRef? definition)
{
    public TypeSig DeclaringType { get; } = declaringType;
    public string Name { get; } = name;
    public TypeSig FieldType { get; } = fieldType;

    /// <summary>The field definition, when the defining assembly was loaded.</summary>
    public MemberDefinitionRef? Definition { get; } = definition;

    public override string ToString() => $"{FieldType} {DeclaringType}::{Name}";
}

/// <summary>A method operand: <c>call</c>, <c>callvirt</c>, <c>newobj</c>, <c>ldftn</c> and so on.</summary>
public sealed class MethodRef(
    TypeSig declaringType,
    string name,
    MethodSig signature,
    ImmutableArray<TypeSig> genericArguments,
    MemberDefinitionRef? definition)
{
    public TypeSig DeclaringType { get; } = declaringType;
    public string Name { get; } = name;
    public MethodSig Signature { get; } = signature;

    /// <summary>The type arguments of a generic method instantiation, empty otherwise.</summary>
    public ImmutableArray<TypeSig> GenericArguments { get; } = genericArguments;

    /// <summary>The method definition, when the defining assembly was loaded.</summary>
    public MemberDefinitionRef? Definition { get; } = definition;

    public override string ToString()
    {
        var generics = GenericArguments.IsDefaultOrEmpty ? "" : $"<{string.Join(", ", GenericArguments)}>";
        var self = Signature.HasThis ? "instance " : "";
        return $"{self}{Signature.ReturnType} {DeclaringType}::{Name}{generics}({string.Join(", ", Signature.Parameters)})";
    }
}
