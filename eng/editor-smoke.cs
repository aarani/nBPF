#!/usr/bin/env dotnet
// What an editor shows of the tutorial's projects, with no build: run with the .NET 10 SDK after eng/pack.sh.
//
//   eng/pack.sh && dotnet run eng/editor-smoke.cs
//
// The kernel project and the counting application of the website's tutorial (examples/Tutorial) are copied, restored from the packages alone and never built, and
// opened in roslyn-language-server, the C# host of VS Code's C# extension, which loads the analyzers and generators the packages bring as it loads any others.
// Then, as a person at the keyboard would: the application's CounterSkeleton is there; a mistake typed into the program is reported at its line with the code and
// text `dotnet build` then gives for it; a map added to the program is a member of the application's class once the file is saved (the C# extension runs
// generators on save); and an edit to a file with no program in it compiles nothing, which the log the compiler writes with NBPF_LIVE_LOG shows.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

// The version of the server the C# extension ships its own build of; a newer one is tried by changing this.
const string ServerVersion = "5.13.0-1.26514.10";

var root = FindRoot();
var work = Path.Combine(root, "artifacts", "editor");
var packages = Path.Combine(root, "artifacts", "packages");
if (!Directory.Exists(packages))
    return Fail("no artifacts/packages: run eng/pack.sh first");
var version = Environment.GetEnvironmentVariable("NBPF_VERSION") ?? File.ReadAllText(Path.Combine(root, "artifacts", "version.txt")).Trim();

// ------------------------------------------------------------ the projects, restored and not built

var copy = Path.Combine(work, "tutorial");
if (Directory.Exists(copy))
    Directory.Delete(copy, recursive: true);
foreach (var project in new[] { "Kernel", "Host.Counter" })
{
    var to = Directory.CreateDirectory(Path.Combine(copy, project)).FullName;
    foreach (var file in Directory.GetFiles(Path.Combine(root, "examples", "Tutorial", project)).Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".csproj", StringComparison.Ordinal)))
    {
        var text = File.ReadAllText(file);
        File.WriteAllText(Path.Combine(to, Path.GetFileName(file)), Regex.Replace(text, "(Include=\"Nbpf\\.[A-Za-z.]+\" Version=\")[^\"]+", "${1}" + version));
    }
}

var counter = Path.Combine(copy, "Kernel", "Counter.cs");
var application = Path.Combine(copy, "Host.Counter", "Program.cs");
var notes = Path.Combine(copy, "Kernel", "Notes.cs"); // a file of the program's project with no program in it
File.WriteAllText(notes, "public static class Notes { public const int Written = 1; }\n");
File.WriteAllText(Path.Combine(copy, "nuget.config"), $"""
    <configuration>
      <packageSources>
        <clear />
        <add key="local" value="{packages}" />
      </packageSources>
    </configuration>
    """);
// Nothing of the repository's build settings: the projects are a user's.
File.WriteAllText(Path.Combine(copy, "Directory.Build.props"), "<Project />\n");
File.WriteAllText(Path.Combine(copy, "Directory.Build.targets"), "<Project />\n");
File.WriteAllText(Path.Combine(copy, "Tutorial.slnx"), """
    <Solution>
      <Project Path="Kernel/Kernel.csproj" />
      <Project Path="Host.Counter/Host.Counter.csproj" />
    </Solution>
    """);

var cache = Path.Combine(work, "nuget");
if (Directory.Exists(cache))
    Directory.Delete(cache, recursive: true); // packages of this version made again must not be the ones kept from before
Run("dotnet", copy, cache, ["restore", "Tutorial.slnx", "--configfile", "nuget.config", "-v", "q", "-nologo"]);

var tools = Path.Combine(work, "server");
if (!Directory.Exists(tools))
    Run("dotnet", work, null, ["tool", "install", "roslyn-language-server", "--version", ServerVersion, "--tool-path", tools]);
var server = Directory.GetFiles(tools, "Microsoft.CodeAnalysis.LanguageServer.dll", SearchOption.AllDirectories).Single();
var log = Path.Combine(work, "live.log");
File.Delete(log);

// ------------------------------------------------------------ the editor

using var editor = new Editor(server, cache, log, work);
var opening = Stopwatch.StartNew();
await editor.Open(Path.Combine(copy, "Tutorial.slnx"), counter, application, notes);
var original = File.ReadAllText(counter);

