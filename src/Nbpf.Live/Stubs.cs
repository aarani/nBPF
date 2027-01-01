using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Nbpf.Live;

/// <summary>
/// A program project with the bodies of its methods stubbed: what its objects declare (maps, globals, programs, struct_ops and their types) without what they
/// do. While a body is half written, or does something the compiler refuses, this still compiles, to objects with the same shapes. A static constructor is a
/// declaration, since it says what globals and struct_ops start as, and stays.
/// </summary>
internal sealed class Stubs : CSharpSyntaxRewriter
{
    internal static CSharpCompilation Of(CSharpCompilation compilation, CancellationToken token)
    {
        var rewriter = new Stubs();
        foreach (var tree in compilation.SyntaxTrees.ToList())
        {
            token.ThrowIfCancellationRequested();
            var root = tree.GetRoot(token);
            var stubbed = rewriter.Visit(root);
            if (stubbed != root)
                compilation = compilation.ReplaceSyntaxTree(tree, tree.WithRootAndOptions(stubbed, tree.Options));
        }
        return compilation;
    }

    private static BlockSyntax Block(ParameterListSyntax? parameters, TypeSyntax? returns)
    {
        if (returns is RefTypeSyntax)
            return SyntaxFactory.Block(SyntaxFactory.ParseStatement("throw null!;"));
        var statements = (parameters?.Parameters ?? default)
            .Where(p => p.Modifiers.Any(SyntaxKind.OutKeyword))
            .Select(p => SyntaxFactory.ParseStatement($"{p.Identifier.Text} = default;")).ToList();
        if (returns is not null && !(returns is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)))
            statements.Add(SyntaxFactory.ParseStatement("return default;"));
        return SyntaxFactory.Block(statements);
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node) => node is { Body: null, ExpressionBody: null } ? node
        : node.WithBody(Block(node.ParameterList, node.ReturnType)).WithExpressionBody(null).WithSemicolonToken(default);

    public override SyntaxNode? VisitOperatorDeclaration(OperatorDeclarationSyntax node) => node is { Body: null, ExpressionBody: null } ? node
        : node.WithBody(Block(node.ParameterList, node.ReturnType)).WithExpressionBody(null).WithSemicolonToken(default);

    public override SyntaxNode? VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node) => node is { Body: null, ExpressionBody: null } ? node
        : node.WithBody(Block(node.ParameterList, node.Type)).WithExpressionBody(null).WithSemicolonToken(default);

    public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node) =>
        node.Modifiers.Any(SyntaxKind.StaticKeyword) || node is { Body: null, ExpressionBody: null } ? node
        : node.WithBody(SyntaxFactory.Block()).WithExpressionBody(null).WithSemicolonToken(default);

    public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
    {
        if (node is { Body: null, ExpressionBody: null })
            return node;
        var type = node.IsKind(SyntaxKind.GetAccessorDeclaration) ? (node.Parent?.Parent as BasePropertyDeclarationSyntax)?.Type : null;
        return node.WithBody(Block(null, type)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node) => node.ExpressionBody is { } body
        ? node.WithExpressionBody(body.WithExpression(SyntaxFactory.LiteralExpression(SyntaxKind.DefaultLiteralExpression)))
        : base.VisitPropertyDeclaration(node);
}
