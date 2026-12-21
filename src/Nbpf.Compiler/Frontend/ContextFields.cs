using System.Reflection.Metadata;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>Where a field of a program's context is, from the <c>[ContextField]</c> on its property (written by eng/gen-helpers.cs from the UAPI header).</summary>
internal sealed record ContextFieldInfo(int Offset, int Size);

/// <summary>Finds the <c>[ContextField]</c> of the getter a program calls on a context (<c>ctx.Len</c>), or null for any other call.</summary>
internal static class ContextFields
{
    private const string AttributeName = "Nbpf.Kernel.ContextFieldAttribute";

    internal static ContextFieldInfo? Find(MethodRef method)
    {
        if (KernelSurface.OwnerOf(method) is not { FullName: "Nbpf.Kernel.SkBuffContext" or "Nbpf.Kernel.BpfSocket" or "Nbpf.Kernel.BpfTcpSocket" }
            || !method.Name.StartsWith("get_", StringComparison.Ordinal)
            || method.Definition is not { } def || def.Handle.Kind != HandleKind.MethodDefinition)
            return null;

        var callee = def.Assembly.GetMethod((MethodDefinitionHandle)def.Handle);
        return callee is null ? null : Find(callee);
    }

    /// <summary>The same, from the method definition itself.</summary>
    internal static ContextFieldInfo? Find(ClrMethod callee)
    {
        if (callee.DeclaringType.FullName is not ("Nbpf.Kernel.SkBuffContext" or "Nbpf.Kernel.BpfSocket" or "Nbpf.Kernel.BpfTcpSocket") || !callee.Name.StartsWith("get_", StringComparison.Ordinal))
            return null;

        var assembly = callee.DeclaringType.Assembly;
        var reader = assembly.Metadata;
        var propertyName = callee.Name["get_".Length..];
        foreach (var propertyHandle in callee.DeclaringType.Definition.GetProperties())
        {
            var property = reader.GetPropertyDefinition(propertyHandle);
            if (reader.GetString(property.Name) != propertyName)
                continue;
            foreach (var attribute in ClrAttribute.Read(assembly, property.GetCustomAttributes()))
                if (attribute.TypeName == AttributeName)
                    return new ContextFieldInfo((int)attribute.FixedArguments[0].Value!, (int)attribute.FixedArguments[1].Value!);
        }

        return null;
    }
}
