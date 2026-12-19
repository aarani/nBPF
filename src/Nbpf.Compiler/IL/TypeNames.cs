using System.Reflection.Metadata;

namespace Nbpf.Compiler.IL;

internal static class TypeNames
{
    /// <summary>Namespace plus name, nested types joined to their enclosing type with <c>+</c>, matching <see cref="Type.FullName"/>.</summary>
    internal static string FullName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var def = reader.GetTypeDefinition(handle);
        var name = reader.GetString(def.Name);
        var declaring = def.GetDeclaringType();
        if (!declaring.IsNil)
            return FullName(reader, declaring) + "+" + name;

        var ns = reader.GetString(def.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    /// <summary>
    /// The full name of a type reference and the simple name of the assembly it is scoped to
    /// (null for a reference with no assembly scope, such as one into the same module).
    /// </summary>
    internal static (string? Assembly, string FullName) FullName(MetadataReader reader, TypeReferenceHandle handle)
    {
        var reference = reader.GetTypeReference(handle);
        var name = reader.GetString(reference.Name);
        switch (reference.ResolutionScope.Kind)
        {
            case HandleKind.TypeReference:
                var (assembly, enclosing) = FullName(reader, (TypeReferenceHandle)reference.ResolutionScope);
                return (assembly, enclosing + "+" + name);
            case HandleKind.AssemblyReference:
                var scope = reader.GetAssemblyReference((AssemblyReferenceHandle)reference.ResolutionScope);
                return (reader.GetString(scope.Name), Join(reader.GetString(reference.Namespace), name));
            default:
                return (null, Join(reader.GetString(reference.Namespace), name));
        }
    }

    private static string Join(string ns, string name) => ns.Length == 0 ? name : ns + "." + name;
}
