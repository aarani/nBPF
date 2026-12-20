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
/// The diagnostic codes. NBPF1xxx are errors found by analysing what a value is, NBPF2xxx are
/// restrictions on the code of a program (one named rule each), and NBPF3xxx are problems
/// with how a <c>[BpfObject]</c> class is declared. NBPF4xxx come from the backend, NBPF5xxx say that a
/// helper is not available to a program on the kernel it targets, and NBPF6xxx that a loop has no bound the
/// verifier could follow.
/// </summary>
public static class DiagnosticCodes
{
    /// <summary>A map lookup result is dereferenced on a path that has not checked it for null.</summary>
    public const string PossibleNullDereference = "NBPF1001";

    /// <summary>A ring buffer record that is reserved and not submitted or discarded on every path.</summary>
    public const string UnreleasedRecord = "NBPF1002";

    /// <summary><c>new</c> of a class, an array, or boxing: BPF has no heap.</summary>
    public const string Allocation = "NBPF2001";

    /// <summary>Floating-point types and operations: BPF has no floating-point instructions.</summary>
    public const string FloatingPoint = "NBPF2002";

    /// <summary><c>throw</c>, <c>try</c>, and checked arithmetic: BPF cannot unwind.</summary>
    public const string ExceptionHandling = "NBPF2003";

    /// <summary>Virtual and interface calls, delegates and function pointers: the callee must be known at compile time.</summary>
    public const string IndirectCall = "NBPF2004";

    /// <summary>A call to a method that is not on the allowlist (the framework, or generic or instance methods of user types).</summary>
    public const string DisallowedCall = "NBPF2005";

    /// <summary>A type with no BPF representation: strings, objects, arrays, classes.</summary>
    public const string UnsupportedType = "NBPF2006";

    /// <summary>Too many parameters, or a program whose signature does not fit its type.</summary>
    public const string Signature = "NBPF2007";

    /// <summary>A function that calls itself, directly or through others.</summary>
    public const string Recursion = "NBPF2008";

    /// <summary>The estimated stack use of a call chain is over BPF's 512 bytes.</summary>
    public const string StackLimit = "NBPF2009";

    /// <summary>Static state that is not one of the object's own maps and globals, or a global assigned where it may not be.</summary>
    public const string StaticState = "NBPF2010";

    /// <summary>A struct copied by value (assigned, passed, returned) rather than used in place.</summary>
    public const string StructCopy = "NBPF2011";

    /// <summary>Any other IL instruction with no BPF meaning: <c>stackalloc</c>, <c>typeof</c>, type tests.</summary>
    public const string UnsupportedInstruction = "NBPF2012";

    /// <summary>A map declared without <c>[MaxEntries]</c>.</summary>
    public const string MapNeedsMaxEntries = "NBPF3001";

    /// <summary>A static constructor that does more than assign constants to fields.</summary>
    public const string BadStaticConstructor = "NBPF3002";

    /// <summary>A global of a type BPF global data cannot hold.</summary>
    public const string UnsupportedGlobal = "NBPF3003";

    /// <summary>A program attribute for a program type the compiler cannot compile yet.</summary>
    public const string UnsupportedProgramType = "NBPF3004";

    /// <summary>Signed division or remainder, which needs ISA v4 (kernel 6.6): v3 has only unsigned.</summary>
    public const string SignedDivision = "NBPF4001";

    /// <summary>A helper the backend has no lowering for: it is in the kernel's table but its arguments are not yet expressible.</summary>
    public const string UnknownHelper = "NBPF4002";

    /// <summary>Something the backend cannot lower: a map key that is not an integer, a copy too large.</summary>
    public const string BackendLimit = "NBPF4003";

    /// <summary>A helper added in a release newer than the kernel the object targets.</summary>
    public const string HelperTooNew = "NBPF5001";

    /// <summary>A helper the kernels measured do not let this program type call.</summary>
    public const string HelperWrongProgramType = "NBPF5002";

    /// <summary>A helper the program type may call only from a release newer than the target.</summary>
    public const string HelperNeedsNewerKernel = "NBPF5003";

    /// <summary>A loop whose iterations the compiler cannot bound, so the verifier would have to walk them all.</summary>
    public const string UnboundedLoop = "NBPF6001";

    /// <summary>Loops that run so many iterations that the verifier would give up before the end.</summary>
    public const string LoopTooLarge = "NBPF6002";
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

/// <summary>Source positions from the PDB.</summary>
internal static class SourceLocations
{
    /// <summary>The statement containing the IL at <paramref name="offset"/>, or null with no PDB.</summary>
    internal static SourceLocation? At(IL.MethodBodyIL body, int offset) =>
        body.SourceAt(offset) is { } point ? new SourceLocation(point.Document, point.StartLine, point.StartColumn) : null;
}
