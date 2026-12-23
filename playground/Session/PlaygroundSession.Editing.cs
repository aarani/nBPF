using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.QuickInfo;
using Microsoft.CodeAnalysis.Tags;
using Microsoft.CodeAnalysis.Text;

namespace Nbpf.Playground;

public sealed partial class PlaygroundSession
{
    /// <summary>The most completions sent at once: the kernel's types alone are over ten thousand names.</summary>
    internal const int MostSuggestions = 300;

    private (int List, Document Document, CompletionService Service, List<CompletionItem> Items)? _last;
    private int _lists;

    private async Task<(Document, SourceText, int)> At(string path, int line, int character)
    {
        var document = Document(path);
        // Completion and quick info work from a partial snapshot, which may leave out what the generator writes: build the whole compilation first.
        await document.Project.GetCompilationAsync();
        var text = await document.GetTextAsync();
        var row = text.Lines[Math.Clamp(line, 0, text.Lines.Count - 1)];
        return (document, text, Math.Min(row.Start + character, row.End));
    }

    public async Task<Suggestions> CompleteAsync(string path, int line, int character)
    {
        var (document, text, position) = await At(path, line, character);
        var service = CompletionService.GetService(document)!;
        var list = await service.GetCompletionsAsync(document, position);

        var start = position;
        while (start > 0 && SyntaxFacts.IsIdentifierPartCharacter(text[start - 1]))
            start--;
        var typed = text.ToString(TextSpan.FromBounds(start, position));

        var matching = list.ItemsList.Where(i => Matches(i.FilterText, typed))
            .OrderBy(i => i.FilterText.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            // What is near comes before the types of every namespace in scope.
            .ThenBy(i => Kind(i) is "Class" or "Structure" or "Enum" or "Interface" or "Delegate" or "Namespace" ? 1 : 0)
            .ThenBy(i => i.SortText, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var items = matching.Take(MostSuggestions).ToList();
        _last = (++_lists, document, service, items);
        return new Suggestions(_lists, [.. items.Select((item, index) => new Suggestion(item.DisplayText, Kind(item), index.ToString("D4")))], matching.Count > items.Count);
    }

    /// <summary>
    /// Pays for the first completion and the first quick info of a file, which are the slow ones, before a visitor asks. It leaves the last list of
    /// completions alone: a visitor may already be looking at one.
    /// </summary>
    public async Task WarmAsync(string path)
    {
        var (document, _, position) = await At(path, 0, 0);
        await CompletionService.GetService(document)!.GetCompletionsAsync(document, position);
        await HoverAsync(path, 0, 8);
    }

    /// <summary>Whether the typed characters appear in order in a name that begins with the first of them, which is what the editor's own filter keeps.</summary>
    private static bool Matches(string name, string typed)
    {
        if (typed.Length == 0)
            return true;
        if (name.Length == 0 || char.ToUpperInvariant(name[0]) != char.ToUpperInvariant(typed[0]))
            return false;

        var next = 0;
        foreach (var c in name)
        {
            if (next < typed.Length && char.ToUpperInvariant(c) == char.ToUpperInvariant(typed[next]))
                next++;
        }

        return next == typed.Length;
    }

    private static readonly string[] Kinds =
    [
        WellKnownTags.Method, WellKnownTags.ExtensionMethod, WellKnownTags.Property, WellKnownTags.Field, WellKnownTags.Local, WellKnownTags.Parameter, WellKnownTags.Keyword,
        WellKnownTags.Class, WellKnownTags.Structure, WellKnownTags.Enum, WellKnownTags.EnumMember, WellKnownTags.Interface, WellKnownTags.Delegate, WellKnownTags.Namespace,
        WellKnownTags.Constant, WellKnownTags.Event, WellKnownTags.Snippet, WellKnownTags.TypeParameter,
    ];

    private static string Kind(CompletionItem item) => item.Tags.FirstOrDefault(Kinds.Contains) ?? "Text";

    /// <summary>
    /// The documentation of one of the last completions, asked for when the editor shows it: it costs far more than the list. Nothing for an item of a list
    /// that is no longer the last (<see cref="Suggestions.List"/>): the same index there is another item.
    /// </summary>
    public async Task<string> DescribeAsync(int list, int index)
    {
        if (_last is not { } last || last.List != list || index < 0 || index >= last.Items.Count)
            return "";
        return (await last.Service.GetDescriptionAsync(last.Document, last.Items[index]))?.Text ?? "";
    }

    public async Task<Hover?> HoverAsync(string path, int line, int character)
    {
        var (document, _, position) = await At(path, line, character);
        var info = await QuickInfoService.GetService(document)!.GetQuickInfoAsync(document, position);
        if (info is null)
            return null;

        string Section(Func<string, bool> kind) => string.Join("\n\n", info.Sections.Where(s => kind(s.Kind)).Select(s => s.Text));
        return new Hover(Section(k => k == QuickInfoSectionKinds.Description), Section(k => k != QuickInfoSectionKinds.Description));
    }

    /// <summary>
    /// The overloads of the call the position is inside, and the argument it is at. Roslyn's own signature help is not public, so this asks the semantic model.
    /// </summary>
    public async Task<SignatureHelp?> SignatureHelpAsync(string path, int line, int character)
    {
        var (document, _, position) = await At(path, line, character);
        var root = (await document.GetSyntaxRootAsync())!;
        var model = (await document.GetSemanticModelAsync())!;
        var arguments = root.FindToken(Math.Max(position - 1, 0)).Parent?.AncestorsAndSelf().OfType<ArgumentListSyntax>()
            .FirstOrDefault(a => a.OpenParenToken.SpanStart < position && (a.CloseParenToken.IsMissing || position <= a.CloseParenToken.SpanStart));
        if (arguments is null)
            return null;

        var (methods, chosen) = arguments.Parent switch
        {
            InvocationExpressionSyntax call => (model.GetMemberGroup(call.Expression).OfType<IMethodSymbol>().ToList(), model.GetSymbolInfo(call).Symbol),
            BaseObjectCreationExpressionSyntax creation => ((model.GetTypeInfo(creation).Type as INamedTypeSymbol)?.InstanceConstructors.ToList() ?? [], model.GetSymbolInfo(creation).Symbol),
            _ => ([], null),
        };
        if (methods.Count == 0)
            return null;

        var argument = arguments.Arguments.GetSeparators().Count(c => c.SpanStart < position);
        var active = chosen is IMethodSymbol symbol ? methods.FindIndex(m => SymbolEqualityComparer.Default.Equals(m.OriginalDefinition, (symbol.ReducedFrom ?? symbol).OriginalDefinition)) : -1;
        if (active < 0)
            active = Math.Max(methods.FindIndex(m => m.Parameters.Length > argument), 0);
        return new SignatureHelp([.. methods.Select(Describe)], active, argument);
    }

    private static Signature Describe(IMethodSymbol method) => new(
        method.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
        [.. method.Parameters.Select(p => p.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat))],
        Summary(method.OriginalDefinition.GetDocumentationCommentXml()));

    private static string Summary(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return "";
        XElement? summary;
        try
        {
            summary = XElement.Parse(xml).DescendantsAndSelf("summary").FirstOrDefault();
        }
        catch (XmlException)
        {
            // A doc comment that is being typed is not XML yet, and the compiler hands back a remark in its place.
            return "";
        }

        if (summary is null)
            return "";
        var text = string.Concat(summary.DescendantNodes().Select(n => n switch
        {
            XText t => t.Value,
            XElement e when e.Attribute("cref") is { } cref => cref.Value[(cref.Value.LastIndexOf('.') + 1)..],
            _ => "",
        }));
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
