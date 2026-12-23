using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The programs on sockets, cgroups, tunnels and netfilter, and those that trace the kernel or implement its interfaces: the sections they are compiled into.</summary>
public class ProgramTypeTests
{
    private static (List<Diagnostic> Diagnostics, byte[]? Object) Compile(string name, string path, Helpers.CompilerOptions? options = null)
    {
        var set = new IL.AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(Frontend.ObjectModelReader.Read(set.Open(path), diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var module = new Frontend.IlToIr(model, diagnostics, options).BuildModule();
        if (diagnostics.HasErrors)
            return ([.. diagnostics], null);
        var compiled = Backend.BackendCompiler.Compile(module, diagnostics);
        var bytes = Object.ObjectWriter.Write(compiled, model, diagnostics);
        return ([.. diagnostics], bytes);
    }

    [Fact]
    public void The_format_of_a_sched_ext_message_is_in_writable_data()
    {
        // The kernel declares it a plain char *, which the verifier will not point at read-only data.
        var (diagnostics, bytes) = Compile("SchedulerKfuncs", IlCorpus.FixturesPath);

        Assert.Empty(diagnostics);
        var data = Nbpf.Elf.ElfReader.Read(bytes!).FindSection(".data")!;
        Assert.Contains("nbpf: no queue", Encoding.UTF8.GetString(data.Data));
    }

    [Fact]
    public void A_kfunc_whose_name_has_a_suffix_is_declared_with_one_more_for_libbpf_to_drop()
    {
        var (diagnostics, bytes) = Compile("SchedulerSuffixedKfuncs", IlCorpus.FixturesPath);

        Assert.Empty(diagnostics);
        var elf = Nbpf.Elf.ElfReader.Read(bytes!);
        var symbols = elf.Symbols.Select(s => s.Name).ToHashSet();
        var btf = Nbpf.Btf.BtfReader.Read(elf.FindSection(".BTF")!.Data);
        var externs = ((Nbpf.Btf.IBtfDatasec)btf.Find(".ksyms", Nbpf.Btf.BtfKind.Datasec)!).Functions.Select(f => f.Name).ToHashSet();
        foreach (var name in new[] { "scx_bpf_dsq_insert___v2___compat", "scx_bpf_reenqueue_local___v2___compat", "scx_bpf_create_dsq" })
        {
            Assert.Contains(name, symbols);
            Assert.Contains(name, externs);
        }
    }

    // libbpf holds an extern to the prototype of the running kernel, and these two took no argument before 7.0.
    [Theory]
    [InlineData(5, 15, 1)] // the default target: the pinned kernel's prototype
    [InlineData(6, 12, 0)]
    [InlineData(6, 19, 0)]
    [InlineData(7, 0, 1)]
    public void The_session_kfuncs_are_declared_as_the_target_kernel_has_them(int major, int minor, int parameters)
    {
        var (diagnostics, bytes) = Compile("KprobeSessions", IlCorpus.FixturesPath, new Helpers.CompilerOptions { TargetKernel = new(major, minor) });

        Assert.Empty(diagnostics);
        var btf = Nbpf.Btf.BtfReader.Read(Nbpf.Elf.ElfReader.Read(bytes!).FindSection(".BTF")!.Data);
        var functions = ((Nbpf.Btf.IBtfDatasec)btf.Find(".ksyms", Nbpf.Btf.BtfKind.Datasec)!).Functions;
        Assert.Equal(["bpf_session_cookie", "bpf_session_is_return"], functions.Select(f => f.Name).Order());
        Assert.All(functions, f => Assert.Equal(parameters, f.Proto.Params.Count));
    }

    // The verifier refuses a null pointer to these (their arguments are trusted ones), so with no arguments there is still one zero on the stack.
    [Theory]
    [InlineData("SchedulerKfuncs", "scx_bpf_error_bstr", 2)]
    [InlineData("SchedulerKfuncs", "scx_bpf_dump_bstr", 2)]
    [InlineData("SchedulerKfuncs", "scx_bpf_exit_bstr", 3)]
    [InlineData("StreamWithoutArguments", "bpf_stream_vprintk", 3)]
    public void A_message_without_arguments_passes_a_kfunc_an_array_of_one_zero(string type, string kfunc, int data)
    {
        var set = new IL.AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(Frontend.ObjectModelReader.Read(
            set.Open(IlCorpus.FixturesPath), diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        var compiled = Backend.BackendCompiler.Compile(new Frontend.IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        var text = string.Join('\n', compiled.Functions.Select(f => Backend.Disassembler.Format(f)));
        var lines = text.Split('\n').Select(l => l[(l.IndexOf(':') + 1)..].Trim()).ToList();

        // What sets up each call of this kfunc is between it and the call before it.
        var calls = lines.Select((line, at) => (line, at)).Where(x => x.line == $"call kfunc {kfunc}").Select(x =>
        {
            var from = lines.FindLastIndex(x.at - 1, l => l.StartsWith("call ", StringComparison.Ordinal)) + 1;
            return lines[from..x.at];
        }).ToList();
        // One of them stores a zero on the stack and passes its address and its 8 bytes.
        var zero = Assert.Single(calls, c => c.Any(l => l.StartsWith("*(u64 *)(r10", StringComparison.Ordinal) && l.EndsWith("= 0x0", StringComparison.Ordinal)));
        Assert.Contains($"r{data} = r10", zero);
        Assert.Contains($"r{data + 1} = 0x8", zero);
    }

    [Theory]

    [InlineData("CgroupPrograms", "cgroup_skb/egress,cgroup/sock_create,cgroup/connect4,cgroup/dev,cgroup/sysctl,cgroup/setsockopt")]
    [InlineData("SocketPrograms", "sockops,sk_msg,sk_skb/stream_parser,sk_skb/stream_verdict,sk_reuseport,sk_lookup")]
    [InlineData("MigratePrograms", "sk_reuseport/migrate")]
    [InlineData("PacketProgramTypes", "socket,flow_dissector,lwt_xmit")]
    [InlineData("LircPrograms", "lirc_mode2")]
    [InlineData("NetfilterPrograms", "netfilter")]
    [InlineData("SocketVerdicts", "sk_skb/stream_verdict")]
    [InlineData("ContextAccessorPrograms", "cgroup_skb/egress,cgroup/connect6,sockops,sk_msg,sk_lookup,cgroup/setsockopt")]
    [InlineData("NewTaskTracepoints", "raw_tp/task_newtask,tp_btf/task_newtask")]
    [InlineData("RefuseOpenByReturn", "fmod_ret/security_file_open")]
    [InlineData("RefuseOpenByHook", "lsm.s/file_open,lsm/file_open,lsm/task_free")]
    [InlineData("RefuseBind", "lsm_cgroup/socket_bind")]
    [InlineData("FilterReplacement", "freplace/Filter,fentry/Filter,fexit/Filter")]
    [InlineData("FailTestRuns", "raw_tp.w/bpf_test_finish,xdp")]
    [InlineData("TaskIterator", "iter/task")]
    [InlineData("MapIterators", "iter/bpf_map_elem,iter/bpf_map")]
    [InlineData("Syscalls", "syscall")]
    [InlineData("ClockSamples", "perf_event")]
    [InlineData("CongestionControl", "struct_ops/init,struct_ops/cong_avoid,struct_ops/ssthresh,struct_ops/undo_cwnd,.struct_ops")]
    [InlineData("LinkedCongestionControl", "struct_ops/init,struct_ops/cong_avoid,struct_ops/ssthresh,struct_ops/undo_cwnd,.struct_ops.link")]
    [InlineData("PartialScheduler", "struct_ops.s/init,struct_ops/running,.struct_ops")]
    public void Each_attribute_puts_its_program_in_the_section_the_loader_reads(string type, string sections)
    {
        var (diagnostics, bytes) = Compile(type, IlCorpus.FixturesPath);

        Assert.Empty(diagnostics);
        var names = Nbpf.Elf.ElfReader.Read(bytes!).Sections.Select(s => s.Name).ToHashSet();
        foreach (var section in sections.Split(','))
            Assert.Contains(section, names);
    }
}
