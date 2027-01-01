using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Nbpf.Live;

/// <summary>Where a declaration an object uses is: its file and the lines it is on, counted from 1.</summary>
internal sealed record Declaration(string Path, int FirstLine, int LastLine);

/// <summary>
/// What one <c>[BpfObject]</c> class is compiled from: its own declaration and that of every type of the project it uses, directly or through others, and what is
/// beside them that changes what they mean. <paramref name="Fingerprint"/> is a hash of all of it, and equal fingerprints compile to the same object.
/// <paramref name="Declarations"/> are where those declarations are now, in an order that follows from the fingerprint, so that what was said of a line of one
/// can be said of the same line after it moved.
/// </summary>
internal sealed record ObjectSource(string Name, INamedTypeSymbol Class, string Fingerprint, IReadOnlyList<Declaration> Declarations)
{
    internal const string BpfObjectAttribute = "Nbpf.Kernel.BpfObjectAttribute";

    /// <summary>The <c>[BpfObject]</c> classes the compilation declares, in its order.</summary>
    internal static IEnumerable<INamedTypeSymbol> Classes(Compilation compilation) => Declared(compilation).Where(type => Has(type, BpfObjectAttribute));

    /// <summary>
    /// The <c>[StructOps]</c> classes that no <c>[BpfObject]</c> class holds: a mistake the compiler reports of the assembly, which is part of no object.
    /// </summary>
    internal static IEnumerable<INamedTypeSymbol> Strays(Compilation compilation) => Declared(compilation)
        .Where(type => Has(type, "Nbpf.Kernel.StructOpsAttribute") && (type.ContainingType is not { } outer || !Has(outer, BpfObjectAttribute)));

    private static bool Has(INamedTypeSymbol type, string attribute) => type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == attribute);

    // A project that does not see the attribute has no programs, and is not walked.
    private static IEnumerable<INamedTypeSymbol> Declared(Compilation compilation) =>
        compilation.GetTypeByMetadataName(BpfObjectAttribute) is null ? [] : Types(compilation.Assembly.GlobalNamespace);

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            if (member is INamespaceSymbol space)
                foreach (var inside in Types(space))
                    yield return inside;
            if (member is INamedTypeSymbol type)
            {
                yield return type;
                foreach (var inside in Types(type))
                    yield return inside;
            }
        }
    }

    internal static ObjectSource Of(CSharpCompilation compilation, INamedTypeSymbol program, CancellationToken token)
    {
        var models = new Dictionary<SyntaxTree, SemanticModel>();
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var next = new Queue<INamedTypeSymbol>();
        var declarations = new List<SyntaxNode>();
        var references = new SortedDictionary<string, Compilation>(StringComparer.Ordinal); // the live projects something used is declared in

        void Use(ISymbol? symbol)
        {
            switch (symbol)
            {
                case null:
                    return;
                case IArrayTypeSymbol array:
                    Use(array.ElementType);
                    return;
                case IPointerTypeSymbol pointer:
                    Use(pointer.PointedAtType);
                    return;
                case IAliasSymbol alias:
                    Use(alias.Target);
                    return;
            }

            if (symbol is INamedTypeSymbol named)
                foreach (var argument in named.TypeArguments)
                    if (argument is not ITypeParameterSymbol)
                        Use(argument);
            // An extension method called on a value is declared in the static class it was reduced from.
            if (symbol is IMethodSymbol method)
            {
                foreach (var argument in method.TypeArguments)
                    if (argument is not ITypeParameterSymbol)
                        Use(argument);
                symbol = method.ReducedFrom ?? method;
            }

            var type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
            if (type is null)
                return;
            while (type.ContainingType is not null)
                type = type.ContainingType;
            type = type.OriginalDefinition;

            if (SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly))
            {
                if (seen.Add(type))
                    next.Enqueue(type);
            }
            else if (compilation.GetMetadataReference(type.ContainingAssembly) is CompilationReference live)
                references[live.Compilation.AssemblyName ?? ""] = live.Compilation;
        }

        Use(program);
        while (next.Count > 0)
        {
            foreach (var reference in next.Dequeue().DeclaringSyntaxReferences)
            {
                var declaration = reference.GetSyntax(token);
                declarations.Add(declaration);
                if (!models.TryGetValue(declaration.SyntaxTree, out var model))
                    models[declaration.SyntaxTree] = model = compilation.GetSemanticModel(declaration.SyntaxTree);

                foreach (var node in declaration.DescendantNodes())
                {
                    if (node is not (ExpressionSyntax or AttributeSyntax or CommonForEachStatementSyntax))
                        continue;
                    token.ThrowIfCancellationRequested();
                    var symbols = model.GetSymbolInfo(node, token);
                    Use(symbols.Symbol);
                    foreach (var candidate in symbols.CandidateSymbols)
                        Use(candidate);
                    if (node is ExpressionSyntax expression)
                    {
                        var types = model.GetTypeInfo(expression, token);
                        Use(types.Type);
                        Use(types.ConvertedType);
                        if (!SymbolEqualityComparer.Default.Equals(types.Type, types.ConvertedType))
                            Use(model.GetConversion(expression, token).MethodSymbol);
                    }
                }
            }
        }

        var text = new StringBuilder();
        text.Append(program.ToDisplayString()).Append('\0');
        Context(compilation, text, token);
        foreach (var tree in compilation.SyntaxTrees)
            foreach (var directive in Usings(tree, token).Where(u => u.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword)))
                text.Append(directive.ToString()).Append('\0');
        foreach (var declaration in declarations)
        {
            foreach (var directive in Usings(declaration.SyntaxTree, token))
                text.Append(directive.ToString());
            text.Append(declaration.ToString()).Append('\0');
        }
        foreach (var reference in references)
        {
            text.Append(reference.Key).Append('\0');
            foreach (var tree in reference.Value.SyntaxTrees)
                text.Append(Convert.ToHexString(tree.GetText(token).GetChecksum().ToArray()));
        }

        var where = declarations.Select(d =>
        {
            var lines = d.SyntaxTree.GetLineSpan(d.Span, token);
            return new Declaration(d.SyntaxTree.FilePath, lines.StartLinePosition.Line + 1, lines.EndLinePosition.Line + 1);
        }).ToList();
        return new ObjectSource(program.Name, program, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))), where);
    }

    private static IEnumerable<UsingDirectiveSyntax> Usings(SyntaxTree tree, CancellationToken token) =>
        tree.GetRoot(token).DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<UsingDirectiveSyntax>();

    // What changes what the declarations mean: how they are parsed and compiled, and the assemblies they are compiled against.
    private static void Context(CSharpCompilation compilation, StringBuilder text, CancellationToken token)
    {
        var options = compilation.Options;
        text.Append($"{compilation.AssemblyName} {options.CheckOverflow} {options.AllowUnsafe} {options.NullableContextOptions} {options.Platform}\0");
        if (compilation.SyntaxTrees.FirstOrDefault()?.Options is CSharpParseOptions parse)
            text.Append($"{parse.LanguageVersion} {string.Join(",", parse.PreprocessorSymbolNames)}\0");
        foreach (var reference in compilation.References.OfType<PortableExecutableReference>())
        {
            token.ThrowIfCancellationRequested();
            if (reference.GetMetadata() is AssemblyMetadata metadata)
                text.Append(metadata.GetModules()[0].GetModuleVersionId()).Append('\0');
        }
    }
}
