using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text;

namespace Nbpf.Compiler.IL;

/// <summary>A custom attribute with its arguments decoded.</summary>
public sealed class ClrAttribute(
    TypeSig type,
    ImmutableArray<CustomAttributeTypedArgument<TypeSig>> fixedArguments,
    ImmutableArray<CustomAttributeNamedArgument<TypeSig>> namedArguments)
{
    /// <summary>The attribute class, e.g. <c>Nbpf.Kernel.MaxEntriesAttribute</c>.</summary>
    public TypeSig Type { get; } = type;

    /// <summary>Constructor arguments, in order. Values are primitives, strings, <see cref="TypeSig"/> for <c>typeof</c>, or nested arrays.</summary>
    public ImmutableArray<CustomAttributeTypedArgument<TypeSig>> FixedArguments { get; } = fixedArguments;

    /// <summary>Property and field assignments, as in <c>[BpfObject(License = "GPL")]</c>.</summary>
    public ImmutableArray<CustomAttributeNamedArgument<TypeSig>> NamedArguments { get; } = namedArguments;

    /// <summary>The attribute's full name, e.g. <c>Nbpf.Kernel.XdpAttribute</c>.</summary>
    public string TypeName => Type is NamedSig named ? named.DisplayName : Type.ToString();

    internal static ImmutableArray<ClrAttribute> Read(LoadedAssembly assembly, CustomAttributeHandleCollection handles)
    {
        var reader = assembly.Metadata;
        var result = ImmutableArray.CreateBuilder<ClrAttribute>();
        foreach (var handle in handles)
        {
            var attribute = reader.GetCustomAttribute(handle);
            var constructor = attribute.Constructor;
            var type = assembly.Signatures.ResolveType(constructor.Kind switch
            {
                HandleKind.MemberReference => reader.GetMemberReference((MemberReferenceHandle)constructor).Parent,
                HandleKind.MethodDefinition => reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType(),
                _ => throw new BadImageFormatException("custom attribute constructor is neither a method nor a member reference"),
            });
            var value = attribute.DecodeValue(assembly.Signatures);
            result.Add(new ClrAttribute(type, value.FixedArguments, value.NamedArguments));
        }

        return result.ToImmutable();
    }
}

/// <summary>A type definition, with its members and attributes read on demand.</summary>
public sealed class ClrType
{
    private IReadOnlyList<ClrField>? _fields;
    private IReadOnlyList<ClrMethod>? _methods;
    private ImmutableArray<ClrAttribute> _attributes;

    internal ClrType(LoadedAssembly assembly, TypeDefinitionHandle handle)
    {
        Assembly = assembly;
        Handle = handle;
        Definition = assembly.Metadata.GetTypeDefinition(handle);
        FullName = TypeNames.FullName(assembly.Metadata, handle);
    }

    public LoadedAssembly Assembly { get; }
    public TypeDefinitionHandle Handle { get; }
    internal TypeDefinition Definition { get; }

    /// <summary>Namespace, name and arity, nested types joined with <c>+</c>.</summary>
    public string FullName { get; }

    public TypeAttributes Attributes => Definition.Attributes;

    /// <summary>The base class, or null for interfaces and <c>&lt;Module&gt;</c>.</summary>
    public TypeSig? BaseType => Definition.BaseType.IsNil ? null : Assembly.Signatures.ResolveType(Definition.BaseType);

    // LazyInitializer, not ??=: a model shared by parallel readers must hand every one of them the same list, not each its own copy.
    public IReadOnlyList<ClrField> Fields => LazyInitializer.EnsureInitialized(ref _fields,
        () => Definition.GetFields().Select(h => new ClrField(this, h)).ToList());

    public IReadOnlyList<ClrMethod> Methods => LazyInitializer.EnsureInitialized(ref _methods,
        () => Definition.GetMethods().Select(h => new ClrMethod(this, h)).ToList());

    // InterlockedInitialize, not ??= on a nullable: a nullable struct is written in two steps, and a parallel reader could see it set but still empty.
    public ImmutableArray<ClrAttribute> CustomAttributes
    {
        get
        {
            if (_attributes.IsDefault)
                ImmutableInterlocked.InterlockedInitialize(ref _attributes, ClrAttribute.Read(Assembly, Definition.GetCustomAttributes()));
            return _attributes;
        }
    }

    public override string ToString() => FullName;
}

/// <summary>A field definition.</summary>
public sealed class ClrField
{
    private ImmutableArray<ClrAttribute> _attributes;

