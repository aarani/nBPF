using System.Reflection;
using System.Runtime.CompilerServices;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Finds the BPF object a C# program was compiled to, from the program's type. A project that references the program's project and has Nbpf.Core's
/// build targets carries each object as a resource of its own assembly, named <c>Nbpf/&lt;assembly&gt;/&lt;Type&gt;.bpf.o</c> (<c>build/Nbpf.Core.targets</c>);
/// the assembly is the one the type is in, which is what keeps two programs of the same name in different projects apart.
/// </summary>
internal static class EmbeddedObjects
{
    /// <summary>The resource name of the object <paramref name="program"/> was compiled to: the compiler names a file for the last part of the class's name.</summary>
    internal static string ResourceName(Type program, string extension = ".bpf.o") =>
        $"Nbpf/{program.Assembly.GetName().Name}/{program.Name}{extension}";

    /// <summary>
    /// The object's bytes, from the first assembly that has them. The caller's own assembly is the likely one (it is the project that references the
    /// program), then the entry assembly, then every other assembly that is loaded: a library may load programs for an application that embedded them.
    /// </summary>
    internal static byte[] Read(Type program, Assembly? caller, string extension = ".bpf.o")
    {
        ArgumentNullException.ThrowIfNull(program);
        var name = ResourceName(program, extension);

        foreach (var assembly in Candidates(caller))
        {
            if (assembly.IsDynamic) continue;
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null) continue;

            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }

        var signed = extension == ".bpf.o" ? "" : " and set NbpfSign to \"kernel\", which is what writes a signed loader";
        throw new FileNotFoundException(
            $"No BPF object for {program.FullName} is embedded in any loaded assembly (looked for the resource '{name}'). " +
            "The project that loads it must reference the project that declares the program, and have Nbpf.Core's build targets: they come with the Nbpf.Core and " +
            "Nbpf.Userspace.All packages. The program's project must not have NbpfEnabled or NbpfEmbedObjects set to false" + signed + ".",
            name);
    }

    private static IEnumerable<Assembly> Candidates(Assembly? caller)
    {
        var seen = new HashSet<Assembly>();
        if (caller is not null && seen.Add(caller)) yield return caller;
        if (Assembly.GetEntryAssembly() is { } entry && seen.Add(entry)) yield return entry;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            if (seen.Add(assembly))
                yield return assembly;
    }
}
