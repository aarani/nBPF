using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A program compiled from source in a test, as a project with it would be: its assembly, and the object the BPF compiler writes for one of its classes.</summary>
internal sealed record TestProgram(byte[] Assembly, byte[] Object)
{
    /// <summary>The assembly as something a host project references.</summary>
    internal MetadataReference Reference => MetadataReference.CreateFromImage(Assembly);

    internal static TestProgram Compile(string assembly, string name, string source)
    {
        var directory = Directory.CreateTempSubdirectory("nbpf-program-").FullName;
        try
        {
            var path = Path.Combine(directory, assembly + ".dll");
            var compilation = SkeletonCompile.Compilation(assembly, source, MetadataReference.CreateFromFile(typeof(ArrayMap<,>).Assembly.Location))
                .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, allowUnsafe: true));
            using (var pe = File.Create(path))
            using (var pdb = File.Create(Path.ChangeExtension(path, ".pdb")))
            {
                var emitted = compilation.Emit(pe, pdb, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
                Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
            }

            var diagnostics = new DiagnosticBag();
            byte[] bytes;
            using (var set = new AssemblySet())
            {
                set.AddSearchDirectory(Path.GetDirectoryName(typeof(ArrayMap<,>).Assembly.Location)!);
                var model = Assert.Single(ObjectModelReader.Read(set.Open(path), diagnostics), m => m.Name == name || m.Name.EndsWith("." + name, StringComparison.Ordinal));
                var result = BpfCompiler.Compile(model, diagnostics);
                Assert.True(result.ObjectFile is not null, string.Join("\n", diagnostics));
                bytes = result.ObjectFile!;
            }

            return new TestProgram(File.ReadAllBytes(path), bytes);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
