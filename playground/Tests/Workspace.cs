using System.Runtime.CompilerServices;

namespace Nbpf.Playground.Tests;

/// <summary>The reference folder the playground serves, put together from this machine's build, and the workspaces the site's buttons open.</summary>
internal static class Workspace
{
    internal static readonly string Root = Find(Here());

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static string Find(string directory) => File.Exists(Path.Combine(directory, "nBPF.sln")) ? directory : Find(Path.GetDirectoryName(directory)!);

    internal static readonly Lazy<string> References = new(() =>
    {
        var target = Directory.CreateTempSubdirectory("nbpf-playground-refs-").FullName;
        var groups = Path.Combine(Root, "artifacts", "kernel-types");
        Assert.True(Directory.Exists(groups), "Run eng/build-kernel-types.sh first: the playground references every kernel types package.");
        foreach (var assembly in Directory.GetFiles(groups, "Nbpf.Kernel.Types.*.dll"))
            File.Copy(assembly, Path.Combine(target, Path.GetFileName(assembly)), true);
        foreach (var name in new[] { "Nbpf.Kernel", "Nbpf.Kernel.Types", "Nbpf.Core", "Nbpf.Btf", "Nbpf.Elf" })
            File.Copy(Path.Combine(AppContext.BaseDirectory, name + ".dll"), Path.Combine(target, name + ".dll"), true);
        foreach (var assembly in FrameworkReferences())
            File.Copy(assembly, Path.Combine(target, Path.GetFileName(assembly)), true);
        return target;
    });

    private static IEnumerable<string> FrameworkReferences()
    {
        // <dotnet>/shared/Microsoft.NETCore.App/<version>/ -> <dotnet>/packs/Microsoft.NETCore.App.Ref/<version>/ref/net10.0
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var packs = Path.GetFullPath(Path.Combine(runtime, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref"));
        var pack = Directory.GetDirectories(packs, "10.*").Order(StringComparer.Ordinal).Last();
        return File.ReadAllLines(Path.Combine(Root, "playground", "framework-references.txt")).Where(l => l.Length > 0 && l[0] != '#')
            .Select(name => Path.Combine(pack, "ref", "net10.0", name + ".dll"));
    }

    internal static string Work() => Directory.CreateTempSubdirectory("nbpf-playground-work-").FullName;

    /// <summary>A tutorial chapter: the tutorial's one kernel project, and the chapter's application.</summary>
    internal static Dictionary<string, string> Chapter(string name)
    {
        var tutorial = Path.Combine(Root, "examples", "Tutorial");
        var files = Directory.GetFiles(Path.Combine(tutorial, "Kernel"), "*.cs").ToDictionary(f => "Kernel/" + Path.GetFileName(f), File.ReadAllText);
        files.Add("Host/Program.cs", File.ReadAllText(Path.Combine(tutorial, "Host." + name, "Program.cs")));
        return files;
    }
}
