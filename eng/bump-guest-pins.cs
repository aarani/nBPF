// Moves the pins of the guest `dotnet nbpf` boots (src/Nbpf.Tool) to what is newest, and says whether anything moved:
//   - the .NET runtime image of the guest, by the digest of its platform list (Registry/GuestImage.cs), to what the tag of the same .NET major names now;
//   - vstest's console runner, by version and SHA-512 (Registry/TestRunner.cs), to the newest stable release on nuget.org, checked against the hash nuget.org
//     publishes for it;
//   - the network tools of the guest (Registry/guest-packages.tsv): Ubuntu's packages of them, and of what they need that the image does not have, as
//     snapshot.ubuntu.com holds the archive on one day, and libbpf's bpftool, by its release.
// The Guest pins workflow runs it monthly, tries the tool with what it wrote and opens a pull request (docs/guest-image-and-test-runner-pins.md).
//
//   dotnet run eng/bump-guest-pins.cs                look, and rewrite the sources
//   dotnet run eng/bump-guest-pins.cs -- apply <image digest> <vstest version> <sha512> <snapshot> <bpftool version> <amd64 sha256> <arm64 sha256>
//                                                    rewrite the sources with pins already found
#:property PublishAot=false
using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "nBPF.sln")))
    root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("run from inside the repository");
var imageFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "GuestImage.cs");
var runnerFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "TestRunner.cs");
var packagesFile = Path.Combine(root, "src", "Nbpf.Tool", "Registry", "guest-packages.tsv");

// What a test may run that Microsoft's image does not have. What they need comes along.
string[] wanted = ["ethtool", "iproute2", "iptables", "iputils-ping", "kmod", "nftables"];
string[] architectures = ["amd64", "arm64"];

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
var major = int.Parse(Pinned(imageFile, @"(?<=public const int DotNetMajor = )\d+(?=;)"));
var pinned = File.Exists(packagesFile)
    ? File.ReadAllLines(packagesFile).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).ToList()
    : [];
var snapshot = pinned.FirstOrDefault(r => r[0] == "snapshot")?[1] ?? "";
var bpftool = pinned.FirstOrDefault(r => r is [_, "bpftool", ..])?[2] ?? "";
var bpftoolHashes = architectures.Select(a => pinned.FirstOrDefault(r => r[0] == a && r[1] == "bpftool")?[3] ?? "").ToArray();

var (newDigest, newVersion, newSha512) = (digest, version, sha512);
var (newSnapshot, newBpftool, newBpftoolHashes) = (snapshot, bpftool, bpftoolHashes);
var applying = false;

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("nbpf-bump-guest-pins");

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
    applying = true;
}
else if (args.Length != 0)
{
    Console.Error.WriteLine("usage: dotnet run eng/bump-guest-pins.cs [-- apply <image digest> <version> <sha512> <snapshot> <bpftool version> <amd64 sha256> <arm64 sha256>]");
    return 2;
}
else
{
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
            .Select(m => int.Parse(m.Groups["major"].Value))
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
    if (bpftool.Length == 0 || Version.Parse(tag[1..]) > Version.Parse(bpftool))
    {
        newBpftool = tag[1..];
        newBpftoolHashes = new string[architectures.Length];
        for (var i = 0; i < architectures.Length; i++)
        {
            var url = BpftoolUrl(newBpftool, architectures[i]);
            var actual = Convert.ToHexStringLower(SHA256.HashData(await http.GetByteArrayAsync(url)));
            if ((await http.GetStringAsync(url + ".sha256sum")).Split(' ')[0] != actual)
                throw new InvalidOperationException($"{url} as downloaded does not have the hash published beside it");
            newBpftoolHashes[i] = actual;
        }
    }

    newSnapshot = DateTime.UtcNow.ToString("yyyyMMdd'T'000000'Z'", CultureInfo.InvariantCulture);
}

// Ubuntu's packages, as the archive was at the snapshot's time: what is wanted, and what that needs which the image of the pinned digest does not have.
var rows = new List<string>();
for (var i = 0; i < architectures.Length; i++)
{
    var architecture = architectures[i];
    var (installed, codename) = await Installed(http, newDigest, architecture);
    var available = await Available(http, newSnapshot, codename, architecture);
    rows.AddRange(Resolve(wanted, installed, available)
        .OrderBy(p => p.Name, StringComparer.Ordinal)
        .Select(p => $"{architecture}\t{p.Name}\t{p.Version}\t{p.Sha256}\t{p.Path}"));
    rows.Add($"{architecture}\tbpftool\t{newBpftool}\t{newBpftoolHashes[i]}\t{BpftoolUrl(newBpftool, architecture)}");
}

// A later day with the same packages is not a move of a pin.
var samePackages = pinned.Where(r => r[0] != "snapshot").Select(r => string.Join('\t', r)).SequenceEqual(rows);
if (samePackages && !applying)
    newSnapshot = snapshot;

