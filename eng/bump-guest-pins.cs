// Moves the pins of the guest `dotnet nbpf` boots (src/Nbpf.Tool) to what is newest, and says whether anything moved:
//   - in Guest/Dockerfile: the .NET runtime image it starts from, by the digest of its platform list, to what the tag of the same .NET major names now;
//     libbpf's bpftool, by its release and the SHA-256 of each architecture's archive; and the day of Ubuntu's archive that apt reads, when a newer day gives
//     other packages than the pinned one;
//   - vstest's console runner, by version and SHA-512 (Registry/TestRunner.cs), to the newest stable release on nuget.org, checked against the hash nuget.org
//     publishes for it.
// The Guest pins workflow runs it monthly, tries the tool with what it wrote and opens a pull request (docs/guest-image-and-test-runner-pins.md).
//
//   dotnet run eng/bump-guest-pins.cs                look, and rewrite the sources (needs docker with buildx, to see which packages a newer day gives)
//   dotnet run eng/bump-guest-pins.cs -- apply <image digest> <vstest version> <sha512> <snapshot> <bpftool version> <amd64 sha256> <arm64 sha256>
//                                                    rewrite the sources with pins already found
#:property PublishAot=false
using System.Diagnostics;
using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "nBPF.sln")))
    root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("run from inside the repository");
var dockerfile = Path.Combine(root, "src", "Nbpf.Tool", "Guest", "Dockerfile");
var imageFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "GuestImage.cs");
var runnerFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "TestRunner.cs");
string[] architectures = ["amd64", "arm64"];

const string DigestLine = @"(?<=^FROM mcr\.microsoft\.com/dotnet/aspnet:\d+\.0@)sha256:[0-9a-f]{64}(?= AS base\r?$)";
const string SnapshotLine = @"(?<=^ARG SNAPSHOT=)\d{8}T\d{6}Z(?=\r?$)";
const string BpftoolLine = @"(?<=^ARG BPFTOOL_VERSION=)\d+\.\d+\.\d+(?=\r?$)";
const string Amd64Line = @"(?<=^ARG BPFTOOL_SHA256_AMD64=)[0-9a-f]{64}(?=\r?$)";
const string Arm64Line = @"(?<=^ARG BPFTOOL_SHA256_ARM64=)[0-9a-f]{64}(?=\r?$)";
const string VersionLine = @"(?<=public const string Version = "")\d+\.\d+\.\d+(?="";)";
const string Sha512Line = @"(?<=private const string Sha512 = "")[0-9a-f]{128}(?="";)";

// The one place of the text the pattern matches: none, or two, is a source this script no longer understands.
static string Pinned(string file, string pattern) =>
    Regex.Matches(File.ReadAllText(file), pattern, RegexOptions.Multiline) is { Count: 1 } matches
        ? matches[0].Value
        : throw new InvalidOperationException($"{Path.GetFileName(file)} does not hold exactly one pin that matches {pattern}");

static string With(string text, string pattern, string value) => Regex.Replace(text, pattern, value, RegexOptions.Multiline);

static void Write(string file, string pattern, string value) => File.WriteAllText(file, With(File.ReadAllText(file), pattern, value));

var digest = Pinned(dockerfile, DigestLine);
var snapshot = Pinned(dockerfile, SnapshotLine);
var bpftool = Pinned(dockerfile, BpftoolLine);
string[] bpftoolHashes = [Pinned(dockerfile, Amd64Line), Pinned(dockerfile, Arm64Line)];
var version = Pinned(runnerFile, VersionLine);
var sha512 = Pinned(runnerFile, Sha512Line);
var major = int.Parse(Pinned(imageFile, @"(?<=public const int DotNetMajor = )\d+(?=;)"), CultureInfo.InvariantCulture);

var (newDigest, newVersion, newSha512) = (digest, version, sha512);
var (newSnapshot, newBpftool, newBpftoolHashes) = (snapshot, bpftool, bpftoolHashes);
var packagesMoved = false;

