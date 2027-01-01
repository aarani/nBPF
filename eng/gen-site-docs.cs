// Prepares the Markdown the website (website/, a Docusaurus site) is built from. eng/gen-site-docs.sh runs it after DefaultDocumentation has written the API pages.
//
//   dotnet run eng/gen-site-docs.cs
//
// 1. The API pages (website/docs/api/<library>/*.md) get the front matter Docusaurus wants: a title (DefaultDocumentation's first heading is a breadcrumb, which
//    would otherwise make every page "Nbpf.Kernel"), a sidebar label and the library's sidebar category.
// 2. The repository's own Markdown files become the guide (website/docs/guide/): README.md is "Overview", then examples/README.md and every file under
//    docs/. A link to one of them stays a link between pages; a link to anything else in the repository (a source file, a script) becomes the
//    file on GitHub. They are the "Project" section of the site.
// 3. The pages written by hand for people learning (website/docs/learn/) are checked, not written: a code block that follows a line `<!-- sample: path -->` has to
//    be, line for line, the file at that path or a part of it. The tutorial's code is examples/Tutorial, which CI builds and runs (eng/tutorial-smoke.sh), so what a
//    page shows is what was run. A block that has drifted from its file stops this script.
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.Text;
using System.Text.RegularExpressions;

var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "nBPF.sln"))) root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("run from inside the repository");

// On every page of the kernel types: they are the kernel's, and the kernel's license is not nBPF's to change.
const string Notice = "> **GPL-2.0-only.** The structure and field names, sizes and offsets in this section are the Linux kernel's, taken from its BTF, and the kernel is licensed GPL-2.0. "
    + "These types are `SPDX-License-Identifier: GPL-2.0-only`, as is the whole of nBPF. See [the notice](https://github.com/aarani/nBPF/blob/main/src/Nbpf.Kernel.Types/NOTICE.md) and the [license](https://github.com/aarani/nBPF/blob/main/LICENSE).";
const string GitHub = "https://github.com/aarani/nBPF/blob/main/";
var docs = Path.Combine(root, "website", "docs");

// ---- the API pages --------------------------------------------------------------------------------------------------------------------------------------------
var libraries = new[] { "Nbpf.Core", "Nbpf.Extensions.Hosting", "Nbpf.Kernel", "Nbpf.Testing", "Nbpf.Btf", "Nbpf.Elf", "Nbpf.Kernel.Types" };
const string Types = "Nbpf.Kernel.Types";
var kinds = new Regex(@" (Class|Struct|Enum|Interface|Delegate|Namespace|Record)$");
for (var i = 0; i < libraries.Length; i++)
{
    var dir = Path.Combine(docs, "api", libraries[i]);
    if (!Directory.Exists(dir)) throw new InvalidOperationException($"{dir} is missing: eng/gen-site-docs.sh writes it");
    File.WriteAllText(Path.Combine(dir, "_category_.json"),
        $$"""{ "label": "{{libraries[i]}}{{(libraries[i] == Types ? " (GPL-2.0)" : "")}}", "position": {{i + 1}}, "collapsed": {{(i == 0 ? "false" : "true")}} }""" + "\n");
    if (libraries[i] == Types) CondenseKernelTypes(dir);
    // The assembly page (index.md) only lists the namespaces, and Docusaurus makes it the route of the folder, which is the route of the library's own namespace page, the
    // one that lists the types. So the namespace page is the library's page, and what linked to the assembly page links to it.
    File.Delete(Path.Combine(dir, "index.md"));
    foreach (var file in Directory.EnumerateFiles(dir, "*.md"))
    {
        var text = File.ReadAllText(file).Replace("(index.md 'index')", $"({libraries[i]}.md '{libraries[i]}')")
            .Replace("<a name='", "<a id='"); // Docusaurus finds the targets of #anchors by id, DefaultDocumentation writes name
        var heading = text.Split('\n').FirstOrDefault(l => l.StartsWith("## "));
        if (heading is null) continue;
        var title = Unescape(heading[3..].Trim());
        if (libraries[i] == Types) text = Notice + "\n\n" + text;
        var isNamespace = title.EndsWith(" Namespace");
        var label = isNamespace ? title[..^" Namespace".Length] : kinds.Replace(title, "");
        var front = new StringBuilder("---\n");
        front.Append("title: ").Append(Quote(title)).Append('\n');
        front.Append("hide_title: true\n"); // the page has its own heading
        front.Append("sidebar_label: ").Append(Quote(label)).Append('\n');
        front.Append("---\n\n");
        File.WriteAllText(file, front + text);
    }
}

