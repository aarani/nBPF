using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using Nbpf.Compiler;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;

namespace Nbpf.Live;

using Diagnostic = Nbpf.Compiler.Diagnostic;
using DiagnosticSeverity = Nbpf.Compiler.DiagnosticSeverity;

/// <summary>One object of a program project, by its class's name: the file a build would write, and what it disassembles to, each null when not made.</summary>
internal sealed record LiveObject(string Name, byte[]? ObjectFile, string? Listing);

/// <summary>
/// What the compiler makes of a program project as it is: what a build of it would report, and its objects. <paramref name="Errors"/> are the C# compiler's, when
/// the project's assembly could not be written, and there is nothing else then.
/// </summary>
internal sealed record LiveBuild(IReadOnlyList<Diagnostic> Diagnostics, IReadOnlyList<LiveObject> Objects, ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> Errors);

/// <summary>
/// The compiler over a Roslyn compilation, which is what an editor has of a program project: emitted in memory as a build emits it (optimized), and compiled by
/// <see cref="BpfCompiler.CompileAll"/>, which is what a build runs. An editor asks on every edit, so what an object came to is kept by its
/// <see cref="ObjectSource.Fingerprint"/>: nothing is emitted while no object's changed, and only those that did are compiled again.
/// </summary>
internal static class LiveCompiler
{
    /// <summary>How many objects have been compiled, and assemblies emitted, since the process started: what the tests of what is kept count.</summary>
    internal static long Compiled, Emitted;

    // Kept by fingerprint. An editor that has gone through more states than this starts again, which costs one compilation of each object.
    private const int Kept = 512;

    /// <summary>A diagnostic as it is kept: in which declaration of its object it is, and on which lines of that, so that it stays on its statement when the declaration moves.</summary>
    private sealed record Placed(Diagnostic Diagnostic, int Declaration, int Line, int EndLine);

    private sealed record KeptObject(IReadOnlyList<Placed> FrontEnd, IReadOnlyList<Placed> BackEnd, byte[]? ObjectFile);

    private sealed record KeptBuild(IReadOnlyList<Placed> Diagnostics, IReadOnlyList<LiveObject> Objects);

    private static readonly ConcurrentDictionary<string, KeptObject> Objects = new();
    private static readonly ConcurrentDictionary<string, KeptBuild> Builds = new();

    // The fingerprints of a compilation do not change, and an editor asks about one compilation many times.
    private static readonly ConditionalWeakTable<Compilation, Lazy<IReadOnlyList<ObjectSource>>> Sources = new();

    // The shapes of a compilation, asked for again with it: a project that cannot be written just now is not emitted again until it changes.
    private static readonly ConditionalWeakTable<Compilation, IReadOnlyList<LiveObject>> Shaped = new();

    private sealed record Image(byte[] Assembly, byte[] Symbols);

    private static readonly ConditionalWeakTable<Compilation, Image> Images = new();

    internal static IReadOnlyList<ObjectSource> SourcesOf(CSharpCompilation compilation, CancellationToken token)
    {
        if (Sources.TryGetValue(compilation, out var known))
            return known.Value;
        var sources = ObjectSource.Classes(compilation).Select(program => ObjectSource.Of(compilation, program, token)).ToList();
        return Sources.GetValue(compilation, _ => new Lazy<IReadOnlyList<ObjectSource>>(sources)).Value;
    }

