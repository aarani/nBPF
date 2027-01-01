// Moves the two pins of the guest `dotnet nbpf` boots (src/Nbpf.Tool) to what is newest, and says whether anything moved:
//   - the .NET runtime image of the guest, by the digest of its platform list (Registry/GuestImage.cs), to what the tag of the same .NET major names now;
//   - vstest's console runner, by version and SHA-512 (Registry/TestRunner.cs), to the newest stable release on nuget.org, checked against the hash nuget.org
//     publishes for it.
// The Guest pins workflow runs it monthly, tries the tool with what it wrote and opens a pull request (docs/guest-image-and-test-runner-pins.md).
//
//   dotnet run eng/bump-guest-pins.cs                                                  look, and rewrite the sources
//   dotnet run eng/bump-guest-pins.cs -- apply <image digest> <version> <sha512>       rewrite the sources with pins already found
#:property PublishAot=false
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "nBPF.sln")))
    root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("run from inside the repository");
var imageFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "GuestImage.cs");
var runnerFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "TestRunner.cs");

const string DigestLine = @"(?<=public const string Digest = "")sha256:[0-9a-f]{64}(?="";)";
const string VersionLine = @"(?<=public const string Version = "")\d+\.\d+\.\d+(?="";)";
const string Sha512Line = @"(?<=private const string Sha512 = "")[0-9a-f]{128}(?="";)";

// The one place of the file the pattern matches: none, or two, is a source this script no longer understands.
static string Pinned(string file, string pattern) =>
    Regex.Matches(File.ReadAllText(file), pattern) is { Count: 1 } matches
        ? matches[0].Value
        : throw new InvalidOperationException($"{Path.GetFileName(file)} does not hold exactly one pin that matches {pattern}");

static void Write(string file, string pattern, string value) => File.WriteAllText(file, Regex.Replace(File.ReadAllText(file), pattern, value));

var digest = Pinned(imageFile, DigestLine);
var version = Pinned(runnerFile, VersionLine);
var sha512 = Pinned(runnerFile, Sha512Line);
var (newDigest, newVersion, newSha512) = (digest, version, sha512);
var major = int.Parse(Pinned(imageFile, @"(?<=public const int DotNetMajor = )\d+(?=;)"));

if (args is ["apply", var appliedDigest, var appliedVersion, var appliedSha512])
{
    // They go into source files: nothing but what a pin looks like is taken.
    if (!Regex.IsMatch(appliedDigest, @"\Asha256:[0-9a-f]{64}\z") || !Regex.IsMatch(appliedVersion, @"\A\d+\.\d+\.\d+\z") || !Regex.IsMatch(appliedSha512, @"\A[0-9a-f]{128}\z"))
        throw new InvalidOperationException("apply takes a sha256 digest, a version and a SHA-512 in hex");
    (newDigest, newVersion, newSha512) = (appliedDigest, appliedVersion, appliedSha512);
}
else if (args.Length != 0)
{
    Console.Error.WriteLine("usage: dotnet run eng/bump-guest-pins.cs [-- apply <image digest> <version> <sha512>]");
    return 2;
}
else
{
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
    http.DefaultRequestHeaders.UserAgent.ParseAdd("nbpf-bump-guest-pins");

    // The image: the platform list of the tag, which has to have both architectures the tool boots.
    var request = new HttpRequestMessage(HttpMethod.Get, $"https://mcr.microsoft.com/v2/dotnet/aspnet/manifests/{major}.0");
    request.Headers.Accept.ParseAdd("application/vnd.docker.distribution.manifest.list.v2+json");
    request.Headers.Accept.ParseAdd("application/vnd.oci.image.index.v1+json");
    using var response = await http.SendAsync(request);
    response.EnsureSuccessStatusCode();
    var list = await response.Content.ReadAsByteArrayAsync();
    using (var document = JsonDocument.Parse(list))
    {
        var architectures = document.RootElement.GetProperty("manifests").EnumerateArray()
            .Select(m => m.GetProperty("platform"))
            .Where(p => p.GetProperty("os").GetString() == "linux")
            .Select(p => p.GetProperty("architecture").GetString())
            .ToList();
        if (!architectures.Contains("amd64") || !architectures.Contains("arm64"))
            throw new InvalidOperationException($"the image's platform list has {string.Join(", ", architectures)}, not linux/amd64 and linux/arm64");
    }

    newDigest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(list));

    // The test runner: only forwards, and only a release.
    const string Id = "microsoft.testplatform.cli";
    using var index = JsonDocument.Parse(await http.GetStringAsync($"https://api.nuget.org/v3-flatcontainer/{Id}/index.json"));
    var latest = index.RootElement.GetProperty("versions").EnumerateArray()
        .Select(v => v.GetString()!)
        .Where(v => Regex.IsMatch(v, @"\A\d+\.\d+\.\d+\z"))
        .OrderByDescending(Version.Parse)
        .First();
    if (Version.Parse(latest) > Version.Parse(version))
    {
        var package = await http.GetByteArrayAsync($"https://api.nuget.org/v3-flatcontainer/{Id}/{latest}/{Id}.{latest}.nupkg");
        var hash = SHA512.HashData(package);

        // What nuget.org says its package is, from its catalog.
        using var registration = JsonDocument.Parse(await Json(http, $"https://api.nuget.org/v3/registration5-gz-semver2/{Id}/{latest}.json"));
        using var entry = JsonDocument.Parse(await Json(http, registration.RootElement.GetProperty("catalogEntry").GetString()!));
        if (entry.RootElement.GetProperty("packageHashAlgorithm").GetString() != "SHA512"
            || entry.RootElement.GetProperty("packageHash").GetString() != Convert.ToBase64String(hash))
        {
            throw new InvalidOperationException($"{Id} {latest} as downloaded does not have the hash nuget.org publishes for it");
        }

        // The guest has one .NET: a runner built for a newer one would not start there.
        using var archive = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        var frameworks = archive.Entries
            .Select(e => Regex.Match(e.FullName, @"\AcontentFiles/any/net(?<major>\d+)\.\d+/vstest\.console\.dll\z"))
            .Where(m => m.Success)
            .Select(m => int.Parse(m.Groups["major"].Value))
            .ToList();
        if (frameworks.Count == 0 || frameworks.Min() > major)
            throw new InvalidOperationException($"{Id} {latest} has no vstest.console.dll for .NET {major} or older");

        (newVersion, newSha512) = (latest, Convert.ToHexStringLower(hash));
    }
}

Write(imageFile, DigestLine, newDigest);
Write(runnerFile, VersionLine, newVersion);
Write(runnerFile, Sha512Line, newSha512);

var moved = new List<string>();
if (newDigest != digest)
    moved.Add($".NET image {newDigest["sha256:".Length..][..12]}");
if (newVersion != version)
    moved.Add($"vstest {newVersion}");
var outputs = $"changed={(moved.Count > 0 ? "true" : "false")}\ndigest={newDigest}\nversion={newVersion}\nsha512={newSha512}\n"
    + $"title=Guest pins: {string.Join(", ", moved)}\n";
if (Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } step)
    File.AppendAllText(step, outputs);
Console.Write(outputs);
return 0;

// nuget.org compresses its registration documents whether or not it is asked to.
static async Task<byte[]> Json(HttpClient http, string url)
{
    var bytes = await http.GetByteArrayAsync(url);
    if (bytes is not [0x1f, 0x8b, ..])
        return bytes;
    var plain = new MemoryStream();
    using (var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
        gzip.CopyTo(plain);
    return plain.ToArray();
}
