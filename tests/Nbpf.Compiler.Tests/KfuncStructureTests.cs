using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using Nbpf.Btf;
using Nbpf.Elf;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The structures only kfuncs look inside, which <c>eng/gen-kfuncs.cs</c> writes (<c>Kfuncs.g.cs</c>): the kernel finds one in a map value by its name and
/// its exact size (<c>btf_find_struct_field</c>), so each has the size the pinned kernel's BTF gives, and the object's BTF says it.
/// </summary>
public class KfuncStructureTests
{
    private static readonly Lazy<IBtfTypeGraph> Pinned = new(() =>
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "nBPF.sln")))
            root = root.Parent;
        var path = Directory.GetFiles(Path.Combine(root!.FullName, "eng", "vmlinux"), "vmlinux-*.btf.gz").Single();
        using var input = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        var bytes = new MemoryStream();
        input.CopyTo(bytes);
        return BtfReader.Read(bytes.ToArray());
    });

    [Fact]
    public void Every_opaque_structure_has_the_kernels_size()
    {
        var sizeOf = typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!;
        // The structures of Kfuncs.g.cs are the ones of the Nbpf.Kernel namespace of Nbpf.Kernel.Types that name a kernel structure (Vmlinux's are nested).
        var opaque = typeof(Kfuncs).Assembly.GetTypes()
            .Where(t => t.Namespace == "Nbpf.Kernel" && !t.IsNested && t.IsValueType && t.GetCustomAttribute<KernelTypeAttribute>() is not null)
            .ToDictionary(t => t.GetCustomAttribute<KernelTypeAttribute>()!.Name);

        Assert.Contains("bpf_res_spin_lock", opaque.Keys);
        Assert.Contains("bpf_wq", opaque.Keys);
        Assert.All(opaque, pair =>
        {
            var kernel = Assert.IsAssignableFrom<IBtfStruct>(Pinned.Value.Find(pair.Key, BtfKind.Struct));
            Assert.Equal((pair.Key, kernel.SizeBytes), (pair.Key, (int)sizeOf.MakeGenericMethod(pair.Value).Invoke(null, null)!));
        });
    }

    [Fact]
    public void A_resilient_spin_lock_in_a_map_value_is_four_bytes_in_the_objects_BTF()
    {
        var btf = BtfReader.Read(ElfReader.Read(ObjectWriterTests.WriteObject("ResSpinLockCounts")).FindSection(".BTF")!.Data);

        Assert.Equal(4, Assert.IsAssignableFrom<IBtfStruct>(btf.Find("bpf_res_spin_lock", BtfKind.Struct)).SizeBytes);
        var value = Assert.IsAssignableFrom<IBtfStruct>(btf.Find("Guarded", BtfKind.Struct));
        Assert.Equal((8, 32u), (value.SizeBytes, value.Members[1].BitOffset));
    }
}
