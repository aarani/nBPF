// Writes what the compiler knows of the kernel's hooks that the pinned BTF does not say, from the kernel's source. Run with the .NET 10 SDK:
//
//   dotnet run eng/gen-lsm-hooks.cs              rewrites the checked-in files
//   dotnet run eng/gen-lsm-hooks.cs -- --check   fails if they are out of date
//
// src/Nbpf.Compiler/Frontend/LsmHooks.g.cs: the security hooks whose answer is a bool and not an errno, which bounds what an LSM program on one may return.
// That is the kernel's set bool_lsm_hooks (kernel/bpf/bpf_lsm.c), which no header and no BTF says: the hooks in it return int, as the others do. So it is read
// from the source of the release the pinned BTF is of.
//
// src/Nbpf.Compiler/Frontend/PrototypeChanges.g.cs: the security hooks (include/linux/lsm_hook_defs.h) and security_* functions (include/linux/security.h) whose
// parameters are others on a release after the pinned one, which the compiler types a program by where --target-kernel is that new.
//
// The source files are downloaded once, into artifacts/kernel-source/ (git-ignored; CI caches it), from the git.kernel.org tree eng/fetch-uapi.sh reads, and each
// has to have the sha256 pinned below for its release, downloaded now or cached.
#:project ../src/Nbpf.Btf/Nbpf.Btf.csproj
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Nbpf.Btf;

var root = FindRoot(Directory.GetCurrentDirectory());
var output = Path.Combine(root, "src", "Nbpf.Compiler", "Frontend", "LsmHooks.g.cs");
var changesOutput = Path.Combine(root, "src", "Nbpf.Compiler", "Frontend", "PrototypeChanges.g.cs");

// The pinned BTF's name says which release it is of: vmlinux-ubuntu-7.0.0-48-generic-amd64 is v7.0.
var pinned = Directory.GetFiles(Path.Combine(root, "eng", "vmlinux"), "vmlinux-*.btf.gz").Single();
var release = Regex.Match(Path.GetFileName(pinned), @"-(?<major>\d+)\.(?<minor>\d+)\.\d+-");
if (!release.Success)
    return Fail($"no kernel release in the name of {Path.GetFileName(pinned)}");
var tag = $"v{release.Groups["major"].Value}.{release.Groups["minor"].Value}";

// kernel/bpf/bpf_lsm.c of each release the pinned BTF has been of: a new one is added with the BTF.
var pins = new Dictionary<string, string>
{
    ["v7.0"] = "feb36a1e27ebe7ed38bdb3b211a124ee33bb05d1e468276f59e1c2c313d311a0",
};

// The two headers of the release the pinned BTF is of and of every release after it that the compiler knows of, oldest first: a new one is added here.
var headers = new (string Tag, string Hooks, string Security)[]
{
    ("v7.0", "d3600e4af1f45c98f2bc1a77906d66298c8a60ae1ede811410f0f84d438abae3", "e4e61e06340b8c695a130da0cc90d1a46c28aecf32378370e39e871550dc15e2"),
    ("v7.1", "43356dbf5ecdbeb42d2946d2d29e9a47ee5aaf50bbaa40488aa6fb4c14e15cd8", "f0899dbbc2d8dfff5d5c3b1d5c320b9e83dfc8553d712bf9da3364678e5cbf9e"),
    ("v7.2", "ca2e2c70c2e96211831e848452ddfb44bb7559fb774deb8d745d89eb2bc582a7", "263740c965f34f9363fc8d2a673b0826e27a21376e896ac2ed5b8859f4fecfcf"),
    ("v7.3", "ca2e2c70c2e96211831e848452ddfb44bb7559fb774deb8d745d89eb2bc582a7", "263740c965f34f9363fc8d2a673b0826e27a21376e896ac2ed5b8859f4fecfcf"),
    ("v7.4", "1d5f2b60418c09d486503bffdf0b77e4470afd36719bd63573c93aeee51cefbd", "378f6e707012295761130be1c5db823e1625a46cdbc2c259abcfa19be37bbfee"),
};

if (!pins.TryGetValue(tag, out var sha256))
    return Fail($"no sha256 pinned for kernel/bpf/bpf_lsm.c at {tag}: add it to eng/gen-lsm-hooks.cs");
var first = Array.FindIndex(headers, h => h.Tag == tag);
if (first < 0)
    return Fail($"no headers pinned at {tag}: add them to eng/gen-lsm-hooks.cs");

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(1) };
// git.kernel.org refuses a request that names no client (403).
http.DefaultRequestHeaders.UserAgent.ParseAdd("kernel-source-fetch/1.0");