// ---- the guide ------------------------------------------------------------------------------------------------------------------------------------------------
var guide = Path.Combine(docs, "guide");
Directory.CreateDirectory(guide);
// repository file, page name (its address under /guide), title (null: the file's own heading), position
var pages = new List<(string File, string Page, string? Title, int Position)>
{
    ("README.md", "overview", "Overview", 1),
    ("docs/README.md", "docs", null, 2),
    ("examples/README.md", "examples", "Examples", 3),
};
foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
{
    var name = Path.GetRelativePath(root, file).Replace('\\', '/');
    if (name != "docs/README.md") pages.Add((name, name[..^3], null, 10));
}
var pageOf = pages.ToDictionary(p => p.File, p => "/guide/" + p.Page);
var link = new Regex(@"\]\((?<path>[^)\s#]+)(?<anchor>#[^)\s]*)?(?<title>\s+""[^""]*"")?\)");
foreach (var (file, page, title, position) in pages)
{
    var dir = Path.GetDirectoryName(file) ?? "";
    var text = File.ReadAllText(Path.Combine(root, file));
    text = link.Replace(text, m =>
    {
        var path = m.Groups["path"].Value;
        if (Regex.IsMatch(path, @"^([a-z][a-z0-9+.-]*:|/)", RegexOptions.IgnoreCase)) return m.Value; // a URL
        var repoPath = Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(root, dir, path))).Replace('\\', '/');
        if (repoPath == "docs") repoPath = "docs/README.md";
        var target = pageOf.TryGetValue(repoPath, out var p) ? p : GitHub + repoPath;
        return $"]({target}{m.Groups["anchor"].Value}{m.Groups["title"].Value})";
    });
    // A page with no title of its own is named by its heading, which Docusaurus then does not write twice.
    var named = title is null ? "" : $"title: {Quote(title)}\n";
    var ownHeading = file == "README.md" ? "hide_title: true\n" : ""; // it opens with the logo and the name, so the title is not written above them
    var label = title ?? text.Split('\n')[0].TrimStart('#', ' ');
    var front = $"---\n{named}{ownHeading}sidebar_label: {Quote(label)}\nsidebar_position: {position}\nslug: /guide/{page}\ncustom_edit_url: {GitHub}{file}\n---\n\n";
    var output = Path.Combine(guide, page + ".md");
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    File.WriteAllText(output, front + text);
}
File.WriteAllText(Path.Combine(guide, "_category_.json"), """{ "label": "Project", "position": 1 }""" + "\n");
// the folders of docs/ are the sidebar's groups
foreach (var (folder, label, position) in new[] { ("docs", "Topics", 4), ("docs/loader", "The loader", 11), ("docs/attach", "Attaching programs", 12),
    ("docs/compiler", "The C# to BPF compiler", 13), ("docs/design-time", "Design-time surfaces", 14), ("docs/testing", "Testing", 15) })
{
    var path = Path.Combine(guide, folder);
    if (Directory.Exists(path)) File.WriteAllText(Path.Combine(path, "_category_.json"), $"{{ \"label\": \"{label}\", \"position\": {position} }}\n");
}