// The class is there before any build, with the program's map: nothing in the application is an error, and nothing in the program.
await editor.Settled("the projects open with no error", async () =>
    await editor.Errors(application) is [] && await editor.Errors(counter) is [] && Log().Any(line => line.StartsWith("compiled Counter ", StringComparison.Ordinal)));
Check(!Directory.Exists(Path.Combine(copy, "Kernel", "bin", "Debug", "net10.0")) || Directory.GetFiles(Path.Combine(copy, "Kernel"), "*.bpf.o", SearchOption.AllDirectories).Length == 0,
    "nothing was built");
Console.WriteLine($"ok: opened in {opening.Elapsed.TotalSeconds:F1} s; CounterSkeleton is there with no build");

// A mistake: the entry is used whether or not the map has one.
var mistake = Regex.Replace(original, @"if \(count\.IsNull\).*?else\s*\{\s*Atomic\.Add\(ref count\.Value, 1\);\s*\}", "Atomic.Add(ref count.Value, 1);", RegexOptions.Singleline);
Check(mistake != original, "the tutorial's program has the null check this takes out");
await editor.Type(counter, mistake);
List<Found> reported = [];
await editor.Settled("the mistake is reported", async () => (reported = (await editor.Errors(counter)).Where(d => d.Code.StartsWith("NBPF", StringComparison.Ordinal)).ToList()).Count > 0);
Check(await editor.Errors(application) is [], "the application keeps its class while the program has a mistake");
Console.WriteLine($"ok: as typed: line {reported[0].Line}: {reported[0].Code}: {reported[0].Message}");

await editor.Type(counter, original);
await editor.Settled("the mistake is gone", async () => await editor.Errors(counter) is []);
Console.WriteLine("ok: and gone when the check is back");

// An edit to files with no program in them compiles nothing: one in the program's project, one in the application.
await Task.Delay(3000);
var before = Log().Length;
await editor.Type(notes, "public static class Notes { public const int Written = 2; }\n");
await editor.Type(application, File.ReadAllText(application) + "// a note\n");
await editor.Errors(notes);
await editor.Errors(application);
await editor.Errors(counter);
await Task.Delay(5000);
Check(Log().Length == before, "an edit to a file with no program in it compiles nothing, and here was: " + string.Join(", ", Log().Skip(before)));
Console.WriteLine("ok: edits to files with no program compiled nothing");

// A map added to the program, and used by the application: an error until the class has it.
var using_ = File.ReadAllText(application) + "_ = counter.Total;\n";
await editor.Type(application, using_);
await editor.Settled("the application has no such member yet", async () => (await editor.Errors(application)).Any(d => d.Code == "CS1061"));
var grown = original.Replace("static HashMap<uint, ulong> byUser;", "static HashMap<uint, ulong> byUser;\n    [MaxEntries(1)] static ArrayMap<uint, ulong> total;");
before = Log().Length;
var adding = Stopwatch.StartNew();
await editor.Type(counter, grown);
await editor.Save(counter, grown);
await editor.Settled("the map is a member of the class", async () => await editor.Errors(application) is []);
var compiled = Log().Skip(before).ToArray();
Check(compiled.Where(line => line.StartsWith("compiled ", StringComparison.Ordinal)).All(line => line.StartsWith("compiled Counter ", StringComparison.Ordinal)),
    "an edit inside one object compiles that object alone, and here was: " + string.Join(", ", compiled));
Console.WriteLine($"ok: the added map is CounterSkeleton.Total {adding.Elapsed.TotalSeconds:F1} s after the save, with no build; compiled: {string.Join(", ", compiled)}");

// The build reports the same mistake the same way.
File.WriteAllText(counter, mistake);
var build = Run("dotnet", copy, cache, ["build", "Kernel/Kernel.csproj", "-v", "q", "-nologo", "-p:UseSharedCompilation=false"], mayFail: true);
var built = Regex.Matches(build, @"Counter\.cs\((\d+),(\d+)\): error (NBPF\d+): (.*?) \[")
    .Select(m => new Found(m.Groups[3].Value, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[4].Value)).Distinct().ToList();
Check(built.SequenceEqual(reported), $"the build reports what the editor did.\neditor: {string.Join("; ", reported)}\nbuild:  {string.Join("; ", built)}\n{build}");
Console.WriteLine("ok: `dotnet build` reports the same code at the same line and column with the same text");

