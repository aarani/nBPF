using System.Text;

namespace Nbpf.SourceGen;

/// <summary>The C# names the generated members get from the object's own names, and the ones they must not take.</summary>
internal static class Names
{
    // Members the generated class has itself, and those every object has.
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
        { "Options", "Defaults", "Load", "Loaded", "Dispose", "Equals", "GetHashCode", "GetType", "ToString", "Finalize", "MemberwiseClone" };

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

    /// <summary>A struct member's name as the object has it, made valid: a keyword gets an @, and anything else that cannot start an identifier an underscore.</summary>
    internal static string Member(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name)
            text.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        if (text.Length == 0 || char.IsDigit(text[0]))
            text.Insert(0, '_');
        var result = text.ToString();
        return Keywords.Contains(result) ? "@" + result : result;
    }

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
        "virtual", "void", "volatile", "while",
    };
}