    /// <summary>
    /// What a build of the project would report and write, with these options; null when it has no <c>[BpfObject]</c> class. With <c>listing</c>, each object is
    /// disassembled too, with the C# line of each instruction, which takes compiling every object again: nothing kept is used or kept, and a project with no
    /// program is emitted all the same, for what only that finds wrong with it.
    /// </summary>
    internal static LiveBuild? Build(CSharpCompilation compilation, CompilerOptions options, CancellationToken token, bool listing = false)
    {
        var sources = SourcesOf(compilation, token);
        var strays = ObjectSource.Strays(compilation).Select(s => s.ToDisplayString()).Order(StringComparer.Ordinal).ToList();
        if (sources.Count == 0 && strays.Count == 0 && !listing)
            return null;

        var declarations = sources.OrderBy(s => s.Class.ToDisplayString(), StringComparer.Ordinal).SelectMany(s => s.Declarations).ToList();
        var key = Key(options) + string.Concat(sources.Select(s => s.Fingerprint).Order(StringComparer.Ordinal)) + string.Join(" ", strays);
        if (!listing && Builds.TryGetValue(key, out var kept))
            return new LiveBuild(kept.Diagnostics.Select(d => Back(d, declarations)).ToList(), kept.Objects, []);

        var errors = ImmutableArray<Microsoft.CodeAnalysis.Diagnostic>.Empty;
        if (Emit(compilation, token, e => errors = e) is not { } image)
            return new LiveBuild([], [], errors);
        using var set = Open(compilation, image, token, out var assembly);
        if (assembly is null)
            return new LiveBuild([], [], errors);

        var diagnostics = new DiagnosticBag();
        var listings = new Dictionary<string, string>(StringComparer.Ordinal);
        var results = BpfCompiler.CompileAll(assembly, diagnostics, options, compile: model =>
        {
            token.ThrowIfCancellationRequested();
            var source = Source(sources, model);
            var objectKey = Key(options) + source?.Fingerprint;
            if (!listing && source is not null && Objects.TryGetValue(objectKey, out var known))
                return new IsolatedCompilation(known.FrontEnd.Select(d => Back(d, source.Declarations)).ToList(), known.BackEnd.Select(d => Back(d, source.Declarations)).ToList(),
                    new ObjectCompilation(model, null, known.ObjectFile));

            var isolated = CompileAlone(model, options);
            if (listing && isolated.Result.Code is { } code)
            {
                var text = new StringWriter();
                Disassembler.Write(code, text, withLines: true);
                listings[model.Name] = text.ToString().TrimStart('\r', '\n');
            }
            else if (source is not null)
                Keep(Objects, objectKey, new KeptObject(isolated.FrontEnd.Select(d => Place(d, source.Declarations)).ToList(),
                    isolated.BackEnd.Select(d => Place(d, source.Declarations)).ToList(), isolated.Result.ObjectFile));
            return isolated;
        });

        var objects = results.Select(r => new LiveObject(Name(r.Model), r.ObjectFile, listings.TryGetValue(r.Model.Name, out var text) ? text : null)).ToList();
        var build = new LiveBuild(diagnostics.ToList(), objects, []);
        if (!listing)
            Keep(Builds, key, new KeptBuild(build.Diagnostics.Select(d => Place(d, declarations)).ToList(), objects));
        return build;
    }

    /// <summary>
    /// The objects of the project as a host's skeleton classes need them, which is their shapes: each compiled on its own with nothing checked, from the project as
    /// it is, or when that does not compile, from its declarations with the bodies stubbed. One that neither gives has no object file here.
    /// </summary>
    internal static IReadOnlyList<LiveObject> Shapes(CSharpCompilation compilation, CancellationToken token)
    {
        var options = new CompilerOptions
        {
            TargetKernel = new KernelVersion(int.MaxValue, 0), CheckHelpers = false, CheckLoopBounds = false, CheckPacketBounds = false,
        };
        if (Shaped.TryGetValue(compilation, out var shaped))
            return shaped;
        var sources = SourcesOf(compilation, token);
        var made = new Dictionary<ObjectSource, byte[]?>();
        foreach (var source in sources)
            if (Objects.TryGetValue("shape " + source.Fingerprint, out var known))
                made[source] = known.ObjectFile;

        // Whether the project was written, so that having no object of one of its classes is that class's own doing.
        bool CompileMissing(CSharpCompilation from)
        {
            if (Emit(from, token) is not { } image)
                return false;
            using var set = Open(from, image, token, out var assembly);
            if (assembly is null)
                return false;
            var diagnostics = new DiagnosticBag();
            foreach (var model in ObjectModelReader.Read(assembly, diagnostics))
            {
                token.ThrowIfCancellationRequested();
                if (Source(sources, model) is { } source && !(made.TryGetValue(source, out var bytes) && bytes is not null))
                    made[source] = CompileAlone(model, options).Result.ObjectFile;
            }
            return true;
        }

        bool Missing() => sources.Any(s => !(made.TryGetValue(s, out var bytes) && bytes is not null));

        if (sources.Any(s => !made.ContainsKey(s)))
        {
            CompileMissing(compilation);
            var written = Missing() && CompileMissing(Stubs.Of(compilation, token));
            foreach (var source in sources)
                if (made.TryGetValue(source, out var bytes) && (bytes is not null || written))
                    Keep(Objects, "shape " + source.Fingerprint, new KeptObject([], [], bytes));
        }

        return Shaped.GetValue(compilation, _ => sources.Select(s => new LiveObject(s.Name, made.TryGetValue(s, out var bytes) ? bytes : null, null)).ToList());
    }

