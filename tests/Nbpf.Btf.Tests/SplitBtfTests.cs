using System.IO.Compression;
using Xunit;

namespace Nbpf.Btf.Tests;

/// <summary>Split BTF, what a kernel module has: types and strings on top of the kernel's own (libbpf's <c>btf__new_split</c>).</summary>
public class SplitBtfTests
{
    /// <summary>The "kernel": an int, a structure with one member and a function on it.</summary>
    private static (BtfBlobBuilder Builder, int Int, int Task) Kernel()
    {
        var builder = new BtfBlobBuilder();
        var i32 = builder.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var task = builder.AddStruct("task_struct", 4, new BtfBlobBuilder.Member("pid", i32, 0));
        return (builder, i32, task);
    }

    [Fact]
    public void Ids_go_on_from_the_base_and_name_types_of_both()
    {
        var (kernel, i32, task) = Kernel();
        var module = new BtfBlobBuilder(kernel);
        var pointer = module.AddPtr(task);
        var proto = module.AddFuncProto(i32, ("pid", pointer));
        var function = module.AddFunc("mod_find", proto, BtfLinkage.Static);

        var vmlinux = BtfReader.Read(kernel.Build());
        var graph = BtfReader.ReadSplit(module.Build(), vmlinux);

        Assert.Equal(task + 1, pointer);
        Assert.Same(vmlinux, graph.BaseGraph);
        Assert.Null(vmlinux.BaseGraph);
        Assert.Equal(function, graph.Types.Count);
        Assert.Equal(Enumerable.Range(1, function), graph.Types.Select(t => t.Id));
        Assert.Equal([pointer, proto, function], graph.OwnTypes.Select(t => t.Id));
        Assert.Same(vmlinux[task], graph[task]);
        for (var i = 0; i < graph.Types.Count; i++)
            Assert.Same(graph[i + 1], graph.Types[i]);

        var found = Assert.IsAssignableFrom<IBtfFunc>(graph[function]);
        Assert.Same(vmlinux[i32], found.Proto.ReturnType);
        var argument = Assert.IsAssignableFrom<IBtfPtr>(found.Proto.Params.Single().Type);
        Assert.Same(vmlinux[task], argument.Pointee);
    }

    [Fact]
    public void A_name_of_the_base_is_read_from_the_base_and_a_new_one_from_the_module()
    {
        var (kernel, i32, _) = Kernel();
        var module = new BtfBlobBuilder(kernel);
        // "pid" and "int" are in the kernel's strings; "module_only" and "own" are not.
        var own = module.AddStruct("module_only", 8, new BtfBlobBuilder.Member("pid", i32, 0), new BtfBlobBuilder.Member("own", i32, 32));

        var graph = BtfReader.ReadSplit(module.Build(), BtfReader.Read(kernel.Build()));

        var type = Assert.IsAssignableFrom<IBtfStruct>(graph[own]);
        Assert.Equal("module_only", type.Name);
        Assert.Equal(["pid", "own"], type.Members.Select(m => m.Name));
    }

    [Fact]
    public void A_module_that_adds_no_string_has_an_empty_string_section()
    {
        var (kernel, i32, task) = Kernel();
        var module = new BtfBlobBuilder(kernel);
        var alias = module.AddTypedef("task_struct", task);

        var graph = BtfReader.ReadSplit(module.Build(), BtfReader.Read(kernel.Build()));

        Assert.Equal("task_struct", graph[alias].Name);
    }

    [Fact]
    public void Find_looks_in_the_base_first_and_FindOwn_in_the_module_only()
    {
        var (kernel, i32, task) = Kernel();
        var module = new BtfBlobBuilder(kernel);
        var again = module.AddStruct("task_struct", 4, new BtfBlobBuilder.Member("tgid", i32, 0));
        var own = module.AddStruct("nf_private", 4, new BtfBlobBuilder.Member("pid", i32, 0));

        var graph = BtfReader.ReadSplit(module.Build(), BtfReader.Read(kernel.Build()));

        Assert.Equal(task, graph.Find("task_struct", BtfKind.Struct)!.Id);
        Assert.Equal(again, graph.FindOwn("task_struct", BtfKind.Struct)!.Id);
        Assert.Equal(own, graph.Find("nf_private", BtfKind.Struct)!.Id);
        Assert.Null(graph.FindOwn("int", BtfKind.Int));
        Assert.Equal(i32, graph.Find("int", BtfKind.Int)!.Id);
    }

