using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Kernel functions called through their generated stubs, resolved by the loader in the running kernel.</summary>
public class KernelKfuncTests
{
    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int PrctlSetName(int option, string name, ulong a3, ulong a4, ulong a5);

    [Fact]
    public void A_kfunc_is_an_extern_function_listed_in_ksyms()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("KfuncTasks"));
        var btf = BtfReader.Read(elf.FindSection(".BTF")!.Data);
        var ksyms = Assert.IsAssignableFrom<IBtfDatasec>(btf.Find(".ksyms", BtfKind.Datasec));

        Assert.Equal(["bpf_rcu_read_lock", "bpf_rcu_read_unlock", "bpf_task_from_pid", "bpf_task_release"], ksyms.Functions.Select(f => f.Name).Order(StringComparer.Ordinal));
        Assert.Contains(elf.Symbols, s => s.Name == "bpf_task_from_pid" && s.SectionIndex == 0);
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "6.2")]
    public void A_task_is_looked_up_read_and_released()
    {
        Assert.Equal(0, PrctlSetName(15, "nbpf-kfuncs", 0, 0, 0)); // PR_SET_NAME
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("KfuncTasks"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64("nbpf-kfu"u8), ["ExpectedHigh"] = BitConverter.ToInt64("ncs\0\0\0\0\0"u8) } });
        var program = obj.Programs["OnTest"];
        using var link = program.AttachTracing();

        program.TestRunTracing();

        Assert.Equal(1ul, obj.Maps["seen"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "6.10")]
    public void The_programs_own_memory_is_taken_where_the_structure_is_scalars_only()
    {
        Assert.Equal(0, PrctlSetName(15, "nbpf-memory", 0, 0, 0)); // PR_SET_NAME
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("KfuncMemory"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64("nbpf-mem"u8), ["ExpectedHigh"] = BitConverter.ToInt64("ory\0\0\0\0\0"u8) } });
        var mask = default(OwnCpumask);
        mask[0] = 1; // CPU 0, which every machine has
        obj.Maps["masks"].AsTyped<uint, OwnCpumask>()[0u] = mask;
        var program = obj.Programs["OnTest"];
        using var link = program.AttachTracing();

        program.TestRunTracing();

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[0u]);
        Assert.Equal(1ul, seen[1u]);
        Assert.Equal(1ul, seen[2u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.10")]
    public void Casts_and_a_work_queue_do_what_they_say()
    {
        Assert.Equal(0, PrctlSetName(15, "nbpf-casts", 0, 0, 0)); // PR_SET_NAME
        var reports = new List<BpfFallback>();
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("KfuncCasts"), new BpfLoadOptions { OnFallback = reports.Add });
        var works = obj.Maps["works"].AsTyped<uint, WorkState>();
        // Before 7.0 the kernel calls bpf_wq_set_callback by a name ending in _impl, and the load says it took that one.
        Assert.Equal(
            Environment.OSVersion.Version < new Version(7, 0),
            reports.Any(r => r.Kind == BpfFallbackKind.KfuncImplName && r.Message.Contains("bpf_wq_set_callback_impl", StringComparison.Ordinal)));

        obj.Programs["Cast"].TestRun(new byte[64]);
        for (var i = 0; i < 100 && works[0u].Ran == 0; i++)
            Thread.Sleep(10);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[0u]);
        Assert.Equal(1ul, seen[1u]);
        Assert.Equal(1ul, works[0u].Ran);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.8")]
    public void Allocated_objects_are_listed_ordered_kept_and_counted()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("KfuncObjects"));
        foreach (var program in new[] { "Lists", "Tree", "References" })
            obj.Programs[program].TestRun(new byte[64]);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(7ul, seen[0u]);
        Assert.Equal(9ul, seen[1u]);
        Assert.Equal(3ul, seen[2u]);
        Assert.Equal(1ul, seen[5u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.16")]
    public void A_list_and_a_tree_are_looked_at_without_taking_anything_out()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("LatestKfuncs"));
        obj.Programs["Look"].TestRun(new byte[64]);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(5ul, seen[0u]);
        Assert.Equal(8ul, seen[1u]);
        Assert.Equal(5ul, seen[2u]);
        Assert.Equal(3ul, seen[3u]);
        Assert.Equal(8ul, seen[4u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.2")]
    public void An_object_is_kept_in_a_map_value_and_taken_back()
    {
        using var obj = BpfObject.Load(KernelHelperTests.NewerKernel("NewerKptr"));
        obj.Programs["Keep"].TestRun(new byte[64]);

        Assert.Equal(42ul, obj.Maps["seen"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.8")]
    public void A_per_CPU_object_is_kept_and_each_CPUs_copy_reached()
    {
        using var obj = BpfObject.Load(KernelHelperTests.NewerKernel("NewerPerCpu"));
        obj.Programs["Count"].TestRun(new byte[64]);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(5ul, seen[0u]);
        Assert.Equal(1ul, seen[1u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.8")]
    public void A_task_is_kept_in_a_map_value_and_per_CPU_variables_read()
    {
        using var obj = BpfObject.Load(KernelHelperTests.NewerKernel("NewerKsyms"));
        Assert.Null(obj.BtfError);
        obj.Programs["Keep"].TestRun(new byte[64]);
        obj.Programs["Variables"].TestRun(new byte[64]);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[0u]);
        Assert.Equal(1ul, seen[1u]);
        Assert.Equal(1ul, seen[2u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.15")]
    public void A_resilient_spin_lock_in_a_map_value_is_taken_and_released()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("ResSpinLockCounts"));
        obj.Programs["Count"].TestRun(new byte[64]);
        obj.Programs["Count"].TestRun(new byte[64]);

        Assert.Equal(2ul, obj.Maps["seen"].AsTyped<uint, ulong>()[0u]);
        Assert.Equal(4u, obj.Maps["guarded"].AsTyped<uint, Guarded>()[0u].Count); // twice each packet, under the lock
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.4")]
    public void A_dynptr_over_a_packet_gives_its_bytes()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("KfuncPacket"));
        var frame = new byte[64];
        for (var i = 0; i < 8; i++)
            frame[i] = (byte)(i + 1);

        obj.Programs["Slice"].TestRun(frame);

        Assert.Equal(0x0807060504030201ul, obj.Maps["seen"].AsTyped<uint, ulong>()[0u]);
    }
}
