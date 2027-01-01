using System.Reflection;
using System.Runtime.Loader;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Finds the BPF object a C# program was compiled to, from the program's type. A project that references the program's project and has Nbpf.Core's
/// build targets carries each object as a resource of its own assembly, named <c>Nbpf/&lt;assembly&gt;/&lt;Type&gt;.bpf.o</c> (<c>build/Nbpf.Core.targets</c>);
/// the assembly is the one the type is in, which is what keeps two programs of the same name in different projects apart. Which assembly the caller is in is
/// not asked: NativeAOT cannot say.
/// </summary>
internal static class EmbeddedObjects
{
    /// <summary>The resource name of the object <paramref name="program"/> was compiled to: the compiler names a file for the last part of the class's name.</summary>
    internal static string ResourceName(Type program) =>
        $"Nbpf/{program.Assembly.GetName().Name}/{program.Name}.bpf.o";

    /// <summary>The object's bytes, from the loaded assemblies that have them, the one <see cref="Choose"/> says.</summary>
    internal static byte[] Read(Type program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var name = ResourceName(program);
        var entry = Assembly.GetEntryAssembly();

        var found = new List<(Assembly Assembly, byte[] Bytes)>();
        var seen = new HashSet<Assembly>();
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Prepend(entry))
        {
            if (assembly is null || assembly.IsDynamic || !seen.Add(assembly)) continue;
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null) continue;

            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            found.Add((assembly, bytes));
        }

        return Choose(program, found, entry) ?? throw new FileNotFoundException(
            $"No BPF object for {program.FullName} is embedded in any loaded assembly (looked for the resource '{name}'). " +
            "The project that loads it must reference the project that declares the program, and have Nbpf.Core's build targets: they come with the Nbpf.Core and " +
            "Nbpf.Userspace.All packages. The program's project must not have NbpfEnabled or NbpfEmbedObjects set to false.",
            name);
    }

    /// <summary>
    /// Which of the copies <paramref name="found"/> to take, or null when there is none. The assemblies of the load context the program's assembly is in
    /// are looked at first, and those of other contexts only when none of them has it. Among either, the entry assembly's copy is taken when it has one:
    /// it is the application, whose build embeds the objects of the program projects it references. Without it, the copies have to be the same.
    /// </summary>
    /// <exception cref="InvalidOperationException">The copies differ, and none is the entry assembly's: which was meant cannot be told.</exception>
    internal static byte[]? Choose(Type program, IReadOnlyList<(Assembly Assembly, byte[] Bytes)> found, Assembly? entry)
    {
        var context = AssemblyLoadContext.GetLoadContext(program.Assembly);
        foreach (var beside in found.GroupBy(f => AssemblyLoadContext.GetLoadContext(f.Assembly) == context).OrderByDescending(g => g.Key))
        {
            var copies = beside.ToList();
            if (copies.FirstOrDefault(c => c.Assembly == entry).Bytes is { } own)
                return own;
            if (copies.Any(c => !c.Bytes.AsSpan().SequenceEqual(copies[0].Bytes)))
                throw new InvalidOperationException(
                    $"The BPF object of {program.FullName} is embedded in several loaded assemblies, and the copies differ: " +
                    $"{string.Join(", ", copies.Select(c => c.Assembly.GetName().Name).Order(StringComparer.Ordinal))}. Which one is meant cannot be told. " +
                    "Have the application embed its own (reference the program's project from it), or load with the generated class of the project that is meant.");
            return copies[0].Bytes;
        }

        return null;
    }
}
