using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The generated code compiles for any object the loader accepts, tried on every object there is here: those the compiler writes for the fixtures, and those clang
/// built for the loader's tests and as the compiler's oracles, all in one project's classes.
/// </summary>
public class SkeletonCoverageTests
{
    private static IEnumerable<SkeletonHarness.File> Objects(string directory, string assembly) => Directory.GetFiles(directory, "*.bpf.o")
        .Order(StringComparer.Ordinal).Select(path => SkeletonHarness.Object(Path.GetFileName(path)[..^".bpf.o".Length], File.ReadAllBytes(path), assembly));

    private static IReadOnlyList<SkeletonHarness.File> Every()
    {
        var compiled = Directory.CreateTempSubdirectory("nbpf-objects-").FullName;
        try
        {
            var error = new StringWriter();
            Assert.True(Cli.Run(["obj", IlCorpus.FixturesPath, "--out", compiled], TextWriter.Null, error) == 0, error.ToString());
            return [.. Objects(compiled, "Programs"), .. Objects(Path.Combine(AppContext.BaseDirectory, "LoaderFixtures"), "Loader"),
                .. Objects(Path.Combine(AppContext.BaseDirectory, "Oracles"), "Oracles")];
        }
        finally
        {
            Directory.Delete(compiled, recursive: true);
        }
    }

    [Fact]
    public void Every_object_has_a_class_that_compiles()
    {
        var objects = Every();
        Assert.Contains(objects, o => o.Path.EndsWith("/Programs/XdpDrop.bpf.o.base64", StringComparison.Ordinal));
        Assert.Contains(objects, o => o.Path.EndsWith("/Loader/maps.bpf.o.base64", StringComparison.Ordinal));

        // A host that declares none of the objects' structs, so the classes write them; and one that shares the fixtures' and the kernel's.
        var shared = new[] { IlCorpus.FixturesPath, IlCorpus.KernelPath, typeof(Nbpf.Kernel.Structs.Iphdr).Assembly.Location, typeof(Nbpf.Kernel.Structs.Sctphdr).Assembly.Location }
            .Distinct().Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToArray();
        foreach (var references in new[] { SkeletonCompile.Loader, [.. SkeletonCompile.Loader, .. shared] })
        {
            var run = SkeletonHarness.Generate(SkeletonCompile.Compilation("Host", "", references), objects.ToArray());

            Assert.Empty(run.Diagnostics.Select(d => d.ToString()));
            var classes = run.Compilation.SyntaxTrees.SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
                .Count(c => c.BaseList?.ToString().Contains("IDisposable") == true);
            Assert.Equal(objects.Count, classes);
            SkeletonCompile.AssertCompiles(run.Compilation);
        }
    }
}
