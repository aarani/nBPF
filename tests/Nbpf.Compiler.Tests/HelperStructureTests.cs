using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using BpfTunnelKey = Nbpf.Kernel.Structs.BpfTunnelKey;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The structures a helper takes on the program's stack, which <c>eng/gen-helpers.cs</c> writes from the UAPI header (<c>HelperStructs.g.cs</c>): their
/// sizes and offsets are those of the pinned kernel's BTF and of clang's build of the header, and a program's size reaches the helper.
/// </summary>
public class HelperStructureTests
{
    public static TheoryData<string> Structures => new("bpf_fib_lookup", "bpf_pidns_info", "bpf_redir_neigh", "bpf_sock_tuple", "bpf_tunnel_key", "bpf_xfrm_state", "btf_ptr");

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

    private static readonly Lazy<IBtfTypeGraph> Clang = new(() =>
        BtfReader.Read(Nbpf.Elf.ElfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", "HelperStructures.bpf.o"))).FindSection(".BTF")!.Data));

    private static Type Generated(string structure)
    {
        var name = string.Concat(structure.Split('_').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
        var type = typeof(BpfTunnelKey).Assembly.GetType("Nbpf.Kernel.Structs." + name);
        Assert.True(type is not null, $"no Nbpf.Kernel.Structs.{name}");
        return type!;
    }

    private static int RuntimeSize(Type type) => (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;

    /// <summary>Every field by the path the kernel's name has ("ipv4.saddr": the C# name without the underscores), with its offset and size.</summary>
    private static IEnumerable<(string Path, int Offset, int Size)> Fields(Type type, string prefix = "", int at = 0)
    {
        // A big-endian member is a private field (_Sport) behind a property: the field's name is what tells them apart.
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            var path = prefix + field.Name.TrimStart('_').ToLowerInvariant();
            var offset = at + field.GetCustomAttribute<FieldOffsetAttribute>()!.Value;
            yield return (path, offset, RuntimeSize(field.FieldType));
            if (field.FieldType.IsNested && field.FieldType.DeclaringType == type)
                foreach (var inner in Fields(field.FieldType, path + ".", offset))
                    yield return inner;
        }
    }

    /// <summary>The same of a structure of a BTF: the members of unnamed structures and unions are the parent's.</summary>
    private static IEnumerable<(string Path, int Offset, int Size)> Members(IBtfType type, string prefix = "", int at = 0)
    {
        foreach (var member in type is IBtfStruct s ? s.Members : ((IBtfUnion)type).Members)
        {
            var target = Strip(member.Type);
            var offset = at + (int)(member.BitOffset / 8);
            if (string.IsNullOrEmpty(member.Name))
            {
                foreach (var inner in Members(target, prefix, offset))
                    yield return inner;
                continue;
            }

            var path = prefix + member.Name!.Replace("_", "").ToLowerInvariant();
            yield return (path, offset, SizeOf(target));
            if (target is IBtfStruct or IBtfUnion && string.IsNullOrEmpty(target.Name))
                foreach (var inner in Members(target, path + ".", offset))
                    yield return inner;
        }
    }

    private static IBtfType Strip(IBtfType type) => type switch
    {
        IBtfTypedef typedef => Strip(typedef.Target!),
        IBtfQualifier qualifier => Strip(qualifier.Target!),
        IBtfTypeTag tag => Strip(tag.Target!),
        _ => type,
    };

    private static int SizeOf(IBtfType type) => type switch
    {
        IBtfStruct s => s.SizeBytes,
        IBtfUnion u => u.SizeBytes,
        IBtfInt i => i.SizeBytes,
        IBtfPtr => 8,
        IBtfArray a => (int)a.Length * SizeOf(Strip(a.ElementType!)),
        _ => throw new InvalidOperationException($"a member of kind {type.Kind}"),
    };

    private static IBtfType Structure(IBtfTypeGraph graph, string name) => graph.Types.First(t => t.Kind == BtfKind.Struct && t.Name == name);

    [Theory]
    [MemberData(nameof(Structures))]
    public void The_layout_is_the_pinned_kernels(string structure)
    {
        var kernel = Structure(Pinned.Value, structure);
        var type = Generated(structure);

        Assert.Equal(SizeOf(kernel), RuntimeSize(type));
        Assert.Equal(Members(kernel).Order(), Fields(type).Order());
    }

    [Theory]
    [MemberData(nameof(Structures))]
    public void The_layout_is_the_one_clang_gives_the_header(string structure)
    {
        // The header is the build machine's, which may be older: it has no member the generated type lacks, and the others are where they are.
        var clang = Structure(Clang.Value, structure);
        var type = Generated(structure);
        var fields = Fields(type).ToDictionary(f => f.Path, f => (f.Offset, f.Size));

        Assert.True(SizeOf(clang) <= RuntimeSize(type));
        Assert.All(Members(clang), member =>
        {
            Assert.True(fields.TryGetValue(member.Path, out var field), $"{structure}.{member.Path} has no field");
            Assert.Equal((member.Offset, member.Size), field);
        });
    }

    [Fact]
    public void The_sizes_a_tunnel_key_had_are_constants()
    {
        var sizes = typeof(BpfTunnelKey).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.Name.StartsWith("SizeFromLinux", StringComparison.Ordinal))
            .Select(f => (f.Name, (uint)f.GetRawConstantValue()!))
            .OrderBy(f => f.Item2)
            .ToArray();

        // net/core/filter.c takes these: a kernel before 5.19 ends at the local address, which is where the 28 bytes end.
        Assert.Equal([("SizeFromLinux4_3", 8u), ("SizeFromLinux4_5", 24u), ("SizeFromLinux4_6", 28u), ("SizeFromLinux5_19", 44u)], sizes);
        Assert.Equal((int)BpfTunnelKey.SizeFromLinux4_6, Members(Structure(Pinned.Value, "bpf_tunnel_key")).First(m => m.Path == "localipv4").Offset);
        Assert.Equal((int)BpfTunnelKey.SizeFromLinux5_19, Unsafe.SizeOf<BpfTunnelKey>());
    }

    [Fact]
    public void The_sizes_the_compiler_warns_by_are_the_constants()
    {
        var constants = typeof(BpfTunnelKey).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.Name.StartsWith("SizeFromLinux", StringComparison.Ordinal))
            .Select(f => (f.Name, (int)(uint)f.GetRawConstantValue()!))
            .OrderBy(f => f.Item2)
            .ToArray();

        var arguments = HelperTable.GrownStructureArguments.Where(a => a.Structure == "bpf_tunnel_key").ToList();
        Assert.Equal(["bpf_skb_get_tunnel_key", "bpf_skb_set_tunnel_key"], arguments.Select(a => a.Helper).Order());
        Assert.All(arguments, a =>
        {
            Assert.Equal(nameof(BpfTunnelKey), a.TypeName);
            Assert.EndsWith(" size", HelperTable.FindByKernelName(a.Helper)!.Parameters[a.SizeParameter]);
            Assert.Equal(constants, a.Sizes.Select(s => ($"SizeFromLinux{s.Since.Major}_{s.Since.Minor}", s.Bytes)));
        });
    }

    [Fact]
    public void The_compiler_passes_the_size_the_program_means()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".HelperStructures", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        // The fixture tries the whole tunnel key, which the default target does not take, and falls back to the older size: the three tries are warned about.
        Assert.Equal(Enumerable.Repeat(DiagnosticCodes.HelperStructureTooNew, 3), diagnostics.Select(d => d.Code));
        Assert.False(diagnostics.HasErrors);

        // Each call's size is the register after the structure's address.
        var sizes = module.Functions.SelectMany(f => f.Instructions)
            .Where(i => i.Op == Op.CallHelper && i.Aux is "bpf_skb_set_tunnel_key" or "bpf_skb_get_tunnel_key" or "bpf_fib_lookup" or "bpf_redirect_neigh"
                or "bpf_sk_lookup_tcp" or "bpf_sk_lookup_udp" or "bpf_skc_lookup_tcp" or "bpf_skb_get_xfrm_state" or "bpf_get_ns_current_pid_tgid")
            .Select(i => (Helper: (string)i.Aux!, Size: (int)i.Operands[i.Aux switch { "bpf_skb_get_xfrm_state" or "bpf_get_ns_current_pid_tgid" => 3, _ => 2 }].Imm))
            .GroupBy(c => c.Helper)
            .ToDictionary(g => g.Key, g => g.Select(c => c.Size).Order().ToArray());

        Assert.Equal([28, 44, 44], sizes["bpf_skb_set_tunnel_key"]);
        Assert.Equal([28, 44], sizes["bpf_skb_get_tunnel_key"]);
        Assert.Equal([64, 64], sizes["bpf_fib_lookup"]);
        Assert.Equal([0, 20], sizes["bpf_redirect_neigh"]);
        Assert.Equal([12], sizes["bpf_sk_lookup_tcp"]);
        Assert.Equal([12], sizes["bpf_skc_lookup_tcp"]);
        Assert.Equal([36], sizes["bpf_sk_lookup_udp"]);
        Assert.Equal([28], sizes["bpf_skb_get_xfrm_state"]);
        Assert.Equal([8], sizes["bpf_get_ns_current_pid_tgid"]);
    }
}
