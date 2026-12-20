using System.Reflection.Metadata;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>What <c>[KernelField]</c> says about a kernel field accessor.</summary>
internal sealed record KernelFieldInfo(
    string Struct, string Member, int Offset, KernelFieldKind Kind = KernelFieldKind.Scalar, string? Other = null, int Length = 0,
    int ElementSize = 0, KernelFieldKind ElementKind = KernelFieldKind.Scalar);

/// <summary>A scalar read, a pointer read (the result is a KPtr to <c>Other</c>), or the address of an embedded structure (nothing is read).</summary>
internal enum KernelFieldKind { Scalar, Pointer, Address, Enum, Array, Bits }

/// <summary>A read of one kernel field, as the IR carries it: the field, and the width and sign of what is read.</summary>
internal sealed record KernelFieldRead(KernelFieldInfo Field, int Size, bool Signed);

/// <summary>
/// Finds the <c>[KernelField]</c> of an accessor a program calls. On a plain method it is on the method. On a
/// C# 14 extension property (<c>task.Pid</c>) the compiler puts it on the property inside the extension
/// block's group type, while the call site names the implementation method (<c>get_Pid</c>, with the receiver as
/// its first parameter) in the outer class. They are paired by property name and receiver type: the group's
/// marker type has one method, <c>&lt;Extension&gt;$(receiver)</c>.
/// </summary>
internal static class KernelFields
{
    private const string AttributeName = "Nbpf.Kernel.KernelFieldAttribute", AddressAttributeName = "Nbpf.Kernel.KernelFieldAddressAttribute", ArrayAttributeName = "Nbpf.Kernel.KernelFieldArrayAttribute", BitsAttributeName = "Nbpf.Kernel.KernelFieldBitsAttribute";

    private const string ExistsAttributeName = "Nbpf.Kernel.KernelFieldExistsAttribute";

    /// <summary>The member a <c>[KernelFieldExists]</c> method asks about, or null for any other method.</summary>
    internal static KernelFieldInfo? FindExists(MethodRef method)
    {
        if (method.Definition is not { } def || def.Handle.Kind != HandleKind.MethodDefinition)
            return null;
        var callee = def.Assembly.GetMethod((MethodDefinitionHandle)def.Handle);
        return callee is null ? null : FindExists(callee);
    }