    internal ClrField(ClrType declaringType, FieldDefinitionHandle handle)
    {
        DeclaringType = declaringType;
        Handle = handle;
        var reader = declaringType.Assembly.Metadata;
        var def = reader.GetFieldDefinition(handle);
        Name = reader.GetString(def.Name);
        Attributes = def.Attributes;
        FieldType = def.DecodeSignature(declaringType.Assembly.Signatures, null);
    }

    public ClrType DeclaringType { get; }
    public FieldDefinitionHandle Handle { get; }
    public string Name { get; }
    public FieldAttributes Attributes { get; }
    public TypeSig FieldType { get; }

    public bool IsStatic => (Attributes & FieldAttributes.Static) != 0;

    /// <summary>True for <c>const</c> fields.</summary>
    public bool IsLiteral => (Attributes & FieldAttributes.Literal) != 0;

    /// <summary>True for <c>readonly</c> fields.</summary>
    public bool IsInitOnly => (Attributes & FieldAttributes.InitOnly) != 0;

    /// <summary>The value of a <c>const</c> field (a boxed primitive or a string), or null for any other field.</summary>
    public object? ConstantValue
    {
        get
        {
            var reader = DeclaringType.Assembly.Metadata;
            var handle = reader.GetFieldDefinition(Handle).GetDefaultValue();
            if (handle.IsNil)
                return null;
            var constant = reader.GetConstant(handle);
            var blob = reader.GetBlobReader(constant.Value);
            return blob.ReadConstant(constant.TypeCode);
        }
    }

    public ImmutableArray<ClrAttribute> CustomAttributes
    {
        get
        {
            if (_attributes.IsDefault)
                ImmutableInterlocked.InterlockedInitialize(ref _attributes, ClrAttribute.Read(
                    DeclaringType.Assembly,
                    DeclaringType.Assembly.Metadata.GetFieldDefinition(Handle).GetCustomAttributes()));
            return _attributes;
        }
    }

    public override string ToString() => $"{FieldType} {DeclaringType.FullName}::{Name}";
}

/// <summary>A method definition.</summary>
public sealed class ClrMethod
{
    private ImmutableArray<ClrAttribute> _attributes;
    private MethodBodyIL? _body;
    private bool _bodyRead;
    private object? _bodyLock;

    internal ClrMethod(ClrType declaringType, MethodDefinitionHandle handle)
    {
        DeclaringType = declaringType;
        Handle = handle;
        var assembly = declaringType.Assembly;
        var reader = assembly.Metadata;
        var def = reader.GetMethodDefinition(handle);
        Name = reader.GetString(def.Name);
        Attributes = def.Attributes;
        ImplAttributes = def.ImplAttributes;
        Signature = assembly.Signatures.Convert(def.DecodeSignature(assembly.Signatures, null));

        // Parameter rows are optional and may skip positions; sequence number 0 is the return value.
        var names = new string[Signature.Parameters.Length];
        for (var i = 0; i < names.Length; i++)
            names[i] = "A_" + (i + (Signature.HasThis ? 1 : 0));
        foreach (var parameterHandle in def.GetParameters())
        {
            var parameter = reader.GetParameter(parameterHandle);
            if (parameter.SequenceNumber is > 0 && parameter.SequenceNumber <= names.Length)
                names[parameter.SequenceNumber - 1] = reader.GetString(parameter.Name);
        }

        ParameterNames = names;
    }

    public ClrType DeclaringType { get; }
    public MethodDefinitionHandle Handle { get; }
    public string Name { get; }
    public MethodAttributes Attributes { get; }

    /// <summary>How the method is implemented, which is where <c>[MethodImpl]</c> is kept: <c>NoInlining</c> among them.</summary>
    public MethodImplAttributes ImplAttributes { get; }
    public MethodSig Signature { get; }

    /// <summary>Parameter names in order, excluding <c>this</c>; unnamed ones are <c>A_n</c>.</summary>
    public IReadOnlyList<string> ParameterNames { get; }

    public bool IsStatic => (Attributes & MethodAttributes.Static) != 0;

    public ImmutableArray<ClrAttribute> CustomAttributes
    {
        get
        {
            if (_attributes.IsDefault)
                ImmutableInterlocked.InterlockedInitialize(ref _attributes, ClrAttribute.Read(
                    DeclaringType.Assembly,
                    DeclaringType.Assembly.Metadata.GetMethodDefinition(Handle).GetCustomAttributes()));
            return _attributes;
        }
    }

