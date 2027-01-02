using System.Text.Json;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Projects;

/// <summary>A BPF object a project compiled from C#.</summary>
/// <param name="Path">The <c>.bpf.o</c> on the host.</param>
/// <param name="Target">The oldest kernel it must load on, its project's <c>NbpfTargetKernel</c>.</param>
/// <param name="Compiler">The compiler that wrote it, <c>Nbpf.Compiler.dll</c>, whose <c>verify</c> command loads it; null for the tool's own.</param>
internal sealed record ProgramObject(string Path, Version Target, string? Compiler);

/// <summary>A built test project.</summary>
/// <param name="Assembly">Its assembly on the host.</param>
/// <param name="Target">The newest target among the programs it references: on an older kernel they are not expected to load.</param>
/// <param name="TestingPlatform">Whether it is a Microsoft.Testing.Platform application, which runs itself, not a VSTest project.</param>
/// <param name="TrxReport">Whether such an application has the platform's TRX extension, and writes the report the counts are read from.</param>
/// <param name="Arguments">Such an application's <c>TestingPlatformCommandLineArguments</c>, which <c>dotnet test</c> gives it too.</param>
internal sealed record TestAssembly(string Name, string Assembly, Version Target, bool TestingPlatform, bool TrxReport = false, IReadOnlyList<string>? Arguments = null);

internal sealed record Workload(IReadOnlyList<ProgramObject> Programs, IReadOnlyList<TestAssembly> Tests)
{
    /// <summary>The target of the project as a whole: the newest of its programs', or the compiler's default.</summary>
    public Version Target => Programs.Select(p => p.Target).DefaultIfEmpty(KernelSelection.DefaultTarget).Max()!;
}

/// <summary>What MSBuild says of one project.</summary>
internal sealed record ProjectFacts(
    string Path,
    bool IsTest,
    bool IsTestingPlatform,
    string TargetPath,
    string TargetFramework,
    bool CompilesPrograms,
    IReadOnlyList<string> References,
    IReadOnlyList<string> Objects,
    string? Compiler,
    Version? TargetKernel,
    bool TrxReport = false,
    IReadOnlyList<string>? Arguments = null);

/// <summary>
/// Finds the projects of what was given (a project, a solution, a directory), builds them and asks MSBuild which compiled programs and which are tests, over
/// the projects they reference too.
/// </summary>
internal sealed class ProjectInspector(string configuration, Action<string> log)
{
    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj"];
    private static readonly string[] SolutionExtensions = [".sln", ".slnx"];

    public static bool IsProject(string path) => ProjectExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsSolution(string path) => SolutionExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>What to build for an input: the project or solution itself, a directory's solution when it has one, else every project under it.</summary>
    public static IReadOnlyList<string> Resolve(string input)
    {
        if (File.Exists(input))
        {
            return IsProject(input) || IsSolution(input)
                ? [Path.GetFullPath(input)]
                : throw new ToolException($"'{input}' is not a project, a solution, a directory or a test assembly.");
        }

        if (!Directory.Exists(input))
            throw new ToolException($"There is no '{input}'.");
        var solutions = Directory.GetFiles(input).Where(IsSolution).ToList();
        if (solutions.Count == 1)
            return [Path.GetFullPath(solutions[0])];

        var projects = new List<string>();
        Find(Path.GetFullPath(input), projects);
        return projects.Count > 0 ? projects : throw new ToolException($"There is no project under '{input}'.");

        static void Find(string directory, List<string> projects)
        {
            projects.AddRange(Directory.GetFiles(directory).Where(IsProject).Order(StringComparer.Ordinal));
            foreach (var child in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
            {
                if (Path.GetFileName(child) is not ("bin" or "obj" or "artifacts" or "node_modules" or ".git"))
                    Find(child, projects);
            }
        }
    }

    public async Task<Workload> LoadAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken = default)
    {
        var roots = new List<string>();
        foreach (var input in inputs.SelectMany(Resolve))
        {
            var relative = Path.GetRelativePath(Environment.CurrentDirectory, input);
            log($"building {(relative.StartsWith("..", StringComparison.Ordinal) ? input : relative)}");
            // NbpfVerify is what this tool does, and a build that verified would call it again. UseMicrosoftTestingPlatformRunner is xunit v3's: without it a
            // test project's executable takes xunit's own command line and not the platform's, which `dotnet test` gets past by a route of its own. It changes
            // no other framework, and xunit's VSTest runner still runs such an executable.
            var (exit, _, all) = await Dotnet.RunAsync(
                ["build", input, "-c", configuration, "-p:NbpfVerify=false", "-p:UseMicrosoftTestingPlatformRunner=true", "-nologo", "-v:q", "-clp:NoSummary"],
                cancellationToken);
            if (exit != 0)
                throw new ToolException($"Building {input} failed:\n{all.TrimEnd()}");
            if (IsSolution(input))
                roots.AddRange(await SolutionProjectsAsync(input, cancellationToken));
            else
                roots.Add(input);
        }

        var facts = new Dictionary<string, ProjectFacts>(StringComparer.Ordinal);
        var queue = new Queue<string>(roots);
        while (queue.Count > 0)
        {
            var project = Path.GetFullPath(queue.Dequeue());
            if (facts.ContainsKey(project))
                continue;
            var found = await InspectAsync(project, cancellationToken);
            facts.Add(project, found);
            foreach (var reference in found.References)
                queue.Enqueue(reference);
        }

        return Collect(facts, roots.Select(Path.GetFullPath).ToList());
    }

