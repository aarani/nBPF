using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Nbpf.SourceGen;

/// <summary>A struct of the host that has the name and fields of one of the object's and not its layout: what to say, and where the host declares it (no path in a reference).</summary>
internal sealed record Refusal(StructShape Struct, string Host, string Difference, string? Path, TextSpan Span);

/// <summary>
/// All that the skeletons take from the host's compilation: for each struct of the objects that the host has a type for, that type's name, and for each one it has only
/// a mislaid type for, why. The compilation changes with every keystroke; this changes only when one of those answers does.
/// </summary>
internal sealed record HostStructs(EquatableArray<(StructShape Struct, string Type)> Found, EquatableArray<Refusal> Refused)
{
    internal static readonly HostStructs None = new(default, default);

    /// <summary>The structs a skeleton of this object can ask about: those its maps' keys, values and events are, and the structs inside them.</summary>
    internal static IEnumerable<StructShape> Of(ObjectDescription description)
    {
        var seen = new HashSet<StructShape>();
        var next = new Stack<TypeShape?>(description.Maps.SelectMany(m => new[] { m.Key, m.Value, m.Event }).Reverse());
        while (next.Count > 0)
        {
            if (next.Pop() is not StructShape { Name.Length: > 0 } structure || !seen.Add(structure))
                continue;
            yield return structure;
            for (var i = structure.Members.Count - 1; i >= 0; i--)
                next.Push(structure.Members[i].Type);
        }
    }

    /// <summary>The types found for this object's structs.</summary>
    internal EquatableArray<(StructShape Struct, string Type)> FoundFor(ObjectDescription description)
    {
        var own = new HashSet<StructShape>(Of(description));
        return Found.Where(found => own.Contains(found.Struct)).ToEquatableArray();
    }

    // Not searched for the host's own types: the framework, and Nbpf's own assemblies (Nbpf.Kernel.Types alone has eleven thousand structures).
    private static bool Skipped(string name) =>
        name == "System" || name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("Microsoft.", StringComparison.Ordinal) || name is "mscorlib" or "netstandard"
        || name.StartsWith("Nbpf.Kernel.Types", StringComparison.Ordinal) || name is "Nbpf.Core" or "Nbpf.Btf" or "Nbpf.Elf";

    /// <summary>
    /// For each of the structs, a public struct of the compilation or of what it references that is the object's: the same name, a field (public or not) for each member
    /// the object names, and the same layout. One with the name and fields but another layout is refused, unless a later one is right: reading the object's bytes
    /// as it would give wrong data.
    /// </summary>
    internal static HostStructs Find(Compilation compilation, EquatableArray<StructShape> structs, CancellationToken token)
    {
        if (structs.Count == 0)
            return None;

        var names = new HashSet<string>(structs.Select(s => s.Name), StringComparer.Ordinal);
        var assemblies = new[] { compilation.Assembly }.Concat(compilation.SourceModule.ReferencedAssemblySymbols.Where(a => !Skipped(a.Name)));
        var candidates = assemblies.SelectMany(a => Search(a.GlobalNamespace, names, token)).ToLookup(type => type.Name, StringComparer.Ordinal);
        var layouts = new HostLayouts(compilation);

        var found = new List<(StructShape, string)>();
        var refusals = new List<Refusal>();
        foreach (var shape in structs)
        {
            token.ThrowIfCancellationRequested();
            var (type, refusal) = Find(compilation, shape, candidates[shape.Name], layouts);
            if (type is not null)
                found.Add((shape, type));
            else if (refusal is not null)
                refusals.Add(refusal);
        }

        return new HostStructs(found.ToEquatableArray(), refusals.ToEquatableArray());
    }

    private static (string? Type, Refusal? Refusal) Find(Compilation compilation, StructShape shape, IEnumerable<INamedTypeSymbol> candidates, HostLayouts layouts)
    {
        Refusal? refused = null;
        foreach (var type in candidates.Where(type => Matches(type, shape) && Nameable(compilation, type)))
        {
            if (layouts.Difference(type, shape) is not { } difference)
                return (type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), null);
            if (refused is not null)
                continue;
            // Only a place in this compilation can be pointed at.
            var location = type.Locations.FirstOrDefault(l => l.SourceTree is { } tree && compilation.ContainsSyntaxTree(tree));
            refused = new Refusal(shape, type.ToDisplayString(), difference, location?.SourceTree?.FilePath, location?.SourceSpan ?? default);
        }