string[] header =
[
    "# What `dotnet nbpf` adds to its guest's image, so that a test can run ip, tc, ping, nft, iptables, ethtool, bpftool and kmod's commands.",
    "# Written by eng/bump-guest-pins.cs (docs/guest-image-and-test-runner-pins.md); do not edit by hand. A package's path is under",
    "# https://snapshot.ubuntu.com/ubuntu/<snapshot>/; bpftool's is its release's archive.",
    "#",
    "# architecture\tpackage\tversion\tsha256\tpath",
    $"snapshot\t{newSnapshot}",
];
File.WriteAllText(packagesFile, string.Concat(header.Concat(rows).Select(line => line + "\n")));

Write(imageFile, DigestLine, newDigest);
Write(runnerFile, VersionLine, newVersion);
Write(runnerFile, Sha512Line, newSha512);

var moved = new List<string>();
if (newDigest != digest)
    moved.Add($".NET image {newDigest["sha256:".Length..][..12]}");
if (newVersion != version)
    moved.Add($"vstest {newVersion}");
if (newBpftool != bpftool)
    moved.Add($"bpftool {newBpftool}");
if (!samePackages)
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

static string BpftoolUrl(string version, string architecture) =>
    $"https://github.com/libbpf/bpftool/releases/download/v{version}/bpftool-v{version}-{architecture}.tar.gz";