    /// <summary>The programs of every project looked at, and the tests of those that are test projects.</summary>
    internal static Workload Collect(IReadOnlyDictionary<string, ProjectFacts> facts, IReadOnlyList<string> roots)
    {
        var programs = new List<ProgramObject>();
        foreach (var project in facts.Values.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            var target = project.TargetKernel ?? KernelSelection.DefaultTarget;
            programs.AddRange(project.Objects.Select(o => new ProgramObject(o, target, project.Compiler)));
        }

        var tests = new List<TestAssembly>();
        foreach (var root in roots.Distinct(StringComparer.Ordinal))
        {
            var project = facts[root];
            if (!project.IsTest)
                continue;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>([root]);
            Version? target = null;
            while (queue.Count > 0)
            {
                var path = queue.Dequeue();
                if (!seen.Add(path) || !facts.TryGetValue(path, out var referenced))
                    continue;
                if (referenced.Objects.Count > 0)
                {
                    var wanted = referenced.TargetKernel ?? KernelSelection.DefaultTarget;
                    target = target is null || wanted > target ? wanted : target;
                }

                foreach (var reference in referenced.References)
                    queue.Enqueue(Path.GetFullPath(reference));
            }

            tests.Add(new TestAssembly(
                Path.GetFileNameWithoutExtension(root), project.TargetPath, target ?? new Version(0, 0), project.IsTestingPlatform, project.TrxReport, project.Arguments));
        }

        return new Workload(programs, tests);
    }

    private static async Task<IReadOnlyList<string>> SolutionProjectsAsync(string solution, CancellationToken cancellationToken)
    {
        var (exit, output, all) = await Dotnet.RunAsync(["sln", solution, "list"], cancellationToken);
        if (exit != 0)
            throw new ToolException($"Listing the projects of {solution} failed:\n{all.TrimEnd()}");
        var directory = Path.GetDirectoryName(solution)!;
        return [.. output.Split('\n', StringSplitOptions.TrimEntries)
            .Where(IsProject)
            .Select(p => Path.GetFullPath(Path.Combine(directory, p.Replace('\\', Path.DirectorySeparatorChar))))];
    }