        if (FindKernelLayout(compilation, shape, layouts) is { } kernel)
            return (kernel, null);
        return (null, refused);
    }

    /// <summary>
    /// The kernel's own layout of a structure (<c>Nbpf.Kernel.Structs.Iphdr</c>), when it is the object's: looked up by name, since their assemblies are too large
    /// to search. Its size is the object's, and every member of the object's is a public field of it, the private field behind one of its properties
    /// (<c>_TotLen</c>, a big-endian field) or bytes of its bit-fields. Its fields lie where the object's members do; when not, the class writes the object's own.
    /// </summary>
    private static string? FindKernelLayout(Compilation compilation, StructShape shape, HostLayouts layouts)
    {
        if (compilation.GetTypeByMetadataName("Nbpf.Kernel.Structs." + shape.Name) is not { TypeKind: TypeKind.Struct } type)
            return null;
        var layout = type.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "Nbpf.Kernel.KernelLayoutAttribute");
        if (layout is null || layout.ConstructorArguments.Length != 1 || layout.ConstructorArguments[0].Value is not int size || size != shape.Size)
            return null;

        var fields = new HashSet<string>(type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic && f.DeclaredAccessibility == Accessibility.Public).Select(f => f.Name), StringComparer.Ordinal);
        var properties = new HashSet<string>(type.GetMembers().OfType<IPropertySymbol>().Where(p => p.DeclaredAccessibility == Accessibility.Public).Select(p => p.Name), StringComparer.Ordinal);
        var same = shape.MemberNames.All(m => fields.Contains(m) || m.StartsWith("_bits", StringComparison.Ordinal) || (m.StartsWith("_", StringComparison.Ordinal) && properties.Contains(m.Substring(1))));
        return same && layouts.Difference(type, shape) is null ? type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) : null;
    }

    /// <summary>The public structs of one of these names, in public types and namespaces.</summary>
    private static IEnumerable<INamedTypeSymbol> Search(INamespaceOrTypeSymbol container, HashSet<string> names, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Of a type only the types in it are wanted: asking for all its members would declare each one anew, for the project's own, on every edit.
        IEnumerable<ISymbol> members = container is INamespaceSymbol space ? space.GetMembers() : container.GetTypeMembers();
        foreach (var member in members)
        {
            switch (member)
            {
                case INamespaceSymbol nested:
                    foreach (var inNamespace in Search(nested, names, token))
                        yield return inNamespace;
                    break;
                case INamedTypeSymbol type:
                    if (type.TypeKind == TypeKind.Struct && names.Contains(type.Name) && type.DeclaredAccessibility == Accessibility.Public)
                        yield return type;
                    if (type.DeclaredAccessibility == Accessibility.Public)
                        foreach (var inType in Search(type, names, token))
                            yield return inType;
                    break;
            }
        }
    }

    /// <summary>
    /// Whether the generated class could write this type's name and give it to a map: it is not a <c>ref struct</c> (which is no type argument), neither it nor a type
    /// it is in is generic (its name would need their arguments) or obsolete as an error, and its full name reaches it: one two references both declare does not, and
    /// neither does a reference that only an <c>extern alias</c> names.
    /// </summary>
    private static bool Nameable(Compilation compilation, INamedTypeSymbol type)
    {
        if (type.IsRefLikeType)
            return false;

        var name = type.MetadataName;
        for (var at = type; at is not null; at = at.ContainingType)
        {
            if (at.TypeParameters.Length > 0 || at.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute"
                    && a.ConstructorArguments.Length == 2 && a.ConstructorArguments[1].Value is true))
                return false;
            if (!SymbolEqualityComparer.Default.Equals(at, type))
                name = at.MetadataName + "+" + name;
        }
        for (var space = type.ContainingNamespace; space is { IsGlobalNamespace: false }; space = space.ContainingNamespace)
            name = space.MetadataName + "." + name;

        var aliases = compilation.GetMetadataReference(type.ContainingAssembly)?.Properties.Aliases ?? default;
        return (aliases.IsDefaultOrEmpty || aliases.Contains(MetadataReferenceProperties.GlobalAlias))
            && SymbolEqualityComparer.Default.Equals(compilation.GetTypeByMetadataName(name), type);
    }

    // A field of any accessibility: a struct shared with the program has its private padding in the object too, and the layout is what decides.
    private static bool Matches(INamedTypeSymbol type, StructShape shape)
    {
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in type.GetMembers())
            if (member is IFieldSymbol { IsStatic: false } field)
                fields.Add(field.Name);
        return shape.MemberNames.All(fields.Contains);
    }
}
