using System.Collections;

namespace Nbpf.Compiler;

/// <summary>A position in C# source, from the PDB's sequence points (statement granularity).</summary>
public readonly record struct SourceLocation(string File, int Line, int Column)
{
    /// <summary>MSBuild's error-format position, so editors and CI annotate the right line.</summary>
    public override string ToString() => $"{File}({Line},{Column})";
}

public enum DiagnosticSeverity
{
    Warning,
    Error,
}

/// <summary>One problem found while compiling, reported at the C# line that caused it.</summary>
public sealed record Diagnostic(DiagnosticSeverity Severity, string Code, string Message, SourceLocation? Location)
{
    /// <summary><c>file(line,col): error NBPF1001: message</c>, the format MSBuild parses.</summary>
    public override string ToString()
    {
        var severity = Severity == DiagnosticSeverity.Error ? "error" : "warning";
        return Location is { } location
            ? $"{location}: {severity} {Code}: {Message}"
            : $"{severity} {Code}: {Message}";
    }
}

/// <summary>
/// The diagnostic codes. NBPF1xxx are type and pointer-kind errors found by analysis,
/// NBPF2xxx are constructs the compiler does not accept. Milestone M3 splits the
/// latter into one code per restriction.
/// </summary>
public static class DiagnosticCodes
{
    /// <summary>A map lookup result is dereferenced on a path that has not checked it for null.</summary>
    public const string PossibleNullDereference = "NBPF1001";

    /// <summary>An IL instruction the compiler has no lowering for.</summary>
    public const string UnsupportedInstruction = "NBPF2001";

    /// <summary>A call to a method that is neither an intrinsic, nor inlinable, nor compiled code.</summary>
    public const string UnsupportedCall = "NBPF2002";

    /// <summary>A type with no BPF representation (floats, strings, classes, generics).</summary>
    public const string UnsupportedType = "NBPF2003";

    /// <summary>A construct that is valid C# but has no meaning in a BPF object (a missing PDB, a malformed object).</summary>
    public const string InvalidObject = "NBPF2004";
}

/// <summary>Collects diagnostics for one compilation.</summary>
public sealed class DiagnosticBag : IEnumerable<Diagnostic>
{
    private readonly List<Diagnostic> _items = [];

    public bool HasErrors => _items.Any(d => d.Severity == DiagnosticSeverity.Error);

    public int Count => _items.Count;

    public void Error(string code, string message, SourceLocation? location) =>
        Add(new Diagnostic(DiagnosticSeverity.Error, code, message, location));

    public void Warning(string code, string message, SourceLocation? location) =>
        Add(new Diagnostic(DiagnosticSeverity.Warning, code, message, location));

    public void Add(Diagnostic diagnostic)
    {
        // The same instruction can be reached through several inlined copies; report it once.
        if (!_items.Contains(diagnostic))
            _items.Add(diagnostic);
    }

    public IEnumerator<Diagnostic> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