Console.WriteLine("the compiler's log:");
foreach (var line in Log())
    Console.WriteLine("  " + line);
return 0;

string[] Log() => File.Exists(log) ? File.ReadAllLines(log) : [];

void Check(bool condition, string what)
{
    if (!condition)
    {
        Console.Error.WriteLine("error: " + what);
        foreach (var line in Log())
            Console.Error.WriteLine("  " + line);
        editor.Dispose();
        Environment.Exit(1);
    }
}

static int Fail(string message)
{
    Console.Error.WriteLine("error: " + message);
    return 1;
}

static string Run(string program, string directory, string? cache, string[] arguments, bool mayFail = false)
{
    Directory.CreateDirectory(directory);
    var start = new ProcessStartInfo(program) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var argument in arguments)
        start.ArgumentList.Add(argument);
    if (cache is not null)
        start.Environment["NUGET_PACKAGES"] = cache;
    start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
    using var process = Process.Start(start)!;
    var errors = process.StandardError.ReadToEndAsync();
    var output = process.StandardOutput.ReadToEnd() + errors.Result;
    process.WaitForExit();
    if (process.ExitCode != 0 && !mayFail)
        throw new InvalidOperationException($"{program} {string.Join(' ', arguments)} failed:\n{output}");
    return output;
}

static string FindRoot()
{
    var directory = new DirectoryInfo(Environment.CurrentDirectory);
    while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
        directory = directory.Parent ?? throw new InvalidOperationException("run from the repository");
    return directory.FullName;
}

/// <summary>A diagnostic, with its line and column counted from 1 as a build writes them.</summary>
sealed record Found(string Code, int Line, int Column, string Message);

/// <summary>The language server, spoken to as an editor speaks to it.</summary>
sealed class Editor : IDisposable
{
    private readonly Process _server;
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonNode?>> _responses = new();
    private readonly List<string> _diagnostics = [];
    private readonly TaskCompletionSource _loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<string, int> _versions = [];
    private readonly object _writing = new();
    private int _nextId;

