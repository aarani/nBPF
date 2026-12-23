namespace Nbpf.Playground;

// What goes to and from the editor. Paths are the workspace's ("Kernel/Counter.cs"); lines and characters are counted from zero, as VS Code counts them.

public sealed record Range(int Line, int Character, int EndLine, int EndCharacter);

public sealed record Problem(string Path, Range Range, string Severity, string Code, string Message);

/// <summary>What a check found: the problems of every file, and each compiled object's instructions as the <c>asm</c> command prints them.</summary>
public sealed record CheckResult(IReadOnlyList<Problem> Problems, IReadOnlyDictionary<string, string> Objects);

public sealed record Suggestion(string Label, string Kind, string SortText);

/// <summary>
/// The completions at a position. <see cref="List"/> names this list when the documentation of one of its items is asked for. <see cref="Incomplete"/> when
/// the list was cut, so the editor asks again as more is typed.
/// </summary>
public sealed record Suggestions(int List, IReadOnlyList<Suggestion> Items, bool Incomplete);

public sealed record Hover(string Signature, string Documentation);

public sealed record Signature(string Label, IReadOnlyList<string> Parameters, string Documentation);

public sealed record SignatureHelp(IReadOnlyList<Signature> Signatures, int ActiveSignature, int ActiveParameter);