    [Fact]
    public void Ids_and_strings_past_both_are_refused()
    {
        var (kernel, _, task) = Kernel();
        var vmlinux = BtfReader.Read(kernel.Build());

        var badType = new BtfBlobBuilder(kernel);
        badType.AddPtr(task + 2);
        Assert.Contains("out of range", Assert.Throws<BtfFormatException>(() => BtfReader.ReadSplit(badType.Build(), vmlinux)).Message);

        var badName = new BtfBlobBuilder(kernel);
        badName.AddPtr(task);
        var blob = badName.Build();
        blob[24] = 0xFF; // the name of the only type, far past the base's strings and the module's none
        Assert.Contains("string offset", Assert.Throws<BtfFormatException>(() => BtfReader.ReadSplit(blob, vmlinux)).Message);
    }

    [Fact]
    public void A_type_of_the_module_that_contains_itself_is_refused_and_one_that_contains_the_kernels_is_not()
    {
        var (kernel, _, task) = Kernel();
        var vmlinux = BtfReader.Read(kernel.Build());

        var fine = new BtfBlobBuilder(kernel);
        fine.AddStruct("wrapper", 4, new BtfBlobBuilder.Member("task", task, 0));
        BtfReader.ReadSplit(fine.Build(), vmlinux);

        var looped = new BtfBlobBuilder(kernel);
        var self = task + 1;
        looped.AddStruct("loop", 4, new BtfBlobBuilder.Member("self", self, 0));
        Assert.Contains("contains itself", Assert.Throws<BtfFormatException>(() => BtfReader.ReadSplit(looped.Build(), vmlinux)).Message);
    }

    [Fact]
    public void Split_BTF_read_on_its_own_is_refused()
    {
        var (kernel, _, task) = Kernel();
        var module = new BtfBlobBuilder(kernel);
        module.AddPtr(task);

        Assert.Throws<BtfFormatException>(() => BtfReader.Read(module.Build()));
    }

    /// <summary>
    /// A real module's BTF, pinned as the kernel's is (eng/fetch-ubuntu-btf.sh): Ubuntu's nf_conntrack on top of the same release's vmlinux.
    /// </summary>
    [Fact]
    public void Parses_the_pinned_nf_conntrack_on_the_pinned_kernel()
    {
        var vmlinux = BtfReader.Read(Pinned("vmlinux"));

        var graph = BtfReader.ReadSplit(Pinned("module-nf_conntrack"), vmlinux);

        // The kernel has struct nf_conn; the module has the kfunc that returns one, and its options.
        var connection = vmlinux.Find("nf_conn", BtfKind.Struct)!;
        Assert.Null(vmlinux.Find("bpf_skb_ct_lookup", BtfKind.Func));
        var lookup = Assert.IsAssignableFrom<IBtfFunc>(graph.FindOwn("bpf_skb_ct_lookup", BtfKind.Func));
        Assert.True(lookup.Id > vmlinux.Types.Count);
        Assert.Same(connection, Assert.IsAssignableFrom<IBtfPtr>(lookup.Proto.ReturnType).Pointee);
        Assert.Equal(["skb_ctx", "bpf_tuple", "tuple__sz", "opts", "opts__sz"], lookup.Proto.Params.Select(p => p.Name));
        Assert.Equal(16, Assert.IsAssignableFrom<IBtfStruct>(graph.FindOwn("bpf_ct_opts", BtfKind.Struct)).SizeBytes);
        Assert.Contains(graph.OwnTypes.OfType<IBtfDeclTag>(), t => t.Value == "bpf_kfunc" && ReferenceEquals(t.Target, lookup));
    }

    private static byte[] Pinned(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Pinned", name + "-ubuntu-7.0.0-48-generic-amd64.btf.gz");
        using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        return bytes.ToArray();
    }
}