// A file of the kernel's tree at a release, with the sha256 it has to have.
async Task<string> Source(string file, string release, string hash)
{
    var name = Path.GetFileNameWithoutExtension(file);
    var cached = Path.Combine(root, "artifacts", "kernel-source", $"{name}-{release}{Path.GetExtension(file)}");
    bool Pinned(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content)) == hash;
    if (File.Exists(cached) && Pinned(File.ReadAllBytes(cached)))
        return File.ReadAllText(cached);

    var url = $"https://git.kernel.org/pub/scm/linux/kernel/git/torvalds/linux.git/plain/{file}?h={release}";
    byte[] downloaded;
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            downloaded = await http.GetByteArrayAsync(url);
            break;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            if (attempt == 4)
                throw new InvalidOperationException($"cannot download {url}: {e.Message}");
            await Task.Delay(TimeSpan.FromSeconds(5 * attempt));
        }
    }

    if (!Pinned(downloaded))
        throw new InvalidOperationException($"{url} is not the file pinned in eng/gen-lsm-hooks.cs (sha256 {hash})");
    Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
    File.WriteAllBytes(cached, downloaded);
    return Encoding.UTF8.GetString(downloaded);
}

var set = Regex.Match(await Source("kernel/bpf/bpf_lsm.c", tag, sha256), @"BTF_SET_START\(bool_lsm_hooks\)(?<body>.*?)BTF_SET_END\(bool_lsm_hooks\)", RegexOptions.Singleline);
if (!set.Success)
    return Fail($"no bool_lsm_hooks set in kernel/bpf/bpf_lsm.c at {tag}: the rule has changed, and this generator with it");
// Some are under #ifdef CONFIG_...: a kernel without the option has no such hook, so all of them are listed.
var hooks = Regex.Matches(set.Groups["body"].Value, @"BTF_ID\(func,\s*bpf_lsm_(?<hook>\w+)\)").Select(m => m.Groups["hook"].Value).Order(StringComparer.Ordinal).ToList();
if (hooks.Count == 0)
    return Fail($"the bool_lsm_hooks set of {tag} has no hooks");

var bytes = new MemoryStream();
using (var gzip = new GZipStream(File.OpenRead(pinned), CompressionMode.Decompress))
    gzip.CopyTo(bytes);
var graph = BtfReader.Read(bytes.ToArray());
foreach (var hook in hooks)
    if (graph.Find("bpf_lsm_" + hook, BtfKind.Func) is null)
        return Fail($"'{hook}' is in bool_lsm_hooks at {tag} and is no hook of the pinned BTF");

var file = new StringBuilder();
file.AppendLine("// <auto-generated>");
file.AppendLine($"//   Generated by eng/gen-lsm-hooks.cs from the set bool_lsm_hooks of kernel/bpf/bpf_lsm.c at {tag}. Do not edit.");
file.AppendLine("//   The names are the Linux kernel's, which is GPL-2.0, as is this repository (LICENSE, REUSE.toml).");
file.AppendLine("// </auto-generated>");
file.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
file.AppendLine("namespace Nbpf.Compiler.Frontend;");
file.AppendLine();
file.AppendLine("internal static class LsmHooks");
file.AppendLine("{");
file.AppendLine("    /// <summary>The hooks whose answer is a bool, 0 or 1, and not 0 or a negative errno.</summary>");
file.AppendLine($"    internal static readonly string[] Bool = [{string.Join(", ", hooks.Select(h => $"\"{h}\""))}];");
file.AppendLine("}");

// The hooks and security functions whose parameters differ from the release before, for those the pinned BTF has: what it does not have, the compiler cannot type.
var changes = new List<(Version Since, string Function, List<(string Type, string Name)> Parameters)>();
var before = Signatures(await Source("include/linux/lsm_hook_defs.h", tag, headers[first].Hooks), await Source("include/linux/security.h", tag, headers[first].Security));
foreach (var (newer, hooksHash, securityHash) in headers[(first + 1)..])
{
    var now = Signatures(await Source("include/linux/lsm_hook_defs.h", newer, hooksHash), await Source("include/linux/security.h", newer, securityHash));
    foreach (var (function, signature) in now.OrderBy(s => s.Key, StringComparer.Ordinal))
    {
        if (!before.TryGetValue(function, out var was) || graph.Find(function, BtfKind.Func) is null)
            continue;
        if (was.Parameters.Select(p => p.Type).SequenceEqual(signature.Parameters.Select(p => p.Type)))
            continue;
        if (was.Return != signature.Return)
            return Fail($"{function} returns '{signature.Return}' at {newer} and '{was.Return}' before: the compiler takes the return type from the pinned BTF");
        changes.Add((System.Version.Parse(newer[1..]), function, signature.Parameters));
    }

    before = now;
}