// What the image already has, from dpkg's record in its layers: each package's version, what they provide, and the release they are of.
static async Task<(Dictionary<string, string> Installed, string Codename)> Installed(HttpClient http, string digest, string architecture)
{
    const string Registry = "https://mcr.microsoft.com/v2/dotnet/aspnet";
    async Task<JsonDocument> Manifest(string of)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{Registry}/manifests/{of}");
        request.Headers.Accept.ParseAdd("application/vnd.oci.image.index.v1+json, application/vnd.oci.image.manifest.v1+json, "
            + "application/vnd.docker.distribution.manifest.list.v2+json, application/vnd.docker.distribution.manifest.v2+json");
        using var response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
    }

    using var list = await Manifest(digest);
    var platform = list.RootElement.GetProperty("manifests").EnumerateArray()
        .First(m => m.GetProperty("platform") is var p && p.GetProperty("os").GetString() == "linux" && p.GetProperty("architecture").GetString() == architecture);
    using var manifest = await Manifest(platform.GetProperty("digest").GetString()!);

    string? status = null, release = null;
    foreach (var layer in manifest.RootElement.GetProperty("layers").EnumerateArray())
    {
        var blob = await http.GetByteArrayAsync($"{Registry}/blobs/{layer.GetProperty("digest").GetString()}");
        using var reader = new TarReader(new GZipStream(new MemoryStream(blob), CompressionMode.Decompress));
        while (reader.GetNextEntry() is { } entry)
        {
            var name = entry.Name.StartsWith("./", StringComparison.Ordinal) ? entry.Name[2..] : entry.Name;
            if (entry.DataStream is null || name is not ("var/lib/dpkg/status" or "usr/lib/os-release"))
                continue;
            var content = new StreamReader(entry.DataStream).ReadToEnd();
            if (name == "var/lib/dpkg/status")
                status = content;
            else
                release = content;
        }
    }

    var codename = Regex.Match(release ?? "", "^VERSION_CODENAME=(?<name>[a-z]+)$", RegexOptions.Multiline);
    if (status is null || !codename.Success)
        throw new InvalidOperationException("the image has no dpkg status or no VERSION_CODENAME: it is not the Ubuntu image the guest's packages are for");

    var installed = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var paragraph in Paragraphs(new StringReader(status)))
    {
        if (!paragraph.TryGetValue("Status", out var state) || !state.EndsWith(" installed", StringComparison.Ordinal))
            continue;
        installed[paragraph["Package"]] = paragraph["Version"];
        foreach (var provided in paragraph.GetValueOrDefault("Provides", "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            installed.TryAdd(provided.Split(' ')[0], "");
    }

    return (installed, codename.Groups["name"].Value);
}

// The newest of each package in the release, its updates and its security updates.
static async Task<Dictionary<string, Package>> Available(HttpClient http, string snapshot, string codename, string architecture)
{
    var available = new Dictionary<string, Package>(StringComparer.Ordinal);
    foreach (var suite in new[] { codename, codename + "-updates", codename + "-security" })
    {
        foreach (var component in new[] { "main", "universe" })
        {
            var index = await http.GetByteArrayAsync($"https://snapshot.ubuntu.com/ubuntu/{snapshot}/dists/{suite}/{component}/binary-{architecture}/Packages.gz");
            using var reader = new StreamReader(new GZipStream(new MemoryStream(index), CompressionMode.Decompress));
            foreach (var paragraph in Paragraphs(reader))
            {
                var name = paragraph["Package"];
                if (available.TryGetValue(name, out var other) && Compare(other.Version, paragraph["Version"]) >= 0)
                    continue;
                available[name] = new Package(name, paragraph["Version"], paragraph["SHA256"], paragraph["Filename"],
                    string.Join(", ", new[] { paragraph.GetValueOrDefault("Pre-Depends"), paragraph.GetValueOrDefault("Depends") }.Where(d => d is not null)));
            }
        }
    }

    return available;
}

// What has to be added to what is installed for the wanted packages: each dependency that nothing there satisfies, by the first of its alternatives that the
// archive has.
static List<Package> Resolve(string[] wanted, Dictionary<string, string> installed, Dictionary<string, Package> available)
{
    var chosen = new Dictionary<string, Package>(StringComparer.Ordinal);
    var queue = new Queue<Package>();

    void Take(Package package)
    {
        if (chosen.TryAdd(package.Name, package))
            queue.Enqueue(package);
    }

    foreach (var name in wanted)
        Take(available.TryGetValue(name, out var package) ? package : throw new InvalidOperationException($"the archive has no {name}"));
    while (queue.TryDequeue(out var package))
    {
        foreach (var group in package.Depends.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var alternatives = group.Split('|', StringSplitOptions.TrimEntries)
                .Select(a => Regex.Match(a, @"\A(?<name>[^\s:(\[]+)(:\w+)?(\s*\((?<op><<|<=|=|>=|>>)\s*(?<version>[^)]+)\))?"))
                .Select(m => (Name: m.Groups["name"].Value, Operator: m.Groups["op"].Value, Version: m.Groups["version"].Value))
                .ToList();
            if (alternatives.Any(a => chosen.ContainsKey(a.Name) || installed.TryGetValue(a.Name, out var has) && Satisfies(has, a.Operator, a.Version)))
                continue;
            var found = alternatives.FirstOrDefault(a => available.TryGetValue(a.Name, out var p) && Satisfies(p.Version, a.Operator, a.Version));
            if (found.Name is null)
                throw new InvalidOperationException($"nothing in the archive satisfies '{group}', which {package.Name} needs");
            Take(available[found.Name]);
        }
    }

    return [.. chosen.Values];
}

static bool Satisfies(string version, string relation, string wanted) => relation switch
{
    "" => true,
    "<<" => Compare(version, wanted) < 0,
    "<=" => Compare(version, wanted) <= 0,
    "=" => Compare(version, wanted) == 0,
    ">=" => Compare(version, wanted) >= 0,
    _ => Compare(version, wanted) > 0,
};

// Debian's order of versions (deb-version(7)): the epoch, then the upstream version and the revision, each as runs of characters and of digits in turn.
static int Compare(string left, string right)
{
    static (int Epoch, string Upstream, string Revision) Parts(string version)
    {
        var colon = version.IndexOf(':');
        var epoch = colon < 0 ? 0 : int.Parse(version[..colon], CultureInfo.InvariantCulture);
        var rest = version[(colon + 1)..];
        var hyphen = rest.LastIndexOf('-');
        return hyphen < 0 ? (epoch, rest, "") : (epoch, rest[..hyphen], rest[(hyphen + 1)..]);
    }

    // A tilde sorts before anything, even the end; letters before everything else.
    static int Order(string s, int i) => i >= s.Length || char.IsAsciiDigit(s[i]) ? 0 : s[i] == '~' ? -1 : char.IsAsciiLetter(s[i]) ? s[i] : s[i] + 256;

    static int Part(string a, string b)
    {
        var (i, j) = (0, 0);
        while (i < a.Length || j < b.Length)
        {
            while (i < a.Length && !char.IsAsciiDigit(a[i]) || j < b.Length && !char.IsAsciiDigit(b[j]))
            {
                var difference = Order(a, i) - Order(b, j);
                if (difference != 0)
                    return difference;
                i++;
                j++;
            }

            var (x, y) = (i, j);
            while (i < a.Length && char.IsAsciiDigit(a[i]))
                i++;
            while (j < b.Length && char.IsAsciiDigit(b[j]))
                j++;
            var (first, second) = (a[x..i].TrimStart('0'), b[y..j].TrimStart('0'));
            var numbers = first.Length != second.Length ? first.Length - second.Length : string.CompareOrdinal(first, second);
            if (numbers != 0)
                return numbers;
        }

        return 0;
    }

    var (one, two) = (Parts(left), Parts(right));
    return one.Epoch != two.Epoch ? one.Epoch.CompareTo(two.Epoch)
        : Part(one.Upstream, two.Upstream) is var upstream and not 0 ? upstream
        : Part(one.Revision, two.Revision);
}

// The paragraphs of a control file: "Name: value" lines up to an empty one. A line that goes on with a value is of no field read here.
static IEnumerable<Dictionary<string, string>> Paragraphs(TextReader reader)
{
    var paragraph = new Dictionary<string, string>(StringComparer.Ordinal);
    while (reader.ReadLine() is { } line)
    {
        if (line.Length == 0)
        {
            if (paragraph.Count > 0)
                yield return paragraph;
            paragraph = new(StringComparer.Ordinal);
        }
        else if (line[0] is not (' ' or '\t') && line.IndexOf(':') is var colon and > 0)
        {
            paragraph[line[..colon]] = line[(colon + 1)..].Trim();
        }
    }

    if (paragraph.Count > 0)
        yield return paragraph;
}

internal sealed record Package(string Name, string Version, string Sha256, string Path, string Depends);
