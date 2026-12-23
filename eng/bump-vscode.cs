// Writes VS Code's latest release into playground/vscode-version.txt when it is newer than the one there, and says whether it was (`version=` and `changed=`
// lines, the form of a GitHub Actions step's outputs: appended to the file GITHUB_OUTPUT names when there is one, where nothing else this run prints can
// land, and printed either way).
//
//   dotnet run eng/bump-vscode.cs
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

var file = "playground/vscode-version.txt";
using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("nbpf-bump-vscode");
if (Environment.GetEnvironmentVariable("GITHUB_TOKEN") is { Length: > 0 } token)
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
using var release = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/microsoft/vscode/releases/latest"));
var latest = release.RootElement.GetProperty("tag_name").GetString()!;
// It goes into a git command and a file name: a release's tag is three numbers, and nothing else is taken.
if (!Regex.IsMatch(latest, @"\A\d+\.\d+\.\d+\z"))
    throw new InvalidOperationException($"unexpected release tag '{latest}'");

// Only forwards: "latest" can be a patch of an older line than the one pinned by hand, and that is not a release to move to.
var changed = Version.Parse(latest) > Version.Parse(File.ReadAllText(file).Trim());
if (changed)
    File.WriteAllText(file, latest + "\n");
var outputs = $"version={latest}\nchanged={(changed ? "true" : "false")}\n";
if (Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } step)
    File.AppendAllText(step, outputs);
Console.Write(outputs);
