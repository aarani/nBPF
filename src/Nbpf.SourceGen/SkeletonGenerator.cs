using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Nbpf.Btf;
using Nbpf.Elf;

namespace Nbpf.SourceGen;

/// <summary>
/// For every BPF object the build gives the compiler as an additional file (<c>Nbpf.Core.targets</c> does, for each object of a referenced project), writes the skeleton class
/// of it: <c>XdpDrop.bpf.o</c> is <c>XdpDropSkeleton</c>, in the project's root namespace (or <c>NbpfSkeletonNamespace</c>). The generator reads no file: the additional file is
/// the object's bytes in base64 (<c>XdpDrop.bpf.o.base64</c>), which the build writes beside its other intermediate files, and the class reads the object back from the
/// resource the same build embedded.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class SkeletonGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Unreadable = new(
        "NBPFGEN001", "A BPF object could not be read", "'{0}' could not be read as a BPF object, so it has no skeleton: {1}", "Nbpf", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Misaligned = new(
        "NBPFGEN002", "A host struct is not laid out as the object's", "'{0}' has the name and fields of the struct '{1}' of {2}.bpf.o but not its layout: {3}. Lay it out as the object does, or rename it and the class writes its own.",
        "Nbpf", DiagnosticSeverity.Error, isEnabledByDefault: true);

    /// <summary>What follows an object's file name in the name of its text form (<c>Nbpf.Core.targets</c> writes it).</summary>
    internal const string TextSuffix = ".base64";

    private sealed record Input(string Path, string Assembly, string? Text);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // An object given as it is has no text the compiler could hand over; it is still looked for, so that a build whose targets are older than the generator says so.
        var objects = context.AdditionalTextsProvider
            .Where(text => text.Path.EndsWith(".bpf.o" + TextSuffix, StringComparison.OrdinalIgnoreCase) || text.Path.EndsWith(".bpf.o", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select((pair, token) => Read(pair.Left, pair.Right, token));

        var namespaces = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            options.GlobalOptions.TryGetValue("build_property.NbpfSkeletonNamespace", out var chosen) && chosen.Length > 0 ? chosen
            : options.GlobalOptions.TryGetValue("build_property.RootNamespace", out var root) && root.Length > 0 ? root
            : null);

        context.RegisterSourceOutput(objects.Combine(namespaces).Combine(context.CompilationProvider), (output, input) =>
        {
            var ((file, rootNamespace), compilation) = input;
            var name = FileName(file.Path);
            if (file.Text is null)
            {
                output.ReportDiagnostic(Diagnostic.Create(Unreadable, Location.None, name,
                    $"it is not the base64 form of the object that Nbpf.Core's build targets write ({name}{TextSuffix}): use the same version of Nbpf.Core and Nbpf.SourceGen"));
                return;
            }

            name = name.Substring(0, name.Length - TextSuffix.Length);
            ObjectDescription description;
            try
            {
                description = ObjectDescription.Read(name.Substring(0, name.Length - ".bpf.o".Length), Convert.FromBase64String(file.Text));
            }
            catch (Exception e) when (e is ElfFormatException or BtfFormatException or NotSupportedException or FormatException)
            {
                output.ReportDiagnostic(Diagnostic.Create(Unreadable, Location.None, name, e.Message));
                return;
            }

            var text = SkeletonWriter.Write(description, rootNamespace ?? compilation.AssemblyName ?? "Nbpf.Skeletons", file.Assembly, shape => FindHostType(compilation, shape, description.Name, output.ReportDiagnostic));
            output.AddSource($"{file.Assembly}.{description.Name}.Skeleton.g.cs", SourceText.From(text, Encoding.UTF8));
        });
    }

    private static Input Read(AdditionalText text, AnalyzerConfigOptionsProvider options, CancellationToken token)
    {
        var assembly = options.GetOptions(text).TryGetValue("build_metadata.AdditionalFiles.NbpfAssembly", out var value) && value.Length > 0
            ? value
            : System.IO.Path.GetFileNameWithoutExtension(text.Path);
        var content = text.Path.EndsWith(TextSuffix, StringComparison.OrdinalIgnoreCase) ? text.GetText(token)?.ToString() : null;
        return new Input(text.Path, assembly, content);
    }

    private static string FileName(string path)
    {
        var slash = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
        return slash < 0 ? path : path.Substring(slash + 1);
    }

    // Not searched for the host's own types: the framework, and Nbpf's own assemblies (Nbpf.Kernel.Types alone has eleven thousand structures).
    private static bool Skipped(string name) =>
        name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("Microsoft.", StringComparison.Ordinal) || name is "mscorlib" or "netstandard"
        || name.StartsWith("Nbpf.Kernel.Types", StringComparison.Ordinal) || name is "Nbpf.Core" or "Nbpf.Btf" or "Nbpf.Elf";

    /// <summary>
    /// A public struct of the compilation or of what it references that is the object's: the same name, a field (public or not) for each member the object names,
    /// and the same layout. One with the name and fields but another layout is an error, unless a later one is right: reading the object's bytes as it would give wrong data.
    /// </summary>
    private static string? FindHostType(Compilation compilation, StructShape shape, string objectName, Action<Diagnostic> report)
    {
        var layouts = new HostLayouts(compilation);
        Diagnostic? refused = null;
        var assemblies = new[] { compilation.Assembly }.Concat(compilation.SourceModule.ReferencedAssemblySymbols.Where(a => !Skipped(a.Name)));
        foreach (var type in assemblies.SelectMany(a => Search(a.GlobalNamespace, shape)).Where(type => Nameable(compilation, type)))
        {
            if (layouts.Difference(type, shape) is not { } difference)
                return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            // Only a place in this compilation can be pointed at.
            var location = type.Locations.FirstOrDefault(l => l.SourceTree is { } tree && compilation.ContainsSyntaxTree(tree)) ?? Location.None;
            refused ??= Diagnostic.Create(Misaligned, location, type.ToDisplayString(), shape.Name, objectName, difference);
        }

        if (FindKernelLayout(compilation, shape, layouts) is { } kernel)
            return kernel;
        if (refused is not null)
            report(refused);
        return null;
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

    private static IEnumerable<INamedTypeSymbol> Search(INamespaceOrTypeSymbol container, StructShape shape)
    {
        foreach (var member in container.GetMembers())
        {
            switch (member)
            {
                case INamespaceSymbol nested:
                    foreach (var inNamespace in Search(nested, shape))
                        yield return inNamespace;
                    break;
                case INamedTypeSymbol type:
                    if (type.TypeKind == TypeKind.Struct && type.Name == shape.Name && type.DeclaredAccessibility == Accessibility.Public && Matches(type, shape))
                        yield return type;
                    if (type.DeclaredAccessibility == Accessibility.Public)
                        foreach (var inType in Search(type, shape))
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
