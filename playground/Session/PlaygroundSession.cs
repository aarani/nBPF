using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using Nbpf.Compiler;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using RoslynSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Nbpf.Playground;

/// <summary>
/// The playground's workspace, the two projects an nBPF application is: <c>Kernel/</c>, whose <c>[BpfObject]</c> classes are compiled to objects, and
/// <c>Host/</c>, which references it and gets a typed skeleton class for each object from <c>Nbpf.SourceGen</c>, as a build with <c>Nbpf.Core.targets</c> does.
/// </summary>
public sealed partial class PlaygroundSession
{
    private const string KernelAssembly = "Kernel";

    private readonly string _references;
    private readonly string _work;
    private readonly Dictionary<string, DocumentId> _documents = new(StringComparer.Ordinal);
    private readonly ProjectId _kernel = ProjectId.CreateNewId();
    private ProjectId? _host;
    private Solution _solution;
    private readonly Dictionary<string, (DocumentId Id, string Hash)> _objects = new(StringComparer.Ordinal);
    private DocumentId? _hostConfig;

    /// <param name="referenceDirectory">
    /// The assemblies the projects see: the framework's reference assemblies (<c>System.*.dll</c>), Nbpf's own, and beside any of them an <c>.xml</c> file of documentation.
    /// </param>
    /// <param name="workDirectory">A directory the session writes the sources, the kernel assembly and the objects to.</param>
    /// <param name="files">The workspace's files by path, <c>Kernel/…</c> and <c>Host/…</c>.</param>
    public PlaygroundSession(string referenceDirectory, string workDirectory, IReadOnlyDictionary<string, string> files)
    {
        _references = Path.GetFullPath(referenceDirectory);
        _work = Path.GetFullPath(workDirectory);
        Directory.CreateDirectory(Path.Combine(_work, "Kernel"));
        Directory.CreateDirectory(Path.Combine(_work, "Host"));

        var references = Directory.GetFiles(_references, "*.dll").Order(StringComparer.Ordinal).Select(Reference).ToList();
        // A program sees what a kernel project of a real application sees: the framework and the authoring surface, not the loader.
        var kernelReferences = references.Where(r => Name(r).StartsWith("System", StringComparison.Ordinal) || Name(r).StartsWith("Nbpf.Kernel", StringComparison.Ordinal));

        var workspace = new AdhocWorkspace(MefHostServices.Create(MefHostServices.DefaultAssemblies));
        _solution = workspace.CurrentSolution.AddProject(Info(_kernel, KernelAssembly, OutputKind.DynamicallyLinkedLibrary, kernelReferences));
        if (files.Keys.Any(p => p.StartsWith("Host/", StringComparison.Ordinal)))
        {
            _host = ProjectId.CreateNewId();
            _solution = _solution.AddProject(Info(_host, "Host", OutputKind.ConsoleApplication, references))
                .AddProjectReference(_host, new ProjectReference(_kernel))
                .AddAnalyzerReference(_host, new SkeletonReference());
            // What the SDK's ImplicitUsings writes for a console application.
            _solution = _solution.AddDocument(DocumentId.CreateNewId(_host), "GlobalUsings.g.cs", SourceText.From(
                "global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; global using System.Threading; global using System.Threading.Tasks;", Encoding.UTF8));
        }

        foreach (var (path, text) in files)
        {
            var project = path.StartsWith("Host/", StringComparison.Ordinal) ? _host! : _kernel;
            var id = DocumentId.CreateNewId(project);
            _documents.Add(path, id);
            _solution = _solution.AddDocument(id, Path.GetFileName(path), SourceText.From(text, Encoding.UTF8), filePath: FullPath(path));
        }
    }

    private static string Name(PortableExecutableReference reference) => Path.GetFileNameWithoutExtension(reference.FilePath!);

    private static PortableExecutableReference Reference(string path)
    {
        var xml = Path.ChangeExtension(path, ".xml");
        return MetadataReference.CreateFromImage(File.ReadAllBytes(path), documentation: File.Exists(xml) ? XmlDocumentationProvider.CreateFromBytes(File.ReadAllBytes(xml)) : null, filePath: path);
    }

