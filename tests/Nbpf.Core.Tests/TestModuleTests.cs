using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The tests' own module, <c>nbpf_testmod</c> (eng/kernel/testmod), which the QEMU kernels from 6.1 on are built with and load: its kfuncs, per-CPU variable,
/// symbols, functions, tracepoint and types, and from 6.12 its struct_ops.
/// </summary>
[Collection(TracingAttachTests.TestRuns)]
public class TestModuleTests
{
    private const string Module = "nbpf_testmod";
    private const long ENOENT = 2;

    private static BpfObject Load(string name) => BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o")));

    private static byte[] Frame => new byte[64];

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, NeedsModule = Module)]
    public void A_modules_kfuncs_variables_and_symbols_are_reached()
    {
        using var obj = Load("module-testmod");

        obj.Programs["call"].TestRun(Frame);

        Assert.Equal((42UL, 42UL, 7UL), (obj.Global<ulong>("called").Value, obj.Global<ulong>("summed").Value, obj.Global<ulong>("percpu").Value));
        Assert.NotEqual(0UL, obj.Global<ulong>("address").Value);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing, NeedsModule = Module)]
    public void A_modules_functions_and_tracepoint_are_traced()
    {
        using var obj = Load("module-testmod");
        using var entry = obj.Programs["entry"].AttachTracing();
        using var leave = obj.Programs["leave"].AttachTracing();
        using var tracepoint = obj.Programs["tracepoint"].AttachTracing();

        obj.Programs["call"].TestRun(Frame);

        Assert.Equal((21UL, 42UL, 21UL), (obj.Global<ulong>("entered").Value, obj.Global<ulong>("returned").Value, obj.Global<ulong>("traced").Value));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, NeedsModule = Module)]
    public void A_structure_only_the_module_has_is_relocated_against_it()
    {
        using var obj = Load("module-testmod");

        obj.Programs["relocations"].TestRun(Frame);

        // struct nbpf_testmod_args: it exists, is 16 bytes, and b follows an int and its padding.
        var relocated = obj.Global<Three>("relocated").Value;
        Assert.Equal((1UL, 16UL, 8UL), (relocated.Exists, relocated.Size, relocated.Offset));
    }

    // Modules may say which of their functions fmod_ret programs decide from 6.6 (as here), by a set registered with the kernel.
    [KernelFeatureFact(ProgType = BpfProgType.Tracing, NeedsModule = Module, MinKernel = "6.6")]
    public void A_fmod_ret_program_decides_what_a_modules_function_returns()
    {
        using var obj = Load("module-testmod");
        using var program = BpfProgram.LoadTracing(
            TracingAttachType.ModifyReturn, $"{Module}:nbpf_testmod_function", [Asm.MovImm(Reg.R0, 100), Asm.Exit()]);

        using (program.AttachTracing())
            obj.Programs["call"].TestRun(Frame);

        Assert.Equal(100UL, obj.Global<ulong>("called").Value);
        // The other tests call the function too, and a detach may not be finished when Dispose returns.
        DetachSettle.Until(
            () =>
            {
                obj.Programs["call"].TestRun(Frame);
                return obj.Global<ulong>("called").Value == 42;
            },
            "the program still decided what the function returns");
    }

    [KernelFeatureFact(ProgType = BpfProgType.StructOps, NeedsModule = Module, MinKernel = "6.12")]
    public void A_structure_of_a_module_is_implemented_and_the_module_runs_it()
    {
        using var obj = Load("module-struct-ops");
        var run = obj.Programs["run"];
        var result = obj.Global<ulong>("result");

        var registered = obj.StructOps["ops"].Attach();
        Assert.Equal(StructOpsAttachMechanism.Link, registered.Mechanism);
        run.TestRun(Frame);
        // value() is three times the input, and the module adds the increment the object sets.
        Assert.Equal(35UL, result.Value);

        registered.Dispose();
        DetachSettle.Until(
            () =>
            {
                run.TestRun(Frame);
                return (long)result.Value == -ENOENT;
            },
            "the module still had the implementation");
    }

    private struct Three
    {
#pragma warning disable CS0649 // filled by the kernel
        public ulong Exists, Size, Offset;
#pragma warning restore CS0649
    }
}
