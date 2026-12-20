using System.Reflection.Metadata;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>What <c>[KernelField]</c> says about a kernel field accessor.</summary>
internal sealed record KernelFieldInfo(string Struct, string Member, int Offset);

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
    private const string AttributeName = "Nbpf.Kernel.KernelFieldAttribute";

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
        if (!callee.IsStatic || !callee.Name.StartsWith("get_", StringComparison.Ordinal) || callee.Signature.Parameters.Length != 1)
            return null;

        var assembly = callee.DeclaringType.Assembly;
        var reader = assembly.Metadata;
        var receiver = callee.Signature.Parameters[0].ToString();
        var propertyName = callee.Name["get_".Length..];
        foreach (var groupHandle in callee.DeclaringType.Definition.GetNestedTypes())
        {
            var group = reader.GetTypeDefinition(groupHandle);
            if (ReceiverOf(assembly, group) != receiver)
                continue;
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
                return new KernelFieldInfo((string)attribute.FixedArguments[0].Value!, (string)attribute.FixedArguments[1].Value!, (int)attribute.FixedArguments[2].Value!);
        }

        return null;
    }
}