    private static ProjectInfo Info(ProjectId id, string name, OutputKind kind, IEnumerable<MetadataReference> references) =>
        ProjectInfo.Create(id, VersionStamp.Create(), name, name, LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(kind, optimizationLevel: OptimizationLevel.Release, allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable, concurrentBuild: false)
                // A map is a field with no initializer: the nBPF compiler gives it its meaning.
                .WithSpecificDiagnosticOptions([new("CS0649", ReportDiagnostic.Suppress), new("CS8618", ReportDiagnostic.Suppress)]),
            parseOptions: new CSharpParseOptions(LanguageVersion.Latest), metadataReferences: references);

    private string FullPath(string path) => Path.Combine(_work, path).Replace('\\', '/');

    private string RelativePath(string full) => Path.GetRelativePath(_work, full).Replace('\\', '/');

    /// <summary>The new text of a file of the workspace.</summary>
    public void Update(string path, string text) => _solution = _solution.WithDocumentText(_documents[path], SourceText.From(text, Encoding.UTF8));

    private Document Document(string path) => _solution.GetDocument(_documents[path])!;

    /// <summary>
    /// Builds the workspace as <c>dotnet build</c> would: the kernel project with the C# compiler and then nBPF's, and the host project against the objects that made.
    /// </summary>
    public async Task<CheckResult> CheckAsync()
    {
        var problems = new List<Problem>();
        var instructions = new Dictionary<string, string>(StringComparer.Ordinal);
        var kernel = (await _solution.GetProject(_kernel)!.GetCompilationAsync())!;
        var errors = Add(problems, kernel.GetDiagnostics());
        // With C# errors there is nothing to compile: the host keeps the skeletons of the last kernel that built, as an editor does.
        if (!errors)
            CompileKernel(kernel, problems, instructions);
        if (_host is not null)
            Add(problems, (await _solution.GetProject(_host)!.GetCompilationAsync())!.GetDiagnostics());
        return new CheckResult(problems, instructions);
    }

