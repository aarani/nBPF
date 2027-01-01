using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Nbpf.Btf;
using Nbpf.Elf;

namespace Nbpf.SourceGen;

/// <summary>
/// For every BPF object the build gives the compiler as an additional file (<c>Nbpf.Core.targets</c> does, for each object of a referenced project), writes the skeleton class
/// of it: <c>XdpDrop.bpf.o</c> is <c>XdpDropSkeleton</c> (<see cref="SkeletonNames"/>), in the project's root namespace (or <c>NbpfSkeletonNamespace</c>). The generator reads no file: the additional file is
/// the object's bytes in base64 (<c>XdpDrop.bpf.o.base64</c>), which the build writes beside its other intermediate files, and the class reads the object back from the
/// resource the same build embedded.
/// <para>
/// In an editor a referenced project is a live compilation, and its objects are those of its source as it is now (<see cref="LiveObjects"/>,
/// docs/compiler/editor-diagnostics-and-live-skeletons.md) in place of the ones the last build wrote.
/// </para>
/// <para>
/// It is an incremental pipeline whose stages pass on values (docs/design-time/verifier-analyzer-and-pinned-btf.md), so that only what changed runs again: each additional file is parsed to an
/// <see cref="ObjectDescription"/>; the compilation is reduced to which of the host's structs answer for the objects' (<see cref="HostStructs"/>); and a class is
/// written for an object only when its description, those answers or the namespace differ from last time.
/// </para>
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class SkeletonGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Unreadable = new(
        "NBPFGEN001", "A BPF object could not be read", "'{0}' could not be read as a BPF object, so it has no skeleton: {1}", "Nbpf", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Misaligned = new(
        "NBPFGEN002", "A host struct is not laid out as the object's", "'{0}' has the name and fields of the struct '{1}' of {2}.bpf.o but not its layout: {3}. Lay it out as the object does, or rename it and the class writes its own.",
        "Nbpf", DiagnosticSeverity.Error, isEnabledByDefault: true);

    /// <summary>What follows an object's file name in the name of its text form (<c>Nbpf.Core.targets</c> writes it).</summary>
    internal const string TextSuffix = ".base64";

    // The names the stages are tracked by, for the tests of what runs again.
    internal const string ObjectsStep = "Objects", LiveStep = "LiveObjects", HostsStep = "HostStructs", SkeletonsStep = "Skeletons";

    private static readonly DiagnosticDescriptor NotLive = new(
        "NBPFGEN003", "A program project could not be compiled as it is edited", "The objects of {0} could not be compiled from its source, so its skeletons are those of its last build: {1}",
        "Nbpf", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private sealed record ObjectText(string Path, string Assembly, string? Text);

    /// <summary>One object: its description, or why there is none.</summary>
    private sealed record Input(string Path, string FileName, string Assembly, ObjectDescription? Description, string? Error);

    /// <summary>All that a class is written from, the namespace apart.</summary>
    private sealed record Skeleton(ObjectDescription Object, string Assembly, SkeletonName Name, EquatableArray<(StructShape Struct, string Type)> Hosts);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // An object given as it is has no text the compiler could hand over; it is still looked for, so that a build whose targets are older than the generator says so.
        var inputs = context.AdditionalTextsProvider
            .Where(text => text.Path.EndsWith(".bpf.o" + TextSuffix, StringComparison.OrdinalIgnoreCase) || text.Path.EndsWith(".bpf.o", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select((pair, token) => Read(pair.Left, pair.Right, token))
            .Select((text, _) => Parse(text))
            .WithTrackingName(ObjectsStep);

        context.RegisterSourceOutput(inputs.Where(input => input.Description is null),
            (output, input) => output.ReportDiagnostic(Diagnostic.Create(Unreadable, Location.None, input.FileName, input.Error)));

        // Only where a build would embed the objects (Nbpf.Core.targets says so), so that the editor has the classes a build has.
        var embeds = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
            options.GlobalOptions.TryGetValue("build_property.NbpfEmbedObjects", out var value) && value.Equals("true", StringComparison.OrdinalIgnoreCase));
        var live = context.CompilationProvider.Combine(embeds)
            .Select((pair, token) => pair.Right ? LiveObjects.Of(pair.Left, token) : LiveObjects.None)
            .WithTrackingName(LiveStep);

        context.RegisterSourceOutput(live, (output, objects) =>
        {
            foreach (var (assembly, error) in objects.Failed)
                output.ReportDiagnostic(Diagnostic.Create(NotLive, Location.None, assembly, error));
        });

        // The objects of the files, but for those the live projects' source replaces, and the objects of that source.
        var built = inputs.Where(input => input.Description is not null).Combine(live)
            .Where(pair => !pair.Right.Replaces(pair.Left.Assembly, pair.Left.Description!.Name))
            .Select((pair, _) => pair.Left);
        var written = live.SelectMany((objects, _) => objects.Objects.Select(o => new Input($"live:{o.Assembly}/{o.Object.Name}", o.Object.Name + ".bpf.o", o.Assembly, o.Object, null)));
        var objects = built.Collect().Combine(written.Collect()).Select((pair, _) => pair.Left.AddRange(pair.Right));

        var namespaces = context.AnalyzerConfigOptionsProvider.Select((options, _) =>
                options.GlobalOptions.TryGetValue("build_property.NbpfSkeletonNamespace", out var chosen) && chosen.Length > 0 ? chosen
                : options.GlobalOptions.TryGetValue("build_property.RootNamespace", out var root) && root.Length > 0 ? root
                : null)
            .Combine(context.CompilationProvider.Select((compilation, _) => compilation.AssemblyName))
            .Select((names, _) => names.Left ?? names.Right ?? "Nbpf.Skeletons");

        var hosts = objects
            .Select((all, _) => all.SelectMany(input => HostStructs.Of(input.Description!)).Distinct().ToEquatableArray())
            .Combine(context.CompilationProvider)
            .Select((pair, token) => HostStructs.Find(pair.Right, pair.Left, token))
            .WithTrackingName(HostsStep);

        // A class's name depends on which other objects there are.
        var classes = objects.Select((all, _) => SkeletonNames.For(all.Select(input => (input.Path, input.Assembly, input.Description!.Name))));

        foreach (var source in new[] { built, written })
        {
            var skeletons = source.Combine(classes).Combine(hosts)
                .SelectMany((pair, _) =>
                {
                    var ((input, names), found) = pair;
                    var description = input.Description!;
                    // No name for this file: another one is the same object of the same project, and has its class. (The compiler itself drops a path given twice.)
                    return names.Where(name => name.Path == input.Path).Take(1)
                        .Select(name => new Skeleton(description, input.Assembly, name, found.FoundFor(description)));
                })
                .WithTrackingName(SkeletonsStep);

            context.RegisterSourceOutput(skeletons.Combine(namespaces), (output, pair) =>
            {
                var (skeleton, rootNamespace) = pair;
                var text = SkeletonWriter.Write(skeleton.Object, rootNamespace, skeleton.Assembly, Answers(skeleton.Hosts), skeleton.Name.Class);
                output.AddSource(skeleton.Name.Hint, SourceText.From(text, Encoding.UTF8));
            });

            // A refused struct is an error in the host's source, which takes the compilation to point at; only a project that has one pays for that.
            context.RegisterSourceOutput(source.Combine(hosts).Where(pair => pair.Right.Refused.Count > 0).Combine(context.CompilationProvider),
                (output, input) => Report(output, input.Left.Left.Description!, input.Left.Right, input.Right));
        }
    }

    private static Func<StructShape, string?> Answers(EquatableArray<(StructShape Struct, string Type)> hosts)
    {
        var types = hosts.ToDictionary(h => h.Struct, h => h.Type);
        return shape => types.TryGetValue(shape, out var type) ? type : null;
    }

    /// <summary>NBPFGEN002 for each refused struct that this object's class would have used: which ones it asks for is what the writer says.</summary>
    private static void Report(SourceProductionContext output, ObjectDescription description, HostStructs hosts, Compilation compilation)
    {
        var refused = hosts.Refused.ToDictionary(r => r.Struct);
        var answers = Answers(hosts.Found);
        SkeletonWriter.Write(description, "Nbpf.Skeletons", "Nbpf", shape =>
        {
            if (refused.TryGetValue(shape, out var refusal))
            {
                var tree = refusal.Path is null ? null : compilation.SyntaxTrees.FirstOrDefault(t => t.FilePath == refusal.Path);
                var location = tree is null ? Location.None : Location.Create(tree, refusal.Span);
                output.ReportDiagnostic(Diagnostic.Create(Misaligned, location, refusal.Host, shape.Name, description.Name, refusal.Difference));
            }
            return answers(shape);
        });
    }

    private static ObjectText Read(AdditionalText text, AnalyzerConfigOptionsProvider options, CancellationToken token)
    {
        var assembly = options.GetOptions(text).TryGetValue("build_metadata.AdditionalFiles.NbpfAssembly", out var value) && value.Length > 0
            ? value
            : System.IO.Path.GetFileNameWithoutExtension(text.Path);
        var content = text.Path.EndsWith(TextSuffix, StringComparison.OrdinalIgnoreCase) ? text.GetText(token)?.ToString() : null;
        return new ObjectText(text.Path, assembly, content);
    }

    private static Input Parse(ObjectText file)
    {
        var name = FileName(file.Path);
        if (file.Text is null)
        {
            var named = name.EndsWith(TextSuffix, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - TextSuffix.Length) : name;
            return new Input(file.Path, named, file.Assembly, null,
                $"it is not the base64 form of the object that Nbpf.Core's build targets write ({named}{TextSuffix}): use the same version of Nbpf.Core and Nbpf.SourceGen");
        }

        name = name.Substring(0, name.Length - TextSuffix.Length);
        try
        {
            return new Input(file.Path, name, file.Assembly, ObjectDescription.Read(name.Substring(0, name.Length - ".bpf.o".Length), Convert.FromBase64String(file.Text)), null);
        }
        catch (Exception e) when (e is ElfFormatException or BtfFormatException or NotSupportedException or FormatException)
        {
            return new Input(file.Path, name, file.Assembly, null, e.Message);
        }
    }

    private static string FileName(string path)
    {
        var slash = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
        return slash < 0 ? path : path.Substring(slash + 1);
    }
}
