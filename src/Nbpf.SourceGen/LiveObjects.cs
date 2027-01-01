using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Live;

namespace Nbpf.SourceGen;

/// <summary>
/// The objects of the projects the host references that are live compilations, which is how an editor has a project reference (a build has the built assembly):
/// for each such project, its programs as its source declares them now, compiled in memory (<see cref="LiveCompiler.Shapes"/>).
/// <paramref name="Projects"/> are the live projects' assembly names, <paramref name="Objects"/> what was compiled, and <paramref name="Missing"/> the classes
/// that could not be, which keep the object the last build wrote.
/// </summary>
internal sealed record LiveObjects(
    EquatableArray<string> Projects, EquatableArray<(string Assembly, ObjectDescription Object)> Objects, EquatableArray<(string Assembly, string Name)> Missing,
    EquatableArray<(string Assembly, string Error)> Failed)
{
    internal static readonly LiveObjects None = new(default, default, default, default);

    /// <summary>How many compiled objects have been parsed since the process started, which the tests of what runs again count.</summary>
    internal static long Parsed;

    // The description of each compiled object, by its bytes: the live compiler hands back the same ones for an object that has not changed, and this stage
    // runs on every edit of the host.
    private static readonly ConditionalWeakTable<byte[], ObjectDescription> Descriptions = new();

    private static ObjectDescription Describe(string name, byte[] bytes) => Descriptions.GetValue(bytes, read =>
    {
        Interlocked.Increment(ref Parsed);
        return ObjectDescription.Read(name, read);
    });

    /// <summary>
    /// Whether a build of that project would write objects for the host, which <c>Nbpf.Compiler.targets</c> says on its assembly: a project it is turned off in, or
    /// that does not import it, has no classes in a build, and so none in the editor.
    /// </summary>
    private static bool MakesObjects(Compilation compilation) => compilation.Assembly.GetAttributes().Any(a =>
        a.AttributeClass?.ToDisplayString() == "System.Reflection.AssemblyMetadataAttribute" && a.ConstructorArguments.Length == 2
        && a.ConstructorArguments[0].Value is "NbpfObjects" && a.ConstructorArguments[1].Value is "true");

    /// <summary>Whether the object a build wrote for this class is to be left out: its project's source says what its objects are, and has this one or no longer does.</summary>
    internal bool Replaces(string assembly, string name) => Projects.Contains(assembly) && !Missing.Contains((assembly, name));

    internal static LiveObjects Of(Compilation host, CancellationToken token)
    {
        var projects = new List<string>();
        var objects = new List<(string, ObjectDescription)>();
        var missing = new List<(string, string)>();
        var failed = new List<(string, string)>();
        foreach (var project in host.References.OfType<CompilationReference>().Select(r => r.Compilation).OfType<CSharpCompilation>().OrderBy(c => c.AssemblyName, StringComparer.Ordinal))
        {
            if (!MakesObjects(project))
                continue;
            var assembly = project.AssemblyName ?? "";
            try
            {
                var built = new List<(string, ObjectDescription)>();
                var unbuilt = new List<(string, string)>();
                foreach (var shape in LiveCompiler.Shapes(project, token).OrderBy(s => s.Name, StringComparer.Ordinal))
                    if (shape.ObjectFile is { } bytes)
                        built.Add((assembly, Describe(shape.Name, bytes)));
                    else
                        unbuilt.Add((assembly, shape.Name));
                projects.Add(assembly);
                objects.AddRange(built);
                missing.AddRange(unbuilt);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The compiler failing on a project must not take the classes away: the objects of its last build stay.
                failed.Add((assembly, e.Message));
            }
        }

        return new LiveObjects(projects.ToEquatableArray(), objects.ToEquatableArray(), missing.ToEquatableArray(), failed.ToEquatableArray());
    }
}