var table = new StringBuilder();
table.AppendLine("// <auto-generated>");
table.AppendLine($"//   Generated by eng/gen-lsm-hooks.cs from include/linux/lsm_hook_defs.h and include/linux/security.h at {tag} to {headers[^1].Tag}. Do not edit.");
table.AppendLine("//   The names and types are the Linux kernel's, which is GPL-2.0, as is this repository (LICENSE, REUSE.toml).");
table.AppendLine("// </auto-generated>");
table.AppendLine("// SPDX-License-Identifier: GPL-2.0-only");
table.AppendLine("using Nbpf.Compiler.Helpers;");
table.AppendLine();
table.AppendLine("namespace Nbpf.Compiler.Frontend;");
table.AppendLine();
table.AppendLine("internal static class PrototypeChanges");
table.AppendLine("{");
table.AppendLine($"    /// <summary>The security hooks and security_* functions whose parameters are others from a release after {tag[1..]} on, oldest release first.</summary>");
table.AppendLine("    internal static readonly (KernelVersion Since, string Function, (string Type, string Name)[] Parameters)[] All =");
table.AppendLine("    [");
foreach (var (since, function, parameters) in changes)
    table.AppendLine($"        (new({since.Major}, {since.Minor}), \"{function}\", [{string.Join(", ", parameters.Select(p => $"(\"{p.Type}\", \"{p.Name}\")"))}]),");
table.AppendLine("    ];");
table.AppendLine("}");

var outputs = new[] { (Path: output, Content: file.ToString().ReplaceLineEndings("\n")), (Path: changesOutput, Content: table.ToString().ReplaceLineEndings("\n")) };
if (args.Contains("--check"))
{
    var stale = outputs.Where(o => !File.Exists(o.Path) || File.ReadAllText(o.Path) != o.Content).Select(o => Path.GetRelativePath(root, o.Path)).ToList();
    if (stale.Count > 0)
        return Fail($"out of date: {string.Join(", ", stale)}; rerun dotnet run eng/gen-lsm-hooks.cs");
    Console.WriteLine("the LSM hook tables are up to date");
    return 0;
}

foreach (var (path, content) in outputs)
    File.WriteAllText(path, content);
Console.WriteLine($"wrote {outputs.Length} files: {hooks.Count} bool hooks, {changes.Count} changed prototypes");
return 0;

// Every hook (as the function a program attaches to, bpf_lsm_<hook>) and security_* function of the two headers: what it returns and takes, without qualifiers.
static Dictionary<string, (string Return, List<(string Type, string Name)> Parameters)> Signatures(string hookDefinitions, string securityHeader)
{
    var found = new Dictionary<string, (string Return, List<(string Type, string Name)> Parameters)>(StringComparer.Ordinal);
    var hooks = Regex.Matches(hookDefinitions, @"^LSM_HOOK\(\s*(?<return>[^,]+?)\s*,\s*[^,]+?,\s*(?<name>\w+)\s*,(?<parameters>[^()]*)\)", RegexOptions.Multiline);
    if (hooks.Count != Regex.Matches(hookDefinitions, @"^LSM_HOOK\(", RegexOptions.Multiline).Count || hooks.Count < 200)
        throw new InvalidOperationException("lsm_hook_defs.h has a hook this generator does not read");
    foreach (Match hook in hooks)
        found["bpf_lsm_" + hook.Groups["name"].Value] = (Type(hook.Groups["return"].Value), Parameters(hook.Groups["parameters"].Value));

    // The first declaration of a name is the one of a kernel with the security framework; the stubs of one without follow it.
    var functions = Regex.Matches(securityHeader,
        @"^(?:(?:extern|static|inline)\s+)*(?<return>(?:(?:const|struct|enum|unsigned|long)\s+)*\w+(?:\s*\*)*)\s*\b(?<name>security_\w+)\s*\((?<parameters>[^()]*)\)", RegexOptions.Multiline);
    if (functions.Count < 200)
        throw new InvalidOperationException("security.h no longer declares its functions as this generator reads them");
    foreach (Match function in functions)
        found.TryAdd(function.Groups["name"].Value, (Type(function.Groups["return"].Value), Parameters(function.Groups["parameters"].Value)));
    return found;

    static string Type(string text) => Regex.Replace(Regex.Replace(text.Replace("*", " * ", StringComparison.Ordinal), @"\b(const|extern|static|inline|__user|__rcu)\b", ""), @"\s+", " ").Trim();

    static List<(string Type, string Name)> Parameters(string text) => text.Trim() == "void" ? [] : [.. text.Split(',').Select(parameter =>
    {
        var parts = Regex.Match(Type(parameter), @"^(?<type>.*[ *])(?<name>\w+)$");
        return parts.Success ? (parts.Groups["type"].Value.Trim(), parts.Groups["name"].Value) : (Type(parameter), "");
    })];
}
static int Fail(string message)
{
    Console.Error.WriteLine("gen-lsm-hooks: " + message);
    return 1;
}

static string FindRoot(string from)
{
    for (var directory = new DirectoryInfo(from); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            return directory.FullName;
    return from;
}
