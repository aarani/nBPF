using System.Collections;

using Nbpf.Core.Verifier;

namespace Nbpf.Compiler;

/// <summary>A position in C# source, from the PDB's sequence points (statement granularity).</summary>
public readonly record struct SourceLocation(string File, int Line, int Column)
{
    /// <summary>The line the statement ends on, or 0 when only its start is known.</summary>
    public int EndLine { get; init; }

    /// <summary>The column just past the statement's end, or 0 when only its start is known.</summary>
    public int EndColumn { get; init; }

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
    /// <summary>
    /// The type, or <c>Type.Member</c>, a diagnostic with no <see cref="Location"/> is about, by its metadata name (nested types joined with <c>+</c>):
    /// declarations have no position in a PDB, so an editor finds them by name. Null when there is a location, or nothing to name.
    /// </summary>
    public string? Member { get; init; }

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
/// helper is not available to a program on the kernel it targets, or (a warning) will not take what it is
/// given there, and NBPF6xxx that a loop has no bound the verifier could follow.
/// </summary>
public static class DiagnosticCodes
{
    /// <summary>A map lookup result is dereferenced on a path that has not checked it for null.</summary>
    public const string PossibleNullDereference = "NBPF1001";

    /// <summary>A ring buffer record that is reserved and not submitted or discarded on every path.</summary>
    public const string UnreleasedRecord = "NBPF1002";

    /// <summary>A <c>Packet.RefAt</c> that no <c>Has</c> (or successful <c>TryRead</c>) on every path to it covers.</summary>
    public const string UncheckedRefAt = "NBPF1003";

    /// <summary>A read or write of packet memory through a pointer that no comparison with <c>DataEnd</c> on every path has proved to be inside the packet.</summary>
    public const string UncheckedPacketAccess = "NBPF1004";

    /// <summary>Arithmetic on a packet pointer that the verifier refuses: moving <c>DataEnd</c>, or by a value with no bound.</summary>
    public const string BadPacketArithmetic = "NBPF1005";

    /// <summary>A packet pointer or cursor used after a helper that may move the packet.</summary>
    public const string StalePacketPointer = "NBPF1006";

    /// <summary><c>new</c> of a class, an array, or boxing: BPF has no heap.</summary>
    public const string Allocation = "NBPF2001";

    /// <summary>Floating-point types and operations: BPF has no floating-point instructions.</summary>
    public const string FloatingPoint = "NBPF2002";

    /// <summary><c>throw</c>, <c>try</c>, and checked arithmetic: BPF cannot unwind.</summary>
    public const string ExceptionHandling = "NBPF2003";

    /// <summary>Virtual and interface calls, delegates and function pointers: the callee must be known at compile time.</summary>
    public const string IndirectCall = "NBPF2004";

    /// <summary>A call to a method that is not on the allowlist (the framework, programs, or generic or instance methods of user types).</summary>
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

    /// <summary>A field that cannot be what it says as global data: a type it cannot hold, <c>[ThreadStatic]</c>, or a map's attribute on a field that is not a map.</summary>
    public const string UnsupportedGlobal = "NBPF3003";

    /// <summary>An assembly with BPF objects that was built without optimizations: only Release IL is read.</summary>
    public const string UnoptimizedAssembly = "NBPF3005";

    /// <summary>A warning: a program declares parameters for a kernel function the compiler does not know, so they are not checked.</summary>
    public const string UnknownKernelFunction = "NBPF3006";

    /// <summary>Two BPF objects whose classes have one name, so both would be written to one object file.</summary>
    public const string DuplicateObjectName = "NBPF3007";

    /// <summary>A <c>[BpfObject]</c> class that is not static, so its programs, maps and globals need not be.</summary>
    public const string NonStaticObject = "NBPF3008";

    /// <summary>
    /// A name or method that does not say which thing is meant: two programs of one name, a method with two program attributes, or a program, map or global
    /// with the name of a kernel function the object calls.
    /// </summary>
    public const string AmbiguousName = "NBPF3009";

    /// <summary>A static auto-property in a <c>[BpfObject]</c> class: a map or global is a field.</summary>
    public const string StaticProperty = "NBPF3010";

    /// <summary>Signed division or remainder, which needs ISA v4 (kernel 6.6): v3 has only unsigned.</summary>
    public const string SignedDivision = "NBPF4001";

    /// <summary>A helper the backend has no lowering for: it is in the kernel's table but its arguments are not yet expressible.</summary>
    public const string UnknownHelper = "NBPF4002";

    /// <summary>Something the backend cannot lower: a map key that is not an integer, a copy too large.</summary>
    public const string BackendLimit = "NBPF4003";

    /// <summary>A helper added in a release newer than the kernel the object targets.</summary>
    public const string HelperTooNew = "NBPF5001";

    /// <summary>A helper the kernels measured do not let this program type call, or a delete from a socket map the target kernel does not let it make.</summary>
    public const string HelperWrongProgramType = "NBPF5002";

    /// <summary>A helper the program type may call only from a release newer than the target.</summary>
    public const string HelperNeedsNewerKernel = "NBPF5003";

    /// <summary>A warning: a helper is given a structure's size that the target kernel, older than the release that made the structure larger, does not take.</summary>
    public const string HelperStructureTooNew = "NBPF5004";

    /// <summary>A warning: the program does what the verifier of a release newer than the target refuses, so it loads on its target and not there.</summary>
    public const string RefusedByNewerKernels = "NBPF5005";

    /// <summary>A loop whose iterations the compiler cannot bound, so the verifier would have to walk them all.</summary>
    public const string UnboundedLoop = "NBPF6001";

    /// <summary>Loops that run so many iterations that the verifier would give up before the end.</summary>
    public const string LoopTooLarge = "NBPF6002";

    // NBPF7xxx are the kernel's own refusals, translated from the verifier's log to the C# line (M12). They come
    // from `verify`, not from compiling, so no negative fixture marks them; VerifierDiagnosticsTests runs real
    // refusals through the translation instead.

    /// <summary>A refusal with no advice of its own: the verifier's reason, at the C# line.</summary>
    public const string VerifierRefused = VerifierCodes.Refused;

    /// <summary>A helper this kernel, or this program type on it, does not have.</summary>
    public const string VerifierHelper = VerifierCodes.Helper;

    /// <summary>A loop the verifier could not finish: infinite, or more work than its budget.</summary>
    public const string VerifierLoop = VerifierCodes.Loop;

    /// <summary>A helper only a GPL-licensed program may call.</summary>
    public const string VerifierLicense = VerifierCodes.License;

    /// <summary>The stack: too deep, or accessed out of range.</summary>
    public const string VerifierStack = VerifierCodes.Stack;

    /// <summary>A pointer that may be null is dereferenced.</summary>
    public const string VerifierNull = VerifierCodes.Null;

    /// <summary>A kernel reference (a ring buffer record, a looked-up socket) not released before the program ends.</summary>
    public const string VerifierReference = VerifierCodes.Reference;

    /// <summary>A read of the program's context the kernel does not allow.</summary>
    public const string VerifierContext = VerifierCodes.Context;

    /// <summary>A value used before anything set it.</summary>
    public const string VerifierUninitialized = VerifierCodes.Uninitialized;

    /// <summary>A packet access the verifier could not prove inside the packet.</summary>
    public const string VerifierPacket = VerifierCodes.Packet;
}

/// <summary>Collects diagnostics for one compilation.</summary>
public sealed class DiagnosticBag : IEnumerable<Diagnostic>
{
    private readonly List<Diagnostic> _items = [];

    public bool HasErrors => _items.Any(d => d.Severity == DiagnosticSeverity.Error);

    public int Count => _items.Count;

    public void Error(string code, string message, SourceLocation? location, string? member = null) =>
        Add(new Diagnostic(DiagnosticSeverity.Error, code, message, location) { Member = member });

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
        body.SourceAt(offset) is { } point ? Of(point) : null;

    internal static SourceLocation Of(IL.SequencePointInfo point) =>
        new(point.Document, point.StartLine, point.StartColumn) { EndLine = point.EndLine, EndColumn = point.EndColumn };
}