    /// <summary>
    /// Where in the compilation to show a diagnostic: at its statement, or at the declaration it names; <see cref="Location.None"/> when it says neither.
    /// </summary>
    internal static Location Locate(Compilation compilation, Diagnostic diagnostic)
    {
        if (diagnostic.Location is { } at)
        {
            var tree = compilation.SyntaxTrees.FirstOrDefault(t => t.FilePath == at.File);
            if (tree is null)
                return Location.None;
            var lines = tree.GetText().Lines;
            TextSpan Span(int line, int column, int endLine, int endColumn)
            {
                var from = Math.Min(Math.Max(line, 1), lines.Count) - 1;
                var start = Math.Min(lines[from].Start + Math.Max(column - 1, 0), lines[from].End);
                var to = Math.Min(Math.Max(endLine, line), lines.Count) - 1;
                var end = endLine > 0 ? Math.Min(lines[to].Start + Math.Max(endColumn - 1, 0), lines[to].End) : lines[from].End;
                return TextSpan.FromBounds(start, Math.Max(start, end));
            }
            return Location.Create(tree, Span(at.Line, at.Column, at.EndLine, at.EndColumn));
        }

        if (diagnostic.Member is not { } member)
            return Location.None;
        ISymbol? symbol = compilation.GetTypeByMetadataName(member);
        if (symbol is null && member.LastIndexOf('.') is var dot and >= 0)
            symbol = compilation.GetTypeByMetadataName(member[..dot])?.GetMembers(member[(dot + 1)..]).FirstOrDefault();
        return symbol?.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None;
    }

    private static string Key(CompilerOptions options) =>
        $"{options.TargetKernel} {options.CheckHelpers} {options.CheckLoopBounds} {options.CheckPacketBounds} ";

    private static string Name(BpfObjectModel model) => BpfCompiler.FileName(model)[..^".bpf.o".Length];

    // A model's full name joins nested types with '+', where a symbol's name has dots.
    private static ObjectSource? Source(IReadOnlyList<ObjectSource> sources, BpfObjectModel model) =>
        sources.FirstOrDefault(s => s.Class.ToDisplayString() == model.Name.Replace('+', '.'));

    private static IsolatedCompilation CompileAlone(BpfObjectModel model, CompilerOptions options)
    {
        Interlocked.Increment(ref Compiled);
        var time = Stopwatch.StartNew();
        var compiled = BpfCompiler.CompileAlone(model, options);
        Log($"compiled {model.Name} in {time.Elapsed.TotalMilliseconds:F0} ms");
        return compiled;
    }

    // What was compiled and emitted, and how long each took, appended to the file NBPF_LIVE_LOG names: how eng/editor-smoke.cs sees what an editor's host runs,
    // and how to see why an editor is slow. Nothing is written without it.
    private static readonly string? LogPath = Environment.GetEnvironmentVariable("NBPF_LIVE_LOG");