    private bool Add(List<Problem> problems, IEnumerable<Microsoft.CodeAnalysis.Diagnostic> diagnostics)
    {
        var errors = false;
        foreach (var diagnostic in diagnostics.Where(d => d.Severity >= RoslynSeverity.Warning && !d.IsSuppressed))
        {
            errors |= diagnostic.Severity == RoslynSeverity.Error;
            var span = diagnostic.Location.GetLineSpan();
            if (!diagnostic.Location.IsInSource || !_documents.ContainsKey(RelativePath(span.Path)))
                continue;
            problems.Add(new Problem(RelativePath(span.Path), ToRange(span.Span), diagnostic.Severity == RoslynSeverity.Error ? "error" : "warning",
                diagnostic.Id, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return errors;
    }

    private static Range ToRange(LinePositionSpan span) => new(span.Start.Line, span.Start.Character, span.End.Line, span.End.Character);

    private void CompileKernel(Compilation kernel, List<Problem> problems, Dictionary<string, string> instructions)
    {
        var assembly = Path.Combine(_work, KernelAssembly + ".dll");
        using (var pe = File.Create(assembly))
        using (var pdb = File.Create(Path.ChangeExtension(assembly, ".pdb")))
        {
            if (!kernel.Emit(pe, pdb, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb)).Success)
                return;
        }

        // The object's line information quotes the source from the files the PDB names.
        foreach (var path in _documents.Keys.Where(p => p.StartsWith("Kernel/", StringComparison.Ordinal)))
            File.WriteAllText(FullPath(path), Document(path).GetTextAsync().Result.ToString());

        var diagnostics = new DiagnosticBag();
        var objects = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using (var set = new AssemblySet())
        {
            set.AddSearchDirectory(_references);
            var models = ObjectModelReader.Read(set.Open(assembly), diagnostics);
            BpfCompiler.CheckObjectNames(models, diagnostics);
            foreach (var model in models)
            {
                var result = BpfCompiler.Compile(model, diagnostics);
                if (result.Code is { } code)
                {
                    var text = new StringWriter();
                    Disassembler.Write(code, text, withLines: true);
                    instructions[model.Name] = text.ToString().TrimStart('\r', '\n');
                }

                if (result.ObjectFile is { } bytes)
                    objects[BpfCompiler.FileName(model)] = bytes;
            }
        }

        foreach (var diagnostic in diagnostics)
            problems.Add(ToProblem(diagnostic, kernel));
        if (!diagnostics.HasErrors)
            UpdateSkeletons(objects);
    }

    /// <summary>A diagnostic of the nBPF compiler where the editor can show it: at its statement, or at the declaration it names.</summary>
    private Problem ToProblem(Compiler.Diagnostic diagnostic, Compilation kernel)
    {
        var severity = diagnostic.Severity == Compiler.DiagnosticSeverity.Error ? "error" : "warning";
        if (diagnostic.Location is { } at)
            return new Problem(RelativePath(at.File), new Range(at.Line - 1, at.Column - 1, Math.Max(at.EndLine, at.Line) - 1, at.EndLine > 0 ? at.EndColumn - 1 : at.Column),
                severity, diagnostic.Code, diagnostic.Message);

        if (diagnostic.Member is { } member && Find(kernel, member) is { } location)
            return new Problem(RelativePath(location.GetLineSpan().Path), ToRange(location.GetLineSpan().Span), severity, diagnostic.Code, diagnostic.Message);

        var first = _documents.Keys.Where(p => p.StartsWith("Kernel/", StringComparison.Ordinal)).Order(StringComparer.Ordinal).First();
        return new Problem(first, new Range(0, 0, 0, 1), severity, diagnostic.Code, diagnostic.Message);
    }

    /// <summary>Where a type, or <c>Type.Member</c>, by its metadata name is declared.</summary>
    private static Location? Find(Compilation compilation, string name)
    {
        if (compilation.GetTypeByMetadataName(name) is { } type)
            return type.Locations.FirstOrDefault(l => l.IsInSource);
        var dot = name.LastIndexOf('.');
        return dot < 0 ? null : compilation.GetTypeByMetadataName(name[..dot])?.GetMembers(name[(dot + 1)..]).FirstOrDefault()?.Locations.FirstOrDefault(l => l.IsInSource);
    }

    /// <summary>Hands the objects to the host project's generator as a build does: additional files, each with the assembly it was compiled from.</summary>
    private void UpdateSkeletons(Dictionary<string, byte[]> objects)
    {
        if (_host is null)
            return;

        foreach (var gone in _objects.Keys.Except(objects.Keys).ToList())
        {
            _solution = _solution.RemoveAdditionalDocument(_objects[gone].Id);
            _objects.Remove(gone);
        }

        foreach (var (name, bytes) in objects)
        {
            var path = FullPath(name);
            var hash = Convert.ToHexString(SHA256.HashData(bytes));
            var known = _objects.TryGetValue(name, out var old);
            if (known && old.Hash == hash)
                continue;

            File.WriteAllBytes(path, bytes);
            // The generator reads the file; the document's text is its hash, so that a changed object is a changed document and is read again.
            var id = known ? old.Id : DocumentId.CreateNewId(_host);
            _solution = known
                ? _solution.WithAdditionalDocumentText(id, SourceText.From(hash))
                : _solution.AddAdditionalDocument(DocumentInfo.Create(id, name, filePath: path, loader: TextLoader.From(TextAndVersion.Create(SourceText.From(hash), VersionStamp.Create()))));
            _objects[name] = (id, hash);
        }

        // The build properties and item metadata the generator asks for, which MSBuild writes to a global config too.
        var config = new StringBuilder("is_global = true\nbuild_property.RootNamespace = Host\n");
        foreach (var name in _objects.Keys.Order(StringComparer.Ordinal))
            config.Append($"\n[{FullPath(name)}]\nbuild_metadata.AdditionalFiles.NbpfAssembly = {KernelAssembly}\n");
        var text = SourceText.From(config.ToString(), Encoding.UTF8);
        if (_hostConfig is { } existing)
        {
            _solution = _solution.WithAnalyzerConfigDocumentText(existing, text);
            return;
        }

        _hostConfig = DocumentId.CreateNewId(_host);
        _solution = _solution.AddAnalyzerConfigDocuments([DocumentInfo.Create(_hostConfig, ".globalconfig", filePath: FullPath("Host/.globalconfig"),
            loader: TextLoader.From(TextAndVersion.Create(text, VersionStamp.Create())))]);
    }

    /// <summary>The skeleton generator as a workspace takes one; MSBuild would load it from the package's analyzers folder.</summary>
    private sealed class SkeletonReference : AnalyzerReference
    {
        public override string? FullPath => null;

        public override object Id => typeof(Nbpf.SourceGen.SkeletonGenerator);

        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzers(string language) => [];

        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzersForAllLanguages() => [];

        // One instance: the workspace looks a generator up by the object it was handed.
        private readonly ImmutableArray<ISourceGenerator> _generators = [new Nbpf.SourceGen.SkeletonGenerator().AsSourceGenerator()];

        public override ImmutableArray<ISourceGenerator> GetGenerators(string language) => _generators;
    }
}
