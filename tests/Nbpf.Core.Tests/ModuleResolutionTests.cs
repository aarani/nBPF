using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// How targets and kfuncs are found in a kernel and its modules, on BTF built here: the kernel's own first, then each module's, and the module's BTF and fd
/// with what is found there. No kernel is asked.
/// </summary>
public class ModuleResolutionTests
{
    private const int FirstFd = 40, SecondFd = 41;

    /// <summary>A kernel with one function, one tracepoint and one hook, and two modules that each add some of their own.</summary>
    private sealed class Kernel : IDisposable
    {
        public IBtfTypeGraph Vmlinux { get; }
        public int Own { get; }
        public int First { get; }
        public int Second { get; }
        public int FirstTracepoint { get; }
        public KernelTypes Types { get; }

        public Kernel(string? unavailable = null, bool old = false)
        {
            var vmlinux = new BtfBlobBuilder();
            var i32 = vmlinux.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
            var proto = vmlinux.AddFuncProto(i32);
            var own = vmlinux.AddFunc("shared_name", proto, BtfLinkage.Global);
            vmlinux.AddFunc("bpf_lsm_file_open", proto, BtfLinkage.Global);
            Own = own;

            var first = new BtfBlobBuilder(vmlinux);
            First = first.AddFunc("module_fn", proto, BtfLinkage.Static);
            first.AddFunc("shared_name", proto, BtfLinkage.Static);
            var probe = first.AddPtr(first.AddFuncProto(0, ("data", first.AddPtr(0))));
            FirstTracepoint = first.AddTypedef("btf_trace_module_event", probe);

            var second = new BtfBlobBuilder(vmlinux);
            Second = second.AddFunc("module_fn", proto, BtfLinkage.Static);

            Vmlinux = BtfReader.Read(vmlinux.Build());
            ModuleBtf[] modules =
            [
                new("first_module", BtfReader.ReadSplit(first.Build(), Vmlinux), FirstFd),
                new("second_module", BtfReader.ReadSplit(second.Build(), Vmlinux), SecondFd),
            ];
            Types = new KernelTypes(() => Vmlinux, _ => unavailable is null ? new(modules, null) : new([], unavailable, old));
        }

        public (uint Id, int ModuleFd) Resolve(string section)
        {
            var (_, id, fd) = TracingAttachment.Resolve(TracingAttachment.ParseSection(section)!, Types);
            return (id, fd);
        }

        public void Dispose() => Types.Dispose();
    }

    [Theory]
    [InlineData("fentry/module_fn")]
    [InlineData("fexit/module_fn")]
    [InlineData("fmod_ret/module_fn")]
    [InlineData("fentry/first_module:module_fn")]
    public void A_function_only_a_module_has_is_found_in_it(string section)
    {
        using var kernel = new Kernel();

        Assert.Equal(((uint)kernel.First, FirstFd), kernel.Resolve(section));
    }

    [Fact]
    public void The_kernels_own_function_comes_before_a_modules_unless_the_section_names_the_module()
    {
        using var kernel = new Kernel();

        Assert.Equal(((uint)kernel.Own, 0), kernel.Resolve("fentry/shared_name"));
        Assert.Equal(((uint)kernel.Own, 0), kernel.Resolve("fentry/vmlinux:shared_name"));
        Assert.Equal(FirstFd, kernel.Resolve("fentry/first_module:shared_name").ModuleFd);
        Assert.Equal(((uint)kernel.Second, SecondFd), kernel.Resolve("fentry/second_module:module_fn"));
    }

    [Fact]
    public void A_tracepoint_and_a_hook_are_found_by_the_names_the_kernel_gives_them()
    {
        using var kernel = new Kernel();

        Assert.Equal(((uint)kernel.FirstTracepoint, FirstFd), kernel.Resolve("tp_btf/module_event"));
        Assert.Equal(((uint)kernel.FirstTracepoint, FirstFd), kernel.Resolve("tp_btf/first_module:module_event"));
        Assert.Equal(0, kernel.Resolve("lsm/file_open").ModuleFd);
    }