    private static void Log(string line)
    {
        if (string.IsNullOrEmpty(LogPath))
            return;
        lock (Objects)
        {
            try
            {
                File.AppendAllText(LogPath, line + "\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A log that cannot be written is no reason to show the editor nothing.
            }
        }
    }

    private static void Keep<T>(ConcurrentDictionary<string, T> kept, string key, T value)
    {
        if (kept.Count >= Kept)
            kept.Clear();
        kept[key] = value;
    }

    private static Placed Place(Diagnostic diagnostic, IReadOnlyList<Declaration> declarations)
    {
        if (diagnostic.Location is { } at)
            for (var i = 0; i < declarations.Count; i++)
                if (declarations[i] is var d && d.Path == at.File && at.Line >= d.FirstLine && at.Line <= d.LastLine)
                    return new Placed(diagnostic, i, at.Line - d.FirstLine, at.EndLine > 0 ? at.EndLine - d.FirstLine : -1);
        return new Placed(diagnostic, -1, 0, 0);
    }

    private static Diagnostic Back(Placed placed, IReadOnlyList<Declaration> declarations)
    {
        if (placed.Declaration < 0 || placed.Declaration >= declarations.Count || placed.Diagnostic.Location is not { } at)
            return placed.Diagnostic;
        var declaration = declarations[placed.Declaration];
        return placed.Diagnostic with
        {
            Location = at with
            {
                File = declaration.Path, Line = declaration.FirstLine + placed.Line, EndLine = placed.EndLine >= 0 ? declaration.FirstLine + placed.EndLine : 0,
            },
        };
    }

    // ------------------------------------------------------------ the assemblies in memory

    /// <summary>The project's assembly as a build makes a program's (optimized), with its PDB; null when its C# does not compile, with what is wrong given to <paramref name="failed"/>.</summary>
    private static Image? Emit(CSharpCompilation compilation, CancellationToken token, Action<ImmutableArray<Microsoft.CodeAnalysis.Diagnostic>>? failed = null)
    {
        if (Images.TryGetValue(compilation, out var known))
            return known;
        var optimized = compilation.WithOptions(compilation.Options.WithOptimizationLevel(OptimizationLevel.Release));
        var assembly = new MemoryStream();
        var symbols = new MemoryStream();
        Interlocked.Increment(ref Emitted);
        var time = Stopwatch.StartNew();
        var result = optimized.Emit(assembly, symbols, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb), cancellationToken: token);
        Log($"emitted {compilation.AssemblyName} in {time.Elapsed.TotalMilliseconds:F0} ms");
        if (!result.Success)
        {
            failed?.Invoke(result.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).ToImmutableArray());
            return null;
        }
        return Images.GetValue(compilation, _ => new Image(assembly.ToArray(), symbols.ToArray()));
    }

    /// <summary>
    /// The set the compiler reads (docs/compiler/editor-diagnostics-and-live-skeletons.md): the project's assembly and the live projects it references, emitted in memory, with their source text from the
    /// compilations; and of the assemblies that are references, the files the compilation names, which are the one thing read from disk, since Roslyn gives a
    /// reference's metadata and not the bodies of its methods. No folder is searched. The framework's references are left out, as a build leaves them out: those
    /// beside <c>System.Runtime</c>, but for Nbpf's own (the playground keeps all its references in one folder).
    /// </summary>
    private static AssemblySet Open(Compilation compilation, Image image, CancellationToken token, out LoadedAssembly? assembly)
    {
        var projects = new List<CSharpCompilation>();
        var files = new List<string>();
        var seen = new HashSet<Compilation>();

        void References(Compilation from)
        {
            foreach (var reference in from.References)
            {
                if (reference is CompilationReference { Compilation: CSharpCompilation project } && seen.Add(project))
                {
                    projects.Add(project);
                    References(project);
                }
                else if (reference is PortableExecutableReference { FilePath: { Length: > 0 } path })
                    files.Add(path);
            }
        }

        References(compilation);
        var trees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal);
        foreach (var tree in projects.Prepend((CSharpCompilation)compilation).SelectMany(c => c.SyntaxTrees))
            trees[tree.FilePath] = tree;
        var set = new AssemblySet
        {
            Sources = path => trees.TryGetValue(path, out var tree) ? tree.GetText().Lines.Select(line => line.ToString()).ToArray() : null,
        };

        var framework = files.Where(path => Path.GetFileName(path) == "System.Runtime.dll").Select(Path.GetDirectoryName).ToHashSet(StringComparer.Ordinal);
        foreach (var path in files)
            if (Path.GetFileName(path).StartsWith("Nbpf.", StringComparison.Ordinal) || !framework.Contains(Path.GetDirectoryName(path)))
                set.AddReference(path);

        var complete = true;
        foreach (var project in projects)
            if (Emit(project, token) is { } built)
                set.Add(built.Assembly, built.Symbols);
            else
                complete = false;
        assembly = complete ? set.Add(image.Assembly, image.Symbols) : null;
        return set;
    }
}
