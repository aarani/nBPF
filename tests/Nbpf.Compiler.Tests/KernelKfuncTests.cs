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

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.10")]
    public void Casts_and_a_work_queue_do_what_they_say()
    {
        Assert.Equal(0, PrctlSetName(15, "nbpf-casts", 0, 0, 0)); // PR_SET_NAME
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("KfuncCasts"));
        var works = obj.Maps["works"].AsTyped<uint, WorkState>();

        obj.Programs["Cast"].TestRun(new byte[64]);
        for (var i = 0; i < 100 && works[0u].Ran == 0; i++)
            Thread.Sleep(10);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[0u]);
        Assert.Equal(1ul, seen[1u]);
        Assert.Equal(1ul, works[0u].Ran);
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