    private async Task<ProjectFacts> InspectAsync(string project, CancellationToken cancellationToken)
    {
        string[] asked =
        [
            "IsTestProject", "IsTestingPlatformApplication", "TestingPlatformCommandLineArguments", "OutputType", "TargetPath", "TargetFramework",
            "TargetFrameworks", "NbpfEnabled",
        ];
        List<string> arguments = ["msbuild", project, "-nologo", $"-p:Configuration={configuration}"];
        arguments.AddRange(asked.Select(p => $"-getProperty:{p}"));
        arguments.Add("-getItem:ProjectReference");
        using var first = await QueryAsync(project, arguments, cancellationToken);

        // A project of several frameworks has no output of its own: its newest is the one the guest runs.
        var framework = Property(first, "TargetFramework");
        string? chosen = null;
        if (framework.Length == 0 && Property(first, "TargetFrameworks") is { Length: > 0 } frameworks)
        {
            chosen = Newest(frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                ?? throw new ToolException($"{project} targets {frameworks}, and the guest runs .NET {Registry.GuestImage.DotNetMajor}.");
            arguments.Add($"-p:TargetFramework={chosen}");
        }

        using var second = chosen is null ? null : await QueryAsync(project, arguments, cancellationToken);
        var properties = second ?? first;

        var references = new List<string>();
        if (properties.RootElement.TryGetProperty("Items", out var items) && items.TryGetProperty("ProjectReference", out var list))
        {
            foreach (var item in list.EnumerateArray())
            {
                // A reference that gives no assembly is one the build orders or analyzes with, not one the project runs.
                if (item.TryGetProperty("ReferenceOutputAssembly", out var referenced) && string.Equals(referenced.GetString(), "false", StringComparison.OrdinalIgnoreCase))
                    continue;
                references.Add(item.GetProperty("FullPath").GetString()!);
            }
        }

        var compiles = string.Equals(Property(properties, "NbpfEnabled"), "true", StringComparison.OrdinalIgnoreCase);
        IReadOnlyList<string> objects = [];
        string? compiler = null;
        Version? target = null;
        if (compiles)
        {
            List<string> query =
            [
                "msbuild", project, "-nologo", $"-p:Configuration={configuration}",
                "-t:NbpfGetObjects", "-getTargetResult:NbpfGetObjects", "-getProperty:NbpfCompilerPath", "-getProperty:NbpfTargetKernel",
            ];
            if (chosen is not null)
                query.Add($"-p:TargetFramework={chosen}");
            using var result = await QueryAsync(project, query, cancellationToken);
            objects = [.. result.RootElement.GetProperty("TargetResults").GetProperty("NbpfGetObjects").GetProperty("Items")
                .EnumerateArray().Select(i => i.GetProperty("Identity").GetString()!)];
            compiler = Property(result, "NbpfCompilerPath") is { Length: > 0 } path ? path : null;
            if (Property(result, "NbpfTargetKernel") is { Length: > 0 } text)
            {
                target = Version.TryParse(text, out var version)
                    ? version
                    : throw new ToolException($"{project}: NbpfTargetKernel is '{text}', not a kernel version such as 5.15.");
            }
        }

        var assembly = Property(properties, "TargetPath");
        var (isTest, testingPlatform) = Classify(
            IsTrue(Property(properties, "IsTestProject")),
            IsTrue(Property(properties, "IsTestingPlatformApplication")),
            Property(properties, "OutputType"),
            Beside(assembly, "testhost.dll"));

        return new ProjectFacts(
            project,
            isTest,
            testingPlatform,
            assembly,
            chosen ?? framework,
            compiles,
            references,
            objects,
            compiler,
            target,
            testingPlatform && Beside(assembly, TrxReportAssembly),
            testingPlatform ? SplitArguments(Property(properties, "TestingPlatformCommandLineArguments")) : null);

        static bool IsTrue(string value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private const string TrxReportAssembly = "Microsoft.Testing.Extensions.TrxReport.dll";

    private static bool Beside(string assembly, string file) =>
        assembly.Length > 0 && File.Exists(Path.Combine(Path.GetDirectoryName(assembly)!, file));

    /// <summary>
    /// Whether a project is a test project, and which runner takes it. One of Microsoft.Testing.Platform is an executable that runs its own tests and need not
    /// say it is a test project (MSTest's, xunit v3's and TUnit's do not, without Microsoft.NET.Test.Sdk). With that SDK's test host beside it, vstest runs it,
    /// as <c>dotnet test</c> does.
    /// </summary>
    internal static (bool IsTest, bool TestingPlatform) Classify(bool isTestProject, bool isTestingPlatformApplication, string outputType, bool hasTestHost)
    {
        var application = isTestingPlatformApplication && string.Equals(outputType, "Exe", StringComparison.OrdinalIgnoreCase);
        return (isTestProject || application, application && !hasTestHost);
    }

    /// <summary>The same for an assembly that is already built, from what is beside it.</summary>
    public static TestAssembly OfAssembly(string assembly, Version target)
    {
        var testingPlatform = Beside(assembly, "Microsoft.Testing.Platform.dll") && !Beside(assembly, "testhost.dll");
        return new TestAssembly(
            Path.GetFileNameWithoutExtension(assembly), assembly, target, testingPlatform, testingPlatform && Beside(assembly, TrxReportAssembly));
    }

    /// <summary>A command line's arguments: separated by white space, which double quotes keep.</summary>
    internal static IReadOnlyList<string> SplitArguments(string line)
    {
        var arguments = new List<string>();
        var current = new System.Text.StringBuilder();
        bool quoted = false, any = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
                any = true;
            }
            else if (char.IsWhiteSpace(c) && !quoted)
            {
                if (any)
                    arguments.Add(current.ToString());
                current.Clear();
                any = false;
            }
            else
            {
                current.Append(c);
                any = true;
            }
        }

        if (any)
            arguments.Add(current.ToString());
        return arguments;
    }

    /// <summary>The newest of the frameworks the guest's runtime runs, <c>net8.0</c> and the like.</summary>
    internal static string? Newest(IEnumerable<string> frameworks) => frameworks
        .Select(f => (Framework: f, Version: f.StartsWith("net", StringComparison.Ordinal) && f.Contains('.') && Version.TryParse(f[3..].Split('-')[0], out var v) ? v : null))
        .Where(f => f.Version is not null && f.Version.Major <= Registry.GuestImage.DotNetMajor)
        .OrderByDescending(f => f.Version)
        .Select(f => f.Framework)
        .FirstOrDefault();

    private static string Property(JsonDocument document, string name) =>
        document.RootElement.TryGetProperty("Properties", out var properties) && properties.TryGetProperty(name, out var value)
            ? value.GetString() ?? ""
            : "";

    private static async Task<JsonDocument> QueryAsync(string project, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var (exit, output, all) = await Dotnet.RunAsync(arguments, cancellationToken);
        if (exit != 0)
            throw new ToolException($"MSBuild could not read {project}:\n{all.TrimEnd()}");
        try
        {
            return JsonDocument.Parse(output);
        }
        catch (JsonException e)
        {
            throw new ToolException($"MSBuild's answer about {project} is not JSON:\n{all.TrimEnd()}", e);
        }
    }
}