    internal Editor(string server, string cache, string log, string work)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        // --sourceGeneratorExecutionPreference Balanced is what the C# extension passes by default (dotnet.server.sourceGeneratorExecution).
        foreach (var argument in new[] { server, "--stdio", "--logLevel", "Warning", "--telemetryLevel", "off", "--extensionLogDirectory", Path.Combine(work, "server-log"),
            "--sourceGeneratorExecutionPreference", "Balanced" })
            start.ArgumentList.Add(argument);
        start.Environment["NUGET_PACKAGES"] = cache;
        start.Environment["NBPF_LIVE_LOG"] = log;
        _server = Process.Start(start)!;
        _server.ErrorDataReceived += (_, e) => { if (e.Data is not null) Console.Error.WriteLine("server: " + e.Data); };
        _server.BeginErrorReadLine();
        _ = Task.Run(Read);
    }

    private static string Uri(string path) => new Uri(Path.GetFullPath(path)).AbsoluteUri;

    internal async Task Open(string solution, params string[] files)
    {
        var folder = Uri(Path.GetDirectoryName(solution)! + Path.DirectorySeparatorChar);
        await Request("initialize", new JsonObject
        {
            ["processId"] = Environment.ProcessId,
            ["rootUri"] = folder,
            ["workspaceFolders"] = new JsonArray(new JsonObject { ["uri"] = folder, ["name"] = "tutorial" }),
            ["capabilities"] = JsonNode.Parse("""{"textDocument":{"diagnostic":{"dynamicRegistration":true},"synchronization":{"dynamicRegistration":true}},"workspace":{"configuration":true,"workspaceFolders":true},"window":{"workDoneProgress":true}}"""),
        });
        Notify("initialized", new JsonObject());
        Notify("solution/open", new JsonObject { ["solution"] = Uri(solution) });
        await _loaded.Task.WaitAsync(TimeSpan.FromMinutes(5));
        foreach (var file in files)
        {
            _versions[file] = 1;
            Notify("textDocument/didOpen", new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = Uri(file), ["languageId"] = "csharp", ["version"] = 1, ["text"] = File.ReadAllText(file) } });
        }
    }

    /// <summary>The whole text of an open file replaced, as typing does piece by piece; nothing on disk changes.</summary>
    internal Task Type(string file, string text)
    {
        Notify("textDocument/didChange", new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = Uri(file), ["version"] = ++_versions[file] },
            ["contentChanges"] = new JsonArray(new JsonObject { ["text"] = text }),
        });
        return Task.CompletedTask;
    }

    internal Task Save(string file, string text)
    {
        File.WriteAllText(file, text);
        Notify("textDocument/didSave", new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = Uri(file) } });
        return Task.CompletedTask;
    }

    /// <summary>The errors of an open file, the C# compiler's and the analyzers'.</summary>
    internal async Task<List<Found>> Errors(string file)
    {
        var found = new List<Found>();
        string[] identifiers;
        lock (_diagnostics)
            identifiers = _diagnostics.Distinct().Where(i => i is "DocumentCompilerSemantic" or "DocumentAnalyzerSemantic" or "syntax").ToArray();
        foreach (var identifier in identifiers)
        {
            var result = await Request("textDocument/diagnostic", new JsonObject { ["identifier"] = identifier, ["textDocument"] = new JsonObject { ["uri"] = Uri(file) } });
            foreach (var diagnostic in result?["items"]?.AsArray() ?? [])
                if ((int?)diagnostic!["severity"] == 1)
                    found.Add(new Found((string)diagnostic["code"]!, (int)diagnostic["range"]!["start"]!["line"]! + 1, (int)diagnostic["range"]!["start"]!["character"]! + 1, (string)diagnostic["message"]!));
        }
        return found.Distinct().ToList();
    }

    /// <summary>Waits until something is so: the server computes in its own time after an edit.</summary>
    internal async Task Settled(string what, Func<Task<bool>> condition)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                if (await condition())
                    return;
            }
            catch (InvalidOperationException)
            {
                // A request the next edit overtook is answered with an error: ask again.
            }

            if (watch.Elapsed > TimeSpan.FromMinutes(2))
                throw new TimeoutException("not after two minutes: " + what);
            await Task.Delay(500);
        }
    }

    private async Task<JsonNode?> Request(string method, JsonNode? parameters)
    {
        var id = Interlocked.Increment(ref _nextId);
        var done = _responses[id] = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Send(new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters });
        return await done.Task.WaitAsync(TimeSpan.FromMinutes(5));
    }

    private void Notify(string method, JsonNode? parameters) => Send(new JsonObject { ["method"] = method, ["params"] = parameters });

    private void Send(JsonObject message)
    {
        message["jsonrpc"] = "2.0";
        var body = Encoding.UTF8.GetBytes(message.ToJsonString());
        lock (_writing)
        {
            var input = _server.StandardInput.BaseStream;
            input.Write(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"));
            input.Write(body);
            input.Flush();
        }
    }

    private void Read()
    {
        var output = _server.StandardOutput.BaseStream;
        while (true)
        {
            var header = new StringBuilder();
            while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                var next = output.ReadByte();
                if (next < 0)
                    return;
                header.Append((char)next);
            }

            var body = new byte[int.Parse(header.ToString().Split("Content-Length:")[1].Split('\r')[0])];
            output.ReadExactly(body);
            var message = JsonNode.Parse(body)!.AsObject();
            var method = (string?)message["method"];
            if (method is null)
            {
                var response = _responses[(int)message["id"]!];
                if (message["error"] is { } error)
                    response.TrySetException(new InvalidOperationException(error.ToJsonString()));
                else
                    response.TrySetResult(message["result"]?.DeepClone());
            }
            else if (message["id"] is { } id)
            {
                if (method == "client/registerCapability")
                    foreach (var registration in message["params"]!["registrations"]!.AsArray())
                        if ((string?)registration!["method"] == "textDocument/diagnostic" && (string?)registration["registerOptions"]?["identifier"] is { } identifier)
                            lock (_diagnostics)
                                _diagnostics.Add(identifier);
                JsonNode? result = method == "workspace/configuration"
                    ? new JsonArray(message["params"]!["items"]!.AsArray().Select(_ => (JsonNode?)null).ToArray()) : null;
                Send(new JsonObject { ["id"] = id.DeepClone(), ["result"] = result });
            }
            else if (method == "workspace/projectInitializationComplete")
                _loaded.TrySetResult();
        }
    }

    public void Dispose()
    {
        if (!_server.HasExited)
            _server.Kill(entireProcessTree: true);
    }
}
