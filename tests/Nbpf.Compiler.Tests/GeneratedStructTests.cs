using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Every value type the generator wrote (<c>Nbpf.Kernel.Structs</c>), in the core and in each package that has been built (<c>artifacts/kernel-types</c>: all of
/// them in CI, which builds them first): the runtime gives it the size the kernel has, which is what its <c>StructLayout</c> says, and the compiler reads the same
/// size and offsets from its metadata. A structure the runtime refused to load, a field past the end or a type the compiler cannot lay out would show here.
/// </summary>
public class GeneratedStructTests
{
    private static IEnumerable<string> Assemblies()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "nBPF.sln")))
            root = root.Parent;
        var packages = Path.Combine(root!.FullName, "artifacts", "kernel-types");
        var built = Directory.Exists(packages) ? Directory.GetFiles(packages, "Nbpf.Kernel.Types.*.dll") : [];
        return built.Append(Path.Combine(AppContext.BaseDirectory, "Nbpf.Kernel.Types.dll"));
    }

    [Fact]
    public void Every_generated_structure_has_the_kernels_size_at_run_time_and_in_the_compiler()
    {
        var sizeOf = typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!;
        var wrong = new List<string>();
        var checkedTypes = 0;
        foreach (var path in Assemblies())
        {
            var runtime = Assembly.LoadFrom(path);
            using var set = new AssemblySet();
            set.Open(IlCorpus.KernelPath); // KPtr and Be16 are there
            set.Open(Path.Combine(AppContext.BaseDirectory, "Nbpf.Kernel.Types.dll"));
            var read = set.Open(path);
            var metadata = read.Types.ToDictionary(t => t.FullName);

            foreach (var type in runtime.GetTypes().Where(t => t.Namespace == "Nbpf.Kernel.Structs" && !t.IsGenericType))
            {
                checkedTypes++;
                var size = (int)sizeOf.MakeGenericMethod(type).Invoke(null, null)!;
                var declared = type.StructLayoutAttribute!.Size;
                if (declared > 0 && size != declared)
                    wrong.Add($"{type.FullName}: the runtime says {size}, the kernel {declared}");

                var clr = metadata[type.FullName!];
                var layout = TypeLayouts.Of(new NamedSig(read.Name, clr.FullName, true, new TypeDefinitionRef(read, clr.Handle)), out var why);
                if (layout is null || layout.Size != size)
                {
                    wrong.Add($"{type.FullName}: the compiler says {layout?.Size.ToString() ?? why}, the runtime {size}");
                    continue;
                }

                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var offset = field.GetCustomAttribute<FieldOffsetAttribute>()!.Value;
                    if (layout.Fields[field.Name].Offset != offset)
                        wrong.Add($"{type.FullName}.{field.Name}: the compiler says byte {layout.Fields[field.Name].Offset}, the field is at {offset}");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} wrong, such as:\n{string.Join('\n', wrong.Take(20))}");
        Assert.True(checkedTypes > 1500, $"only {checkedTypes} types were looked at");
    }
}