    /// <summary>The attributes of the parameter at <paramref name="index"/> (0 is the first after <c>this</c>).</summary>
    public ImmutableArray<ClrAttribute> ParameterAttributes(int index)
    {
        var assembly = DeclaringType.Assembly;
        var reader = assembly.Metadata;
        foreach (var handle in reader.GetMethodDefinition(Handle).GetParameters())
        {
            var parameter = reader.GetParameter(handle);
            if (parameter.SequenceNumber == index + 1)
                return ClrAttribute.Read(assembly, parameter.GetCustomAttributes());
        }

        return [];
    }

    /// <summary>The decoded body, or null for abstract, extern and runtime-implemented methods.</summary>
    public MethodBodyIL? Body
    {
        get => LazyInitializer.EnsureInitialized(ref _body, ref _bodyRead, ref _bodyLock, ReadBody);
    }

    private MethodBodyIL? ReadBody()
    {
        var assembly = DeclaringType.Assembly;
        var reader = assembly.Metadata;
        var def = reader.GetMethodDefinition(Handle);
        if (def.RelativeVirtualAddress == 0)
            return null;

        try
        {
            var body = assembly.GetMethodBody(def.RelativeVirtualAddress);
            var locals = body.LocalSignature.IsNil
                ? ImmutableArray<TypeSig>.Empty
                : reader.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(assembly.Signatures, null);
            var regions = body.ExceptionRegions.Select(r => new ExceptionRegionInfo(
                r.Kind switch
                {
                    System.Reflection.Metadata.ExceptionRegionKind.Catch => ExceptionRegionKind.Catch,
                    System.Reflection.Metadata.ExceptionRegionKind.Filter => ExceptionRegionKind.Filter,
                    System.Reflection.Metadata.ExceptionRegionKind.Finally => ExceptionRegionKind.Finally,
                    _ => ExceptionRegionKind.Fault,
                },
                r.TryOffset, r.TryLength, r.HandlerOffset, r.HandlerLength,
                r.Kind == System.Reflection.Metadata.ExceptionRegionKind.Filter ? r.FilterOffset : -1,
                r.CatchType.IsNil ? null : assembly.Signatures.ResolveType(r.CatchType))).ToImmutableArray();

            return new MethodBodyIL(
                body.GetILBytes()?.Length ?? 0,
                body.MaxStack,
                body.LocalVariablesInitialized,
                locals,
                DelegateCaches.Remove(InstructionDecoder.Decode(assembly, body)),
                regions,
                ReadSequencePoints(assembly));
        }
        catch (BadImageFormatException e)
        {
            throw new BadImageFormatException($"{DeclaringType.FullName}::{Name}: {e.Message}", e);
        }
    }

    private ImmutableArray<SequencePointInfo> ReadSequencePoints(LoadedAssembly assembly)
    {
        if (assembly.Pdb is not { } pdb)
            return ImmutableArray<SequencePointInfo>.Empty;

        var documents = new Dictionary<DocumentHandle, string>();
        var points = ImmutableArray.CreateBuilder<SequencePointInfo>();
        foreach (var point in pdb.GetMethodDebugInformation(Handle.ToDebugInformationHandle()).GetSequencePoints())
        {
            if (!documents.TryGetValue(point.Document, out var name))
                documents[point.Document] = name = DocumentName(pdb, point.Document);
            points.Add(new SequencePointInfo(
                point.Offset, point.StartLine, point.StartColumn, point.EndLine, point.EndColumn, point.IsHidden, name));
        }

        return points.ToImmutable();
    }

    private static string DocumentName(MetadataReader pdb, DocumentHandle handle)
    {
        // A name is a separator character followed by compressed blob-heap offsets of its parts.
        var blob = pdb.GetBlobReader(pdb.GetDocument(handle).Name);
        var separator = (char)blob.ReadByte();
        var name = new StringBuilder();
        var first = true;
        while (blob.RemainingBytes > 0)
        {
            if (!first)
                name.Append(separator);
            first = false;
            var part = MetadataTokens.BlobHandle(blob.ReadCompressedInteger());
            if (!part.IsNil)
                name.Append(Encoding.UTF8.GetString(pdb.GetBlobBytes(part)));
        }

        return name.ToString();
    }

    public override string ToString() => $"{Signature.ReturnType} {DeclaringType.FullName}::{Name}({string.Join(", ", Signature.Parameters)})";
}
