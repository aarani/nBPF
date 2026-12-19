using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace Nbpf.Compiler.IL;

/// <summary>
/// Turns metadata signatures and handles into <see cref="TypeSig"/>, <see cref="FieldRef"/>
/// and <see cref="MethodRef"/>, chasing references into other loaded assemblies. One per
/// assembly: the handles it is given belong to that assembly's metadata.
/// </summary>
internal sealed class SignatureProvider(LoadedAssembly assembly)
    : ISignatureTypeProvider<TypeSig, object?>, ICustomAttributeTypeProvider<TypeSig>
{
    private static readonly byte ValueTypeKind = (byte)SignatureTypeKind.ValueType;
    private static readonly byte ClassKind = (byte)SignatureTypeKind.Class;

    private MetadataReader Reader => assembly.Metadata;

    // ---- ISimpleTypeProvider

    public TypeSig GetPrimitiveType(PrimitiveTypeCode typeCode) => new PrimitiveSig(typeCode);

    public TypeSig GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) =>
        NamedFromDefinition(handle, rawTypeKind);

    public TypeSig GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) =>
        NamedFromReference(handle, rawTypeKind);

    // ---- IConstructedTypeProvider / ISZArrayTypeProvider

    public TypeSig GetArrayType(TypeSig elementType, ArrayShape shape) => new ArraySig(elementType, shape.Rank);

    public TypeSig GetByReferenceType(TypeSig elementType) => new ByRefSig(elementType);

    public TypeSig GetGenericInstantiation(TypeSig genericType, ImmutableArray<TypeSig> typeArguments) =>
        genericType is NamedSig named
            ? new GenericInstSig(named, typeArguments)
            : throw new BadImageFormatException($"Generic instantiation of non-class type {genericType}.");

    public TypeSig GetPointerType(TypeSig elementType) => new PointerSig(elementType);

    public TypeSig GetSZArrayType(TypeSig elementType) => new SzArraySig(elementType);

    // ---- ISignatureTypeProvider

    public TypeSig GetFunctionPointerType(MethodSignature<TypeSig> signature) => new FunctionPointerSig(Convert(signature));

    public TypeSig GetGenericMethodParameter(object? genericContext, int index) => new GenericParamSig(index, isMethod: true);

    public TypeSig GetGenericTypeParameter(object? genericContext, int index) => new GenericParamSig(index, isMethod: false);

    public TypeSig GetModifiedType(TypeSig modifier, TypeSig unmodifiedType, bool isRequired) =>
        new ModifiedSig(modifier, unmodifiedType, isRequired);

    public TypeSig GetPinnedType(TypeSig elementType) => new PinnedSig(elementType);

    public TypeSig GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
        reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

    // ---- ICustomAttributeTypeProvider

    public TypeSig GetSystemType() => new NamedSig("System.Runtime", "System.Type", false, null);

    public bool IsSystemType(TypeSig type) => type is NamedSig { FullName: "System.Type" };

    public TypeSig GetTypeFromSerializedName(string name) => new NamedSig(null, name, null, null);

    public PrimitiveTypeCode GetUnderlyingEnumType(TypeSig type)
    {
        // An enum from an assembly that isn't loaded (AttributeTargets, say) can't be
        // asked; int is what nearly all enums are.
        if (type is NamedSig { Definition: { } def })
        {
            var reader = def.Assembly.Metadata;
            foreach (var fieldHandle in reader.GetTypeDefinition(def.Handle).GetFields())
            {
                var field = reader.GetFieldDefinition(fieldHandle);
                if (reader.GetString(field.Name) == "value__"
                    && field.DecodeSignature(def.Assembly.Signatures, null) is PrimitiveSig p)
                    return p.Code;
            }
        }

        return PrimitiveTypeCode.Int32;
    }

    // ---- Handle resolution

    /// <summary>The type a TypeDef, TypeRef or TypeSpec handle names.</summary>
    internal TypeSig ResolveType(EntityHandle handle) => handle.Kind switch
    {
        HandleKind.TypeDefinition => NamedFromDefinition((TypeDefinitionHandle)handle, 0),
        HandleKind.TypeReference => NamedFromReference((TypeReferenceHandle)handle, 0),
        HandleKind.TypeSpecification => Reader.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(this, null),
        _ => throw new BadImageFormatException($"Token {Describe(handle)} is not a type."),
    };

    /// <summary>The field a FieldDef or MemberRef handle names.</summary>
    internal FieldRef ResolveField(EntityHandle handle)
    {
        switch (handle.Kind)
        {
            case HandleKind.FieldDefinition:
                var def = Reader.GetFieldDefinition((FieldDefinitionHandle)handle);
                return new FieldRef(
                    NamedFromDefinition(def.GetDeclaringType(), 0),
                    Reader.GetString(def.Name),
                    def.DecodeSignature(this, null),
                    new MemberDefinitionRef(assembly, handle));
            case HandleKind.MemberReference:
                var reference = Reader.GetMemberReference((MemberReferenceHandle)handle);
                var declaring = ResolveParent(reference.Parent);
                var name = Reader.GetString(reference.Name);
                var type = reference.DecodeFieldSignature(this, null);
                return new FieldRef(declaring, name, type, FindField(declaring, name));
            default:
                throw new BadImageFormatException($"Token {Describe(handle)} is not a field.");
        }
    }

    /// <summary>The method a MethodDef, MemberRef or MethodSpec handle names.</summary>
    internal MethodRef ResolveMethod(EntityHandle handle)
    {
        switch (handle.Kind)
        {
            case HandleKind.MethodDefinition:
                var def = Reader.GetMethodDefinition((MethodDefinitionHandle)handle);
                return new MethodRef(
                    NamedFromDefinition(def.GetDeclaringType(), 0),
                    Reader.GetString(def.Name),
                    Convert(def.DecodeSignature(this, null)),
                    [],
                    new MemberDefinitionRef(assembly, handle));
            case HandleKind.MemberReference:
                var reference = Reader.GetMemberReference((MemberReferenceHandle)handle);
                var declaring = ResolveParent(reference.Parent);
                var name = Reader.GetString(reference.Name);
                var signature = Convert(reference.DecodeMethodSignature(this, null));
                return new MethodRef(declaring, name, signature, [], FindMethod(declaring, name, signature));
            case HandleKind.MethodSpecification:
                var spec = Reader.GetMethodSpecification((MethodSpecificationHandle)handle);
                var inner = ResolveMethod(spec.Method);
                return new MethodRef(inner.DeclaringType, inner.Name, inner.Signature,
                    spec.DecodeSignature(this, null), inner.Definition);
            default:
                throw new BadImageFormatException($"Token {Describe(handle)} is not a method.");
        }
    }

    /// <summary>The signature of a <c>calli</c> operand.</summary>
    internal MethodSig ResolveStandaloneSignature(StandaloneSignatureHandle handle) =>
        Convert(Reader.GetStandaloneSignature(handle).DecodeMethodSignature(this, null));

    internal MethodSig Convert(MethodSignature<TypeSig> signature) =>
        new(signature.Header.IsInstance, signature.ReturnType, signature.ParameterTypes, signature.GenericParameterCount);

    // ---- Names and definitions

    private TypeSig ResolveParent(EntityHandle parent) => parent.Kind switch
    {
        HandleKind.TypeDefinition or HandleKind.TypeReference or HandleKind.TypeSpecification => ResolveType(parent),
        // A vararg call site, or a module-level member: the declaring type is not a class.
        HandleKind.MethodDefinition => NamedFromDefinition(
            Reader.GetMethodDefinition((MethodDefinitionHandle)parent).GetDeclaringType(), 0),
        _ => new NamedSig(null, "<module>", null, null),
    };

    private NamedSig NamedFromDefinition(TypeDefinitionHandle handle, byte rawTypeKind) =>
        new(assembly.Name,
            TypeNames.FullName(Reader, handle),
            KindToValueType(rawTypeKind) ?? IsValueType(assembly, handle),
            new TypeDefinitionRef(assembly, handle));

    private NamedSig NamedFromReference(TypeReferenceHandle handle, byte rawTypeKind)
    {
        var (scope, fullName) = TypeNames.FullName(Reader, handle);
        var definition = FindDefinition(scope ?? assembly.Name, fullName);
        bool? isValueType = KindToValueType(rawTypeKind)
            ?? (definition is { } d ? IsValueType(d.Assembly, d.Handle) : null);
        return new NamedSig(scope, fullName, isValueType, definition);
    }

    private static bool? KindToValueType(byte rawTypeKind) =>
        rawTypeKind == ValueTypeKind ? true : rawTypeKind == ClassKind ? false : null;

    private TypeDefinitionRef? FindDefinition(string assemblyName, string fullName)
    {
        var owner = assemblyName == assembly.Name ? assembly : assembly.Set.Find(assemblyName);
        return owner?.FindType(fullName) is { } handle ? new TypeDefinitionRef(owner, handle) : null;
    }

    private static bool IsValueType(LoadedAssembly owner, TypeDefinitionHandle handle)
    {
        var reader = owner.Metadata;
        var baseType = reader.GetTypeDefinition(handle).BaseType;
        if (baseType.IsNil)
            return false;

        var name = baseType.Kind switch
        {
            HandleKind.TypeReference => TypeNames.FullName(reader, (TypeReferenceHandle)baseType).FullName,
            HandleKind.TypeDefinition => TypeNames.FullName(reader, (TypeDefinitionHandle)baseType),
            _ => "",
        };
        return name is "System.ValueType" or "System.Enum";
    }

    private static MemberDefinitionRef? FindField(TypeSig declaring, string name)
    {
        if ((declaring as NamedSig ?? (declaring as GenericInstSig)?.Generic)?.Definition is not { } type)
            return null;

        var reader = type.Assembly.Metadata;
        foreach (var handle in reader.GetTypeDefinition(type.Handle).GetFields())
        {
            if (reader.GetString(reader.GetFieldDefinition(handle).Name) == name)
                return new MemberDefinitionRef(type.Assembly, handle);
        }

        return null;
    }

    private static MemberDefinitionRef? FindMethod(TypeSig declaring, string name, MethodSig signature)
    {
        if ((declaring as NamedSig ?? (declaring as GenericInstSig)?.Generic)?.Definition is not { } type)
            return null;

        // Types compare by display, not identity: the definition and the reference may
        // reach the same framework type through different facade assemblies.
        var reader = type.Assembly.Metadata;
        var wanted = signature.ToString();
        foreach (var handle in reader.GetTypeDefinition(type.Handle).GetMethods())
        {
            var def = reader.GetMethodDefinition(handle);
            if (reader.GetString(def.Name) != name)
                continue;

            var candidate = type.Assembly.Signatures.Convert(def.DecodeSignature(type.Assembly.Signatures, null));
            if (candidate.HasThis == signature.HasThis && candidate.ToString() == wanted)
                return new MemberDefinitionRef(type.Assembly, handle);
        }

        return null;
    }

    private static string Describe(EntityHandle handle) =>
        $"0x{System.Reflection.Metadata.Ecma335.MetadataTokens.GetToken(handle):X8}";
}