// ---- the learning pages: their samples are the files they name -------------------------------------------------------------------------------------------------
var sampleBlock = new Regex(@"<!-- sample: (?<file>\S+) -->\n```[^\n]*\n(?<code>.*?)\n```", RegexOptions.Singleline);
var sampleCount = 0;
var drifted = new List<string>();
foreach (var learnPage in Directory.EnumerateFiles(Path.Combine(docs, "learn"), "*.md", SearchOption.AllDirectories).Order())
{
    foreach (Match block in sampleBlock.Matches(File.ReadAllText(learnPage).Replace("\r\n", "\n")))
    {
        sampleCount++;
        var sampleFile = Path.Combine(root, block.Groups["file"].Value);
        var source = File.Exists(sampleFile) ? "\n" + File.ReadAllText(sampleFile).Replace("\r\n", "\n").TrimEnd('\n') + "\n" : null;
        if (source is null || !source.Contains("\n" + block.Groups["code"].Value.TrimEnd('\n') + "\n"))
            drifted.Add($"{Path.GetRelativePath(root, learnPage)}: the block after `sample: {block.Groups["file"].Value}` is not " + (source is null ? "a file" : "in that file"));
    }
}

if (drifted.Count > 0)
{
    foreach (var line in drifted) Console.Error.WriteLine("error: " + line);
    return 1;
}

// ---- the availability matrix ----------------------------------------------------------------------------------------------------------------------------------
// website/src/data/availability.json, which the page website/src/pages/availability.js shows. What is known comes from the repository, and the page says which is which:
//  - every helper's id, name and first release: the compiler's table, read from the kernel's headers (eng/gen-helpers.cs);
//  - which program types may call it, measured by loading a program that calls it, on the kernels in eng/helper-probes (eng/gen-helper-probes.sh);
//  - the first release of every map type and program type the loader knows (KernelFeatureCatalog.cs);
//  - the kernels CI runs the tests on, and which of them also run the compiler's tests (the matrix of .github/workflows/live-kernels.yml).
{
    var helperRows = Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "Nbpf.Compiler", "Helpers", "HelperTable.g.cs")), @"new\((?<id>\d+), ""(?<name>\w+)"", new\((?<major>\d+), (?<minor>\d+)\)")
        .Select(m => new { id = int.Parse(m.Groups["id"].Value), name = "bpf_" + m.Groups["name"].Value, since = $"{m.Groups["major"].Value}.{m.Groups["minor"].Value}" }).ToList();

    var probed = new List<(string release, string kernel)>();
    var allowed = new Dictionary<string, Dictionary<string, int[]>>(); // kernel -> program type -> helper ids
    foreach (var file in Directory.GetFiles(Path.Combine(root, "eng", "helper-probes"), "*.txt").OrderBy(f => f))
    {
        var release = Path.GetFileName(file).Split('-')[0];            // 6.8.12
        var short_ = string.Join('.', release.Split('.').Take(2));      // 6.8
        probed.Add((release, short_));
        // A line for one hook of a type (`CgroupSockopt/setsockopt`) adds to the type: the matrix says what a program of the type may call at some hook.
        allowed[short_] = File.ReadAllLines(file).Where(l => l.Contains(':')).GroupBy(l => l[..l.IndexOf(':')].Split('/')[0]).ToDictionary(
            g => g.Key,
            g => g.SelectMany(l => l[(l.IndexOf(':') + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .SelectMany(r => r.Split('-') is [var a, var b] ? Enumerable.Range(int.Parse(a), int.Parse(b) - int.Parse(a) + 1) : [int.Parse(r)]).Distinct().Order().ToArray());
    }

    var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "live-kernels.yml"));
    var ci = Regex.Matches(workflow, @"- kernel: ""?(?<k>[\d.]+)""?\s+compiler-tests: (?<c>true|false)")
        .Select(m => new { release = m.Groups["k"].Value, kernel = string.Join('.', m.Groups["k"].Value.Split('.').Take(2)), compilerTests = m.Groups["c"].Value == "true" }).ToList();

    // The kernels that are columns: every one CI runs and every one probed, oldest first.
    var kernels = ci.Select(c => c.kernel).Union(allowed.Keys).Distinct()
        .OrderBy(k => int.Parse(k.Split('.')[0])).ThenBy(k => int.Parse(k.Split('.')[1])).ToList();

    var catalog = File.ReadAllText(Path.Combine(root, "src", "Nbpf.Core", "Features", "KernelFeatureCatalog.cs"));
    object[] Section(string field, string prefix) => Regex.Matches(catalog[catalog.IndexOf($"{field} = new()", StringComparison.Ordinal)..].Split("};")[0],
            @"\(""(?<name>" + prefix + @"\w+)"", ""(?<since>[\d.]+)""\)")
        .Select(m => (object)new { name = m.Groups["name"].Value, since = m.Groups["since"].Value }).ToArray();

    var json = System.Text.Json.JsonSerializer.Serialize(new
    {
        kernels = kernels.Select(k => new
        {
            kernel = k,
            release = ci.FirstOrDefault(c => c.kernel == k)?.release ?? probed.First(p => p.kernel == k).release,
            ci = ci.Any(c => c.kernel == k),
            compilerTests = ci.FirstOrDefault(c => c.kernel == k)?.compilerTests ?? false,
            measured = allowed.ContainsKey(k),
        }),
        programTypes = allowed.Values.SelectMany(d => d.Keys).Distinct().Order().ToArray(),
        helpers = helperRows.Select(h => new
        {
            h.id, h.name, h.since,
            // for each kernel measured: the program types that may call it
            allowed = allowed.ToDictionary(k => k.Key, k => k.Value.Where(t => t.Value.Contains(h.id)).Select(t => t.Key).Order().ToArray()),
        }),
        maps = Section("Maps", "BPF_MAP_TYPE_"),
        programs = Section("Programs", "BPF_PROG_TYPE_"),
    }, new System.Text.Json.JsonSerializerOptions { WriteIndented = false });
    Directory.CreateDirectory(Path.Combine(root, "website", "src", "data"));
    File.WriteAllText(Path.Combine(root, "website", "src", "data", "availability.json"), json);
    Console.WriteLine($"availability: {helperRows.Count} helpers, {allowed.Count} kernels measured, {kernels.Count} columns");
}

