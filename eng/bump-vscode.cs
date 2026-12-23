// Writes VS Code's latest release into playground/vscode-version.txt, and says whether that changed it (`changed=` and `version=` lines on standard output,
// the form of a GitHub Actions step's outputs).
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

var changed = File.ReadAllText(file).Trim() != latest;
if (changed)
    File.WriteAllText(file, latest + "\n");
Console.WriteLine($"version={latest}");
Console.WriteLine($"changed={(changed ? "true" : "false")}");
