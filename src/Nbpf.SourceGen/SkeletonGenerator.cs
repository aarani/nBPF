using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Nbpf.Btf;
using Nbpf.Elf;

namespace Nbpf.SourceGen;

/// <summary>
/// For every BPF object the build gives the compiler as an additional file (<c>Nbpf.Core.targets</c> does, for each object of a referenced project), writes the skeleton class
/// of it: <c>XdpDrop.bpf.o</c> is <c>XdpDropSkeleton</c>, in the project's root namespace (or <c>NbpfSkeletonNamespace</c>). The object is read from the file the build wrote, and the class
/// reads it back from the resource the same build embedded.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class SkeletonGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Unreadable = new(
        "NBPFGEN001", "A BPF object could not be read", "'{0}' could not be read as a BPF object, so it has no skeleton: {1}", "Nbpf", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private sealed record Input(string Path, string Assembly, byte[]? Bytes, string? Error);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var objects = context.AdditionalTextsProvider
            .Where(text => text.Path.EndsWith(".bpf.o", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select((pair, _) => Read(pair.Left, pair.Right));

        var namespaces = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            options.GlobalOptions.TryGetValue("build_property.NbpfSkeletonNamespace", out var chosen) && chosen.Length > 0 ? chosen
            : options.GlobalOptions.TryGetValue("build_property.RootNamespace", out var root) && root.Length > 0 ? root
            : null);

        context.RegisterSourceOutput(objects.Combine(namespaces).Combine(context.CompilationProvider), (output, input) =>
        {
            var ((file, rootNamespace), compilation) = input;
            var name = FileName(file.Path);
            if (file.Bytes is null)
            {
                output.ReportDiagnostic(Diagnostic.Create(Unreadable, Location.None, name, file.Error));
                return;
            }

            ObjectDescription description;
            try
            {
                description = ObjectDescription.Read(name.Substring(0, name.Length - ".bpf.o".Length), file.Bytes);
            }
            catch (Exception e) when (e is ElfFormatException or BtfFormatException or NotSupportedException)
            {
                output.ReportDiagnostic(Diagnostic.Create(Unreadable, Location.None, name, e.Message));
                return;
            }

            var text = SkeletonWriter.Write(description, rootNamespace ?? compilation.AssemblyName ?? "Nbpf.Skeletons", file.Assembly, shape => FindHostType(compilation, shape));
            output.AddSource($"{file.Assembly}.{description.Name}.Skeleton.g.cs", SourceText.From(text, Encoding.UTF8));
        });
    }

    private static Input Read(AdditionalText text, AnalyzerConfigOptionsProvider options)
    {
        var assembly = options.GetOptions(text).TryGetValue("build_metadata.AdditionalFiles.NbpfAssembly", out var value) && value.Length > 0
            ? value
            : System.IO.Path.GetFileNameWithoutExtension(text.Path);
        try
        {
            // The bytes, not the text: an object is binary, and the compiler's text of it would not be. Reading the file is what the extended analyzer rules ban, and the
            // one thing this has to do: the build wrote the object where the compiler can read it, and passed it as an additional file for this.
#pragma warning disable RS1035
            return new Input(text.Path, assembly, System.IO.File.ReadAllBytes(text.Path), null);
#pragma warning restore RS1035
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            return new Input(text.Path, assembly, null, e.Message);
        }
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

    /// <summary>A public struct of the compilation or of what it references that is the object's: the same name, and a field for each member the object names.</summary>
    private static string? FindHostType(Compilation compilation, StructShape shape)
    {
        if (Search(compilation.Assembly.GlobalNamespace, shape) is { } own)
            return own;
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
            if (!Skipped(assembly.Name) && Search(assembly.GlobalNamespace, shape) is { } found)
                return found;
        return FindKernelLayout(compilation, shape);
    }

    /// <summary>
    /// The kernel's own layout of a structure (<c>Nbpf.Kernel.Structs.Iphdr</c>), when it is the object's: looked up by name, since their assemblies are too large
    /// to search. Its size is the object's, and every member of the object's is a public field of it, the private field behind one of its properties
    /// (<c>_TotLen</c>, a big-endian field) or bytes of its bit-fields.
    /// </summary>
    private static string? FindKernelLayout(Compilation compilation, StructShape shape)
    {
        if (compilation.GetTypeByMetadataName("Nbpf.Kernel.Structs." + shape.Name) is not { TypeKind: TypeKind.Struct } type)
            return null;
        var layout = type.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "Nbpf.Kernel.KernelLayoutAttribute");
        if (layout is null || layout.ConstructorArguments.Length != 1 || layout.ConstructorArguments[0].Value is not int size || size != shape.Size)
            return null;

        var fields = new HashSet<string>(type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsStatic && f.DeclaredAccessibility == Accessibility.Public).Select(f => f.Name), StringComparer.Ordinal);
        var properties = new HashSet<string>(type.GetMembers().OfType<IPropertySymbol>().Where(p => p.DeclaredAccessibility == Accessibility.Public).Select(p => p.Name), StringComparer.Ordinal);
        var same = shape.Members.All(m => fields.Contains(m) || m.StartsWith("_bits", StringComparison.Ordinal) || (m.StartsWith("_", StringComparison.Ordinal) && properties.Contains(m.Substring(1))));
        return same ? type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) : null;
    }

    private static string? Search(INamespaceOrTypeSymbol container, StructShape shape)
    {
        foreach (var member in container.GetMembers())
        {
            switch (member)
            {
                case INamespaceSymbol nested:
                    if (Search(nested, shape) is { } inNamespace)
                        return inNamespace;
                    break;
                case INamedTypeSymbol type:
                    if (type.TypeKind == TypeKind.Struct && type.Name == shape.Name && type.DeclaredAccessibility == Accessibility.Public && type.TypeParameters.Length == 0 && Matches(type, shape))
                        return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    if (type.DeclaredAccessibility == Accessibility.Public && Search(type, shape) is { } inType)
                        return inType;
                    break;
            }
        }
        return null;
    }

    private static bool Matches(INamedTypeSymbol type, StructShape shape)
    {
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in type.GetMembers())
            if (member is IFieldSymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public } field)
                fields.Add(field.Name);
        return shape.Members.All(fields.Contains);
    }
}