Console.WriteLine($"site docs: {libraries.Length} libraries, {pages.Count} project pages, {sampleCount} samples of the learning pages checked");
return 0;

// ---- the kernel's structures -------------------------------------------------------------------------------------------------------------------------------
// Nbpf.Kernel.Types has a marker type for every structure of the kernel's BTF, about twelve thousand, and a page for each would be a site of 48 MiB with the sidebar of every page listing all of them.
// A marker has no more to say than the kernel declaration it stands for, so they are one table (structures.md), and the pages that are left, the accessors of the curated structures,
// link to the table. The library's page is written here: the generated one for the namespace lists all of them.
static void CondenseKernelTypes(string dir)
{
    File.Delete(Path.Combine(dir, "Nbpf.Kernel.md"));
    var structs = CondenseStructs(dir);
    var markers = new Dictionary<string, (string Kind, string Summary)>();
    var marker = new Regex(@"^Vmlinux\.(?<name>[A-Za-z0-9_]+)\.md$");
    foreach (var file in Directory.EnumerateFiles(dir, "Vmlinux.*.md").ToList())
    {
        var m = marker.Match(Path.GetFileName(file));
        if (!m.Success) continue;
        var lines = File.ReadAllLines(file);
        if (lines.Any(l => l.StartsWith("### ") && !l.StartsWith("### [")) ) continue; // it has members: it keeps its page
        var h = Array.FindIndex(lines, l => l.StartsWith("## "));
        var fence = Array.FindIndex(lines, h + 1, l => l.StartsWith("```"));
        var summary = string.Join(" ", lines[(h + 1)..fence].Select(l => l.Trim()).Where(l => l.Length > 0));
        markers[m.Groups["name"].Value] = (lines[h].Split(' ')[^1], summary.Replace("|", "\\|"));
        File.Delete(file);
    }

    var table = new StringBuilder();
    table.Append($"---\ntitle: \"Kernel structures\"\nsidebar_label: \"Kernel structures ({markers.Count:N0})\"\nsidebar_position: 1\nhide_title: true\n---\n\n");
    table.Append(Notice).Append("\n\n# Kernel structures\n\n");
    table.Append($"The {markers.Count:N0} structures, unions and enumerations of the kernel's BTF (Ubuntu 26.04's Linux 7.0, x86_64), each a type in `Nbpf.Kernel.Vmlinux` that a program names to read a kernel pointer with CO-RE: ");
    table.Append("`KPtr<Vmlinux.TaskStruct>`. The left column is the C# name and the right one the kernel's declaration. The fields of the common ones (`task_struct` and what it embeds, `sk_buff`) have typed accessors, which ");
    table.Append("are in the other pages of this section; those of all the rest are in the `Nbpf.Kernel.Types.*` packages, by subsystem. Use your browser's search (or the site's) to find one.\n\n");
    table.Append("| Type | Kernel declaration |\n|---|---|\n");
    foreach (var (name, (_, summary)) in markers.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Key, StringComparer.Ordinal))
        table.Append($"| <a id=\"{name}\"></a>`{name}` | {summary} |\n");
    File.WriteAllText(Path.Combine(dir, "structures.md"), table.ToString());

    var overview = $"""
        ---
        title: "Nbpf.Kernel.Types"
        sidebar_label: "Overview"
        hide_title: true
        ---

        {Notice}

        # Nbpf.Kernel.Types

        The kernel's own structures, for programs that read kernel memory (tracing, CO-RE). Everything generated here is derived from the BTF of Ubuntu 26.04's Linux 7.0.0-48-generic for x86_64: the names of
        kernel structures and their fields, their sizes and their offsets. The Linux kernel is licensed GPL-2.0, and these types are `SPDX-License-Identifier: GPL-2.0-only`, which is also the license of nBPF as a whole.
        No text from the kernel's source is copied: BTF has none, and the documentation comments are this project's own words.
        Read [the notice](https://github.com/aarani/nBPF/blob/main/src/Nbpf.Kernel.Types/NOTICE.md) before you reference the package.

        - [Kernel structures](structures.md): a type for each of the {markers.Count:N0} structures, as one table.
        - [Value types](structs.md): the layout of {structs.Count:N0} of them in `Nbpf.Kernel.Structs`, packet headers such as `Ethhdr` and `Iphdr` among them, as one table.
        - [Vmlinux](Vmlinux.md): the static class every one of them is nested in, with the helpers that need more than a BTF can say.
        - The accessors of the structures a program most often reads: `TaskStructAccessors`, `SkBuffAccessors`, `SchedEntityAccessors`, `PtRegsAccessors` and the others in the sidebar.

        The accessors of the other structures are in packages named for what is in them (`Nbpf.Kernel.Types.Net`, `.Fs`, `.Mm`, `.Sched`, `.Block`, `.Trace`, `.Bpf`, `.Security`, `.Drivers`, `.Virt`, `.Arch`, `.Misc`),
        generated from the same BTF at build time, with the same origin and the same license. The `Nbpf.Kernel.All` package brings all of them.
        """;
    File.WriteAllText(Path.Combine(dir, "Nbpf.Kernel.Types.md"), overview);

    // What linked to a marker or a value type links to its row, and what linked to the namespace page, to the library's.
    var names = markers.Keys.ToHashSet();
    var markerLink = new Regex(@"\]\(Vmlinux\.(?<name>[A-Za-z0-9_]+)\.md(#[^)\s]*)?");
    var structLink = new Regex(@"\]\((?<name>[A-Za-z0-9_.]+)\.md(#[^)\s]*)?");
    foreach (var file in Directory.EnumerateFiles(dir, "*.md"))
    {
        if (Path.GetFileName(file) is "structures.md" or "structs.md") continue;
        var text = File.ReadAllText(file);
        var changed = markerLink.Replace(text, m => names.Contains(m.Groups["name"].Value) ? $"](structures.md#{m.Groups["name"].Value}" : m.Value)
            .Replace("](Nbpf.Kernel.md", "](Nbpf.Kernel.Types.md")
            .Replace("](Nbpf.Kernel.Structs.md", "](structs.md");
        changed = structLink.Replace(changed, m => structs.TryGetValue(m.Groups["name"].Value, out var row) ? $"](structs.md#{row}" : m.Value);
        if (changed != text) File.WriteAllText(file, changed);
    }

    // The other libraries' pages link to these types too (Nbpf.Testing hands back a value type), so their links go to the rows as well.
    var outside = new Regex(@"\]\(\.\./Nbpf\.Kernel\.Types/(?<name>[A-Za-z0-9_.]+)\.md(#[^)\s]*)?");
    foreach (var file in Directory.EnumerateDirectories(Path.GetDirectoryName(dir)!).Where(d => d != dir).SelectMany(d => Directory.EnumerateFiles(d, "*.md")))
    {
        var text = File.ReadAllText(file);
        var changed = outside.Replace(text, m =>
        {
            var name = m.Groups["name"].Value;
            if (structs.TryGetValue(name, out var row)) return $"](../Nbpf.Kernel.Types/structs.md#{row}";
            return name.StartsWith("Vmlinux.", StringComparison.Ordinal) && names.Contains(name["Vmlinux.".Length..])
                ? $"](../Nbpf.Kernel.Types/structures.md#{name["Vmlinux.".Length..]}"
                : m.Value;
        });
        if (changed != text) File.WriteAllText(file, changed);
    }
}