    [Theory]
    [InlineData("fentry/nothing_has_it", "no function 'nothing_has_it'")]
    [InlineData("fentry/second_module:shared_name", "module 'second_module' has no function 'shared_name'")]
    [InlineData("fentry/absent:module_fn", "module 'absent' is not loaded")]
    [InlineData("fentry/vmlinux:module_fn", "no function 'module_fn'")]
    [InlineData("tp_btf/no_such_event", "no tracepoint 'no_such_event'")]
    public void What_is_nowhere_is_said_to_be(string section, string message)
    {
        using var kernel = new Kernel();

        var error = Assert.Throws<InvalidOperationException>(() => kernel.Resolve(section));

        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void Why_the_modules_were_not_searched_is_said()
    {
        using var kernel = new Kernel(unavailable: "listing the kernel's BTF objects needs CAP_SYS_ADMIN");

        Assert.Contains("needs CAP_SYS_ADMIN", Assert.Throws<InvalidOperationException>(() => kernel.Resolve("fentry/module_fn")).Message);
    }

    [Fact]
    public void A_kernel_that_does_not_name_modules_is_told_the_release_that_does()
    {
        using var kernel = new Kernel(unavailable: "the kernel does not say which module a BTF object is of", old: true);

        var error = Assert.Throws<BpfFeatureUnsupportedException>(() => kernel.Resolve("fentry/first_module:module_fn"));

        Assert.Equal("5.11", error.MinimumKernel);
    }

    [Theory]
    [InlineData("fentry/:function")]
    [InlineData("fentry/module:")]
    public void A_section_that_names_half_a_module_and_function_is_refused(string section) =>
        Assert.Throws<InvalidOperationException>(() => TracingAttachment.ParseSection(section));

    private static byte[] Conntrack => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "module-conntrack.bpf.o"));

    private static readonly string[] ConntrackKfuncs =
        ["bpf_skb_ct_lookup", "bpf_skb_ct_alloc", "bpf_xdp_ct_lookup", "bpf_ct_set_timeout", "bpf_ct_insert_entry", "bpf_ct_release"];

    private sealed class Features(bool moduleKfuncs) : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => true;
        public bool HasProgramType(BpfProgType type) => true;
        public bool HasHelper(BpfProgType programType, int helperId) => true;
        public bool HasAttachFeature(BpfAttachFeature feature) => feature != BpfAttachFeature.ModuleKfunc || moduleKfuncs;
    }

    /// <summary>A kernel whose only module has the conntrack kfuncs the fixture calls; the ids of the functions by name.</summary>
    private static (KernelTypes Types, Dictionary<string, int> Ids) ConntrackModule()
    {
        var vmlinux = new BtfBlobBuilder();
        vmlinux.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var module = new BtfBlobBuilder(vmlinux);
        var proto = module.AddFuncProto(0);
        var ids = ConntrackKfuncs.ToDictionary(n => n, n => module.AddFunc(n, proto, BtfLinkage.Static));
        var graph = BtfReader.Read(vmlinux.Build());
        ModuleBtf[] modules = [new("nf_conntrack", BtfReader.ReadSplit(module.Build(), graph), FirstFd)];
        return (new KernelTypes(() => graph, _ => new(modules, null)), ids);
    }

    [Fact]
    public void A_call_of_a_modules_kfunc_names_the_module_by_its_place_in_the_fd_array()
    {
        var (kernel, ids) = ConntrackModule();
        var elf = ElfReader.Read(Conntrack);
        var externs = Externs.Resolve(elf, BtfReader.Read(elf.FindSection(".BTF")!.Data), kernel, new Features(moduleKfuncs: true));

        Assert.Equal([0, FirstFd], externs.FdArray!);
        Assert.True(externs.TryGet("bpf_skb_ct_lookup", out var lookup));
        Assert.Equal((ExternKind.Function, ids["bpf_skb_ct_lookup"], FirstFd, (short)1), (lookup.Kind, lookup.BtfId, lookup.ModuleFd, lookup.FdIndex));
        Assert.True(externs.TryGet("bpf_nbpf_no_such_module_kfunc", out var none));
        Assert.True(none.Missing);

        var maps = new Dictionary<string, int> { [".bss"] = 3, [".rodata"] = 4 };
        var track = BpfLinker.Link(elf, maps, externs).Single(p => p.Name == "track");
        var calls = track.Insns.Where(i => i.OpCode == Asm.CallOpCode && (byte)i.Src == Asm.PseudoKfuncCall).ToList();
        Assert.NotEmpty(calls);
        Assert.All(calls, c => Assert.Equal(1, c.Offset));
        Assert.Contains(calls, c => c.Imm == ids["bpf_skb_ct_lookup"]);
    }

    [Fact]
    public void A_kernel_that_cannot_call_a_modules_kfunc_is_told_the_release_that_can()
    {
        var (kernel, _) = ConntrackModule();
        var elf = ElfReader.Read(Conntrack);

        var error = Assert.Throws<BpfFeatureUnsupportedException>(
            () => Externs.Resolve(elf, BtfReader.Read(elf.FindSection(".BTF")!.Data), kernel, new Features(moduleKfuncs: false)));

        Assert.Contains("5.16", error.Message);
        Assert.Contains("nf_conntrack", error.Message);
    }

    [Fact]
    public void A_struct_ops_structure_only_a_module_has_is_laid_out_from_the_modules_BTF()
    {
        var vmlinux = new BtfBlobBuilder();
        var i32 = vmlinux.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var module = new BtfBlobBuilder(vmlinux);
        var ops = module.AddStruct("module_ops", 4, new BtfBlobBuilder.Member("flags", i32, 0));
        var value = module.AddStruct("bpf_struct_ops_module_ops", 4, new BtfBlobBuilder.Member("data", ops, 0));
        var graph = BtfReader.Read(vmlinux.Build());
        ModuleBtf[] modules = [new("first_module", BtfReader.ReadSplit(module.Build(), graph), FirstFd)];
        using var kernel = new KernelTypes(() => graph, _ => new(modules, null));
        var local = new BtfBlobBuilder();
        var integer = local.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed);
        var type = (IBtfStruct)BtfReader.Read(Declare(local, integer))[2];

        var layout = StructOpsObject.Layout(new StructOpsDefinition("ops", "module_ops", false, type, new byte[4], new Dictionary<int, string>()), kernel);

        Assert.Equal((ops, value), (layout.KernelTypeId, layout.ValueTypeId));
        Assert.Equal("first_module", layout.Module!.Name);

        static byte[] Declare(BtfBlobBuilder builder, int integer)
        {
            builder.AddStruct("module_ops", 4, new BtfBlobBuilder.Member("flags", integer, 0));
            return builder.Build();
        }
    }

    [Fact]
    public void A_kfunc_neither_the_kernel_nor_a_module_has_says_what_was_searched()
    {
        var vmlinux = new BtfBlobBuilder();
        vmlinux.AddInt("int", 4);
        var graph = BtfReader.Read(vmlinux.Build());
        var kernel = new KernelTypes(() => graph, _ => new([], null));

        var error = Assert.Throws<InvalidOperationException>(() => Externs.KernelFunction("bpf_skb_ct_lookup", kernel, weak: false));

        Assert.Contains("No loaded module's BTF has it either", error.Message);
        Assert.True(Externs.KernelFunction("bpf_skb_ct_lookup", kernel, weak: true).Missing);
    }
}
