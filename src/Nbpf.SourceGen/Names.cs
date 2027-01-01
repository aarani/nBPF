using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Nbpf.SourceGen;

/// <summary>The C# names the generated members get from the object's own names, and the ones they must not take.</summary>
internal static class Names
{
    // Members the generated class has itself, and those every object has.
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
        { "Options", "Defaults", "Load", "Loaded", "ReadObject", "Dispose", "Equals", "GetHashCode", "GetType", "ToString", "Finalize", "MemberwiseClone" };

    /// <summary>Whether the class, or every object, has a member of this name, whatever the object is.</summary>
    internal static bool IsReserved(string name) => Reserved.Contains(name);

    /// <summary><c>drops</c> is <c>Drops</c>, <c>xdp_bad_udp</c> is <c>XdpBadUdp</c>, and a name that is already PascalCase stays as it is.</summary>
    internal static string Pascal(string name)
    {
        var text = new StringBuilder();
        var upper = true;
        foreach (var c in name)
        {
            if (c == '_' || c == '.' || c == '-' || c == ' ')
            {
                upper = true;
                continue;
            }
            if (!(char.IsLetterOrDigit(c)))
                continue;
            text.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = false;
        }
        if (text.Length == 0 || char.IsDigit(text[0]))
            text.Insert(0, '_');
        return text.ToString();
    }

    /// <summary>A name no other member of the class has: a clash with one the class has gets the kind of thing it is ("Map") appended, and a clash with an earlier one a number.</summary>
    internal static string Unique(string wanted, string kind, HashSet<string> taken)
    {
        var name = Reserved.Contains(wanted) ? wanted + kind : wanted;
        var candidate = name;
        for (var i = 2; !taken.Add(candidate); i++)
            candidate = name + i;
        return candidate;
    }

    /// <summary>
    /// A project's name, which need not be C#, as a namespace: in each part between dots, what an identifier cannot have is <c>_</c>, a part that cannot start as one gets
    /// a <c>_</c> first, and a keyword gets an @. Empty parts are dropped.
    /// </summary>
    internal static string Namespace(string name)
    {
        var parts = name.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries).Select(part =>
        {
            var text = new string(part.Select(c => SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_').ToArray());
            if (!SyntaxFacts.IsIdentifierStartCharacter(text[0]))
                text = "_" + text;
            return Member(text);
        });
        var result = string.Join(".", parts);
        return result.Length > 0 ? result : "Nbpf.Skeletons";
    }

    /// <summary>A name of the object's made of what an identifier can have: anything else is an underscore, and so is what comes before a first digit. A keyword is still one.</summary>
    internal static string Identifier(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name)
            text.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        if (text.Length == 0 || char.IsDigit(text[0]))
            text.Insert(0, '_');
        return text.ToString();
    }

    /// <summary>A name of the object's as a member's: its <see cref="Identifier"/>, with an @ for a keyword. A contextual keyword is a valid member name as it is.</summary>
    internal static string Member(string name)
    {
        var identifier = Identifier(name);
        return SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None ? "@" + identifier : identifier;
    }

    /// <summary>
    /// An identifier where a type is declared or used: a keyword gets an @, and so does a contextual one, since C# does not let a type be named <c>file</c>,
    /// <c>required</c>, <c>scoped</c> or <c>extension</c> unless it is written that way.
    /// </summary>
    internal static string TypeName(string identifier) =>
        SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(identifier) != SyntaxKind.None || NewerWords.Contains(identifier)
            ? "@" + identifier
            : identifier;

    // Words with a meaning of their own that the Roslyn the generator is built against (4.8) does not list as keywords, or no Roslyn does.
    private static readonly HashSet<string> NewerWords = new(StringComparer.Ordinal) { "allows", "closed", "dynamic", "extension", "field", "nint", "nuint", "union" };
}