if (args is ["apply", var appliedDigest, var appliedVersion, var appliedSha512, var appliedSnapshot, var appliedBpftool, var appliedAmd64, var appliedArm64])
{
    // They go into source files: nothing but what a pin looks like is taken.
    if (!Regex.IsMatch(appliedDigest, @"\Asha256:[0-9a-f]{64}\z") || !Regex.IsMatch(appliedVersion, @"\A\d+\.\d+\.\d+\z") || !Regex.IsMatch(appliedSha512, @"\A[0-9a-f]{128}\z")
        || !Regex.IsMatch(appliedSnapshot, @"\A\d{8}T\d{6}Z\z") || !Regex.IsMatch(appliedBpftool, @"\A\d+\.\d+\.\d+\z")
        || !Regex.IsMatch(appliedAmd64, @"\A[0-9a-f]{64}\z") || !Regex.IsMatch(appliedArm64, @"\A[0-9a-f]{64}\z"))
    {
        throw new InvalidOperationException("apply takes a sha256 digest, a version, a SHA-512, a snapshot's time, a version and two SHA-256 in hex");
    }

    (newDigest, newVersion, newSha512) = (appliedDigest, appliedVersion, appliedSha512);
    (newSnapshot, newBpftool, newBpftoolHashes) = (appliedSnapshot, appliedBpftool, [appliedAmd64, appliedArm64]);
}
else if (args.Length != 0)
{
    Console.Error.WriteLine("usage: dotnet run eng/bump-guest-pins.cs [-- apply <image digest> <version> <sha512> <snapshot> <bpftool version> <amd64 sha256> <arm64 sha256>]");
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
        var published = document.RootElement.GetProperty("manifests").EnumerateArray()
            .Select(m => m.GetProperty("platform"))
            .Where(p => p.GetProperty("os").GetString() == "linux")
            .Select(p => p.GetProperty("architecture").GetString()!)
            .ToList();
        if (architectures.Except(published).Any())
            throw new InvalidOperationException($"the image's platform list has {string.Join(", ", published)}, not linux/amd64 and linux/arm64");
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
            .Select(m => int.Parse(m.Groups["major"].Value, CultureInfo.InvariantCulture))
            .ToList();
        if (frameworks.Count == 0 || frameworks.Min() > major)
            throw new InvalidOperationException($"{Id} {latest} has no vstest.console.dll for .NET {major} or older");

        (newVersion, newSha512) = (latest, Convert.ToHexStringLower(hash));
    }

    // bpftool: libbpf's newest release, each architecture's archive checked against the hash published beside it.
    var latestRelease = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/libbpf/bpftool/releases/latest");
    // Without a token GitHub answers a runner's shared address only now and then.
    if (Environment.GetEnvironmentVariable("GH_TOKEN") is { Length: > 0 } token)
        latestRelease.Headers.Authorization = new("Bearer", token);
    using var answer = await http.SendAsync(latestRelease);
    answer.EnsureSuccessStatusCode();
    using var release = JsonDocument.Parse(await answer.Content.ReadAsByteArrayAsync());
    var tag = release.RootElement.GetProperty("tag_name").GetString()!;
    if (!Regex.IsMatch(tag, @"\Av\d+\.\d+\.\d+\z"))
        throw new InvalidOperationException($"bpftool's newest release is tagged '{tag}'");
    if (Version.Parse(tag[1..]) > Version.Parse(bpftool))
    {
        newBpftool = tag[1..];
        newBpftoolHashes = new string[architectures.Length];
        for (var i = 0; i < architectures.Length; i++)
        {
            var url = $"https://github.com/libbpf/bpftool/releases/download/v{newBpftool}/bpftool-v{newBpftool}-{architectures[i]}.tar.gz";
            var actual = Convert.ToHexStringLower(SHA256.HashData(await http.GetByteArrayAsync(url)));
            if ((await http.GetStringAsync(url + ".sha256sum")).Split(' ')[0] != actual)
                throw new InvalidOperationException($"{url} as downloaded does not have the hash published beside it");
            newBpftoolHashes[i] = actual;
        }
    }

    // Ubuntu's packages: the image is built as it is pinned and as it would be with today's archive, and the day moves only when that gives other packages.
    var today = DateTime.UtcNow.ToString("yyyyMMdd'T'000000'Z'", CultureInfo.InvariantCulture);
    var current = File.ReadAllText(dockerfile);
    var candidate = With(With(With(With(With(current, DigestLine, newDigest), BpftoolLine, newBpftool), Amd64Line, newBpftoolHashes[0]), Arm64Line, newBpftoolHashes[1]),
        SnapshotLine, today);
    packagesMoved = !Packages(current).SequenceEqual(Packages(candidate));
    if (packagesMoved)
        newSnapshot = today;
}

Write(dockerfile, DigestLine, newDigest);
Write(dockerfile, SnapshotLine, newSnapshot);
Write(dockerfile, BpftoolLine, newBpftool);
Write(dockerfile, Amd64Line, newBpftoolHashes[0]);
Write(dockerfile, Arm64Line, newBpftoolHashes[1]);
Write(runnerFile, VersionLine, newVersion);
Write(runnerFile, Sha512Line, newSha512);

var moved = new List<string>();
if (newDigest != digest)
    moved.Add($".NET image {newDigest["sha256:".Length..][..12]}");
if (newVersion != version)
    moved.Add($"vstest {newVersion}");
if (newBpftool != bpftool)
    moved.Add($"bpftool {newBpftool}");
if (packagesMoved)
    moved.Add($"Ubuntu packages of {newSnapshot[..8]}");
var outputs = $"changed={(moved.Count > 0 ? "true" : "false")}\ndigest={newDigest}\nversion={newVersion}\nsha512={newSha512}\n"
    + $"snapshot={newSnapshot}\nbpftool={newBpftool}\nbpftool_amd64={newBpftoolHashes[0]}\nbpftool_arm64={newBpftoolHashes[1]}\n"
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

// The packages of the image a Dockerfile builds for this machine, with their versions, from dpkg's record in its file system.
static List<string> Packages(string text)
{
    var work = Directory.CreateTempSubdirectory("nbpf-pins-").FullName;
    try
    {
        var file = Path.Combine(work, "Dockerfile");
        var tar = Path.Combine(work, "root.tar");
        File.WriteAllText(file, text);
        var context = Directory.CreateDirectory(Path.Combine(work, "context")).FullName;
        var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true };
        foreach (var argument in new[] { "buildx", "build", "--file", file, "--output", "type=tar,dest=" + tar, context })
            start.ArgumentList.Add(argument);
        using (var docker = Process.Start(start)!)
        {
            Console.Error.Write(docker.StandardOutput.ReadToEnd());
            docker.WaitForExit();
            if (docker.ExitCode != 0)
                throw new InvalidOperationException($"docker could not build the guest's image (exit code {docker.ExitCode})");
        }

        using var reader = new TarReader(File.OpenRead(tar));
        while (reader.GetNextEntry() is { } entry)
        {
            if (entry.Name.TrimStart('.', '/') != "var/lib/dpkg/status" || entry.DataStream is null)
                continue;
            var lines = new StreamReader(entry.DataStream).ReadToEnd().Split('\n');
            return lines.Where(l => l.StartsWith("Package: ", StringComparison.Ordinal) || l.StartsWith("Version: ", StringComparison.Ordinal)).ToList();
        }

        throw new InvalidOperationException("the image has no dpkg status");
    }
    finally
    {
        Directory.Delete(work, recursive: true);
    }
}
