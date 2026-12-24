// Lists the files of each sample workspace, in index.json beside them: a browser cannot list a folder it was served.
//
//   dotnet run eng/playground-index.cs -- <projects folder>
using System.Text.Json;

var root = args[0];
var index = Directory.GetDirectories(root).Order(StringComparer.Ordinal).ToDictionary(
    d => Path.GetFileName(d),
    d => Directory.GetFiles(d, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(d, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray());
using var output = File.Create(Path.Combine(root, "index.json"));
using var json = new Utf8JsonWriter(output);
json.WriteStartObject();
foreach (var (name, files) in index)
{
    json.WriteStartArray(name);
    foreach (var file in files)
        json.WriteStringValue(file);
    json.WriteEndArray();
}

json.WriteEndObject();