    /// <summary>The same, from the method definition itself.</summary>
    internal static KernelFieldInfo? FindExists(ClrMethod callee)
    {
        var attribute = callee.CustomAttributes.FirstOrDefault(a => a.TypeName == ExistsAttributeName);
        return attribute is null
            ? null
            : new KernelFieldInfo((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!, (int)attribute.FixedArguments[2].Value!);
    }

    internal static KernelFieldInfo? Find(MethodRef method)
    {
        if (method.Definition is not { } def || def.Handle.Kind != HandleKind.MethodDefinition)
            return null;
        var callee = def.Assembly.GetMethod((MethodDefinitionHandle)def.Handle);
        return callee is null ? null : Find(callee);
    }

    /// <summary>The same, from the method definition itself.</summary>
    internal static KernelFieldInfo? Find(ClrMethod callee)
    {
        if (From(callee.CustomAttributes) is { } direct)
            return direct;
        if (!callee.IsStatic || callee.Signature.Parameters.Length < 1)
            return null;
        var isGetter = callee.Name.StartsWith("get_", StringComparison.Ordinal) && callee.Signature.Parameters.Length == 1;

        var assembly = callee.DeclaringType.Assembly;
        var reader = assembly.Metadata;
        var receiver = callee.Signature.Parameters[0].ToString();
        var propertyName = isGetter ? callee.Name["get_".Length..] : callee.Name;
        foreach (var groupHandle in callee.DeclaringType.Definition.GetNestedTypes())
        {
            var group = reader.GetTypeDefinition(groupHandle);
            if (ReceiverOf(assembly, group) != receiver)
                continue;
            if (!isGetter)
            {
                // An extension method (task.Comm(i)): the attribute is on the method of the same name in the group.
                foreach (var methodHandle in group.GetMethods())
                {
                    var method = reader.GetMethodDefinition(methodHandle);
                    if (reader.GetString(method.Name) == callee.Name
                        && From(ClrAttribute.Read(assembly, method.GetCustomAttributes())) is { } found)
                        return found;
                }

                continue;
            }

            foreach (var propertyHandle in group.GetProperties())
            {
                var property = reader.GetPropertyDefinition(propertyHandle);
                if (reader.GetString(property.Name) == propertyName
                    && From(ClrAttribute.Read(assembly, property.GetCustomAttributes())) is { } info)
                    return info;
            }
        }

        return null;
    }

    /// <summary>The receiver type of an extension group: the one parameter of the marker type's method.</summary>
    private static string? ReceiverOf(LoadedAssembly assembly, TypeDefinition group)
    {
        var reader = assembly.Metadata;
        foreach (var markerHandle in group.GetNestedTypes())
        {
            foreach (var methodHandle in reader.GetTypeDefinition(markerHandle).GetMethods())
            {
                var signature = assembly.Signatures.Convert(reader.GetMethodDefinition(methodHandle).DecodeSignature(assembly.Signatures, null));
                if (signature.Parameters.Length == 1)
                    return signature.Parameters[0].ToString();
            }
        }

        return null;
    }

    private static KernelFieldInfo? From(IEnumerable<ClrAttribute> attributes)
    {
        foreach (var attribute in attributes)
        {
            if (attribute.TypeName == AttributeName && attribute.FixedArguments.Length == 3)
            {
                var pointee = attribute.NamedArguments.FirstOrDefault(n => n.Name == "Pointee").Value as string;
                var enumeration = attribute.NamedArguments.FirstOrDefault(n => n.Name == "Enum").Value as string;
                return new KernelFieldInfo((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!, (int)attribute.FixedArguments[2].Value!,
                    pointee is not null ? KernelFieldKind.Pointer : enumeration is not null ? KernelFieldKind.Enum : KernelFieldKind.Scalar, pointee ?? enumeration);
            }

            if (attribute.TypeName == BitsAttributeName && attribute.FixedArguments.Length == 4)
            {
                // Offset is in bits for this kind, and Length is the width.
                return new KernelFieldInfo((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!, (int)attribute.FixedArguments[2].Value!,
                    KernelFieldKind.Bits, null, (int)attribute.FixedArguments[3].Value!);
            }

            if (attribute.TypeName == ArrayAttributeName && attribute.FixedArguments.Length == 4)
            {
                string? Named(string name) => attribute.NamedArguments.FirstOrDefault(n => n.Name == name).Value as string;
                var elementStruct = Named("ElementStruct");
                var elementPointee = Named("ElementPointee");
                var elementEnum = Named("ElementEnum");
                var elementSize = attribute.NamedArguments.FirstOrDefault(n => n.Name == "ElementSize").Value is int size ? size : 0;
                var (kind, other) = elementStruct is not null ? (KernelFieldKind.Address, elementStruct)
                    : elementPointee is not null ? (KernelFieldKind.Pointer, elementPointee)
                    : elementEnum is not null ? (KernelFieldKind.Enum, elementEnum)
                    : (KernelFieldKind.Scalar, null);
                return new KernelFieldInfo((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!, (int)attribute.FixedArguments[2].Value!,
                    KernelFieldKind.Array, other, (int)attribute.FixedArguments[3].Value!, elementSize, kind);
            }

            if (attribute.TypeName == AddressAttributeName && attribute.FixedArguments.Length == 4)
            {
                return new KernelFieldInfo((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!, (int)attribute.FixedArguments[2].Value!,
                    KernelFieldKind.Address, (string)attribute.FixedArguments[3].Value!);
            }
        }

        return null;
    }
}
