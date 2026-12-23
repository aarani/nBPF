using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nbpf.Playground;

/// <summary>What the extension's worker calls. Every answer is JSON, in the shapes of <c>Protocol.cs</c>.</summary>
[SupportedOSPlatform("browser")]
internal static partial class Exports
{
    private static PlaygroundSession? _session;

    public static void Main() { }

    /// <summary>Fetches the reference assemblies <c>refs/index.txt</c> lists and opens the workspace.</summary>
    [JSExport]
    internal static async Task Init(string baseUrl, string filesJson)
    {
        Directory.CreateDirectory("/refs");
        if (!File.Exists("/refs/index.txt"))
        {
            using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };
            var index = await http.GetStringAsync("refs/index.txt");
            await Task.WhenAll(index.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(async name => await File.WriteAllBytesAsync("/refs/" + name, await http.GetByteArrayAsync("refs/" + name))));
            await File.WriteAllTextAsync("/refs/index.txt", index);
        }

        var files = JsonSerializer.Deserialize(filesJson, Json.Default.DictionaryStringString)!;
        _session = new PlaygroundSession("/refs", "/work", files);
    }

    private static PlaygroundSession Session => _session ?? throw new InvalidOperationException("Init has not finished.");

    [JSExport]
    internal static void Update(string path, string text) => Session.Update(path, text);

    [JSExport]
    internal static async Task<string> Check() => JsonSerializer.Serialize(await Session.CheckAsync(), Json.Default.CheckResult);

    [JSExport]
    internal static async Task<string> Complete(string path, int line, int character) =>
        JsonSerializer.Serialize(await Session.CompleteAsync(path, line, character), Json.Default.Suggestions);

    [JSExport]
    internal static Task<string> Describe(int list, int index) => Session.DescribeAsync(list, index);

    [JSExport]
    internal static Task Warm(string path) => Session.WarmAsync(path);

    [JSExport]
    internal static async Task<string> Hover(string path, int line, int character) =>
        JsonSerializer.Serialize(await Session.HoverAsync(path, line, character), Json.Default.Hover!);

    [JSExport]
    internal static async Task<string> SignatureHelp(string path, int line, int character) =>
        JsonSerializer.Serialize(await Session.SignatureHelpAsync(path, line, character), Json.Default.SignatureHelp!);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(CheckResult))]
[JsonSerializable(typeof(Suggestions))]
[JsonSerializable(typeof(Hover))]
[JsonSerializable(typeof(SignatureHelp))]
internal sealed partial class Json : JsonSerializerContext;
