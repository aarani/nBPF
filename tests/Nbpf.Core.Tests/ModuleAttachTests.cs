using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// A kernel module's functions, kfuncs and types, in a real kernel: conntrack's, which is the module <c>nf_conntrack</c> on common distribution kernels
/// (CI loads it on the runner's). The module-conntrack fixture, built by clang, makes an entry for a flow and reads it back.
/// </summary>
[Collection(TracingAttachTests.TestRuns)]
public class ModuleAttachTests
{
    private static readonly ProbeThread Probe = new();

    private const string Module = "nf_conntrack";

    /// <summary>IPS_CONFIRMED: the entry is in the table.</summary>
    private const ulong Confirmed = 1 << 3;

    private static byte[] Fixture => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "module-conntrack.bpf.o"));

    private static BpfObject Load() => BpfObject.Load(Fixture, new BpfLoadOptions
    {
        Constants = new Dictionary<string, long> { ["expected_low"] = (long)Probe.CommLow, ["expected_high"] = (long)Probe.CommHigh },
    });

    // The conntrack kfuncs take 16 bytes of options from Linux 6.11 (and make entries from 6.0).
    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, NeedsModule = Module, MinKernel = "6.11")]
    public void The_kfuncs_of_a_module_are_called_and_its_functions_traced()
    {
        using var obj = Load();
        using var entry = obj.Programs["entered"].AttachTracing();
        using var exit = obj.Programs["returned"].AttachTracing();
        var frame = new byte[64];

        Probe.Run(() =>
        {
            obj.Programs["track"].TestRun(frame);
            obj.Programs["look"].TestRun(frame);
        });

        var found = obj.Global<Pair>("found").Value;
        Assert.Equal((1UL, 1UL), (found.First, found.Second));
        Assert.Equal(Confirmed, obj.Global<ulong>("status").Value & Confirmed);
        // fentry/nf_conntrack:bpf_skb_ct_lookup and fexit/bpf_skb_ct_lookup, on each of track's calls.
        var entries = obj.Global<ulong>("entries").Value;
        Assert.InRange(entries, 1UL, 2UL);
        Assert.Equal(entries, obj.Global<ulong>("returns").Value);
        Assert.Equal(entries * 12, obj.Global<ulong>("sizes").Value);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, NeedsModule = Module, MinKernel = "6.11")]
    public void A_type_only_a_module_has_is_relocated_against_the_modules_BTF()
    {
        using var obj = Load();

        obj.Programs["relocations"].TestRun(new byte[64]);

        // struct bpf_ct_opts: it exists, is 16 bytes (before 6.11 it was 12), and dir is after netns_id, error and l4proto; the other type is nowhere.
        var relocated = obj.Global<Five>("relocated").Value;
        Assert.Equal(1UL, relocated.Exists);
        Assert.Contains(relocated.Size, new[] { 12UL, 16UL });
        Assert.Equal((9UL, 1UL, 0UL), (relocated.Offset, relocated.FieldExists, relocated.Unknown));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Tracing, NeedsModule = Module, MinKernel = "5.18")]
    [InlineData("nf_conntrack:bpf_skb_ct_lookup")]
    [InlineData("bpf_skb_ct_lookup")]
    public void A_hand_assembled_program_is_loaded_for_a_function_of_a_module(string function)
    {
        using var program = BpfProgram.LoadTracing(TracingAttachType.Fentry, function, [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);

        using var link = program.AttachTracing();

        Assert.Equal("bpf_skb_ct_lookup", link.Function);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing, NeedsModule = Module)]
    public void A_function_a_named_module_has_not_is_refused_by_name()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => BpfProgram.LoadTracing(TracingAttachType.Fentry, $"{Module}:nbpf_no_such_function", [Asm.Exit()]));

        Assert.Contains($"module '{Module}' has no function 'nbpf_no_such_function'", error.Message);
    }

    private struct Pair
    {
#pragma warning disable CS0649 // filled by the kernel
        public ulong First, Second;
    }

    private struct Five
    {
        public ulong Exists, Size, Offset, FieldExists, Unknown;
#pragma warning restore CS0649
    }
}