// Nbpf.Kernel.Structs has the layout of a structure for nearly every marker that no other package embeds, and a page for each would be as large a site again. They are
// one table (structs.md): the name and the kernel declaration. What the fields are is in the editor (the XML documentation) and in the kernel's own header.
static Dictionary<string, string> CondenseStructs(string dir)
{
    // Page name without the extension -> the row it is found at (a nested type's is its outer type's).
    var pages = new Dictionary<string, string>(StringComparer.Ordinal);
    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var file in Directory.EnumerateFiles(dir, "*.md").ToList())
    {
        var lines = File.ReadAllLines(file);
        if (!lines.Any(l => l.StartsWith(@"### [Nbpf\.Kernel\.Structs]", StringComparison.Ordinal))) continue;
        var name = Path.GetFileNameWithoutExtension(file);
        var outer = name.Split('.')[0];
        pages[name] = outer;
        if (name == outer && !name.StartsWith("Array", StringComparison.Ordinal))
        {
            var h = Array.FindIndex(lines, l => l.StartsWith("## "));
            var fence = Array.FindIndex(lines, h + 1, l => l.StartsWith("```"));
            rows[name] = string.Join(" ", lines[(h + 1)..fence].Select(l => l.Trim()).Where(l => l.Length > 0)).Replace("|", "\\|");
        }

        File.Delete(file);
    }

    File.Delete(Path.Combine(dir, "Nbpf.Kernel.Structs.md"));
    var table = new StringBuilder();
    table.Append($"---\ntitle: \"Value types\"\nsidebar_label: \"Value types ({rows.Count:N0})\"\nsidebar_position: 2\nhide_title: true\n---\n\n");
    table.Append(Notice).Append("\n\n# Value types\n\n");
    table.Append("The layouts of kernel structures in `Nbpf.Kernel.Structs`, with the sizes and offsets of the pinned kernel (Ubuntu 26.04's Linux 7.0, x86_64): packet headers that a program reads with ");
    table.Append("`ctx.Packet.TryRead`, `Has` and `RefAt` or through a pointer (`Ethhdr`, `Iphdr`, `Ipv6hdr`, `Tcphdr`, `Udphdr`, `Icmphdr`), and every other structure that no other package embeds (those are in the ");
    table.Append("`Nbpf.Kernel.Types.*` packages). Fields are PascalCase (`h_proto` is `HProto`), a `__be16`, `__be32` or `__be64` is read and written in host order, and an array is an `Array{n}<T>` indexed by a constant.\n\n");
    table.Append("| Type | Kernel declaration |\n|---|---|\n");
    foreach (var (name, summary) in rows)
        table.Append($"| <a id=\"{name}\"></a>`{name}` | {summary} |\n");
    File.WriteAllText(Path.Combine(dir, "structs.md"), table.ToString());
    return pages;
}

static string Unescape(string s) => Regex.Replace(s, @"\\(.)", "$1");
static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
