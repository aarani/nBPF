using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The conntrack kfuncs from C#, a tc and an XDP program that make an entry, look it up, read its <c>struct nf_conn</c> and release it: the kfuncs are in the
/// kernel module <c>nf_conntrack</c> on common distribution kernels (CI loads it on the runner's), and the compiler knows them from its BTF.
/// </summary>
public class KernelConntrackTests
{
    private static readonly ProbeThread Probe = new();

    private const string Module = "nf_conntrack";

    /// <summary>IPS_CONFIRMED: the entry is in the table.</summary>
    private const ulong Confirmed = 1 << 3;

    private static BpfObject Load(string name, BpfLoadOptions? options = null) => BpfObject.Load(ObjectWriterTests.WriteObject(name), options);

    [Fact]
    public void A_modules_kfuncs_are_externs_with_the_modules_prototypes()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Conntrack"));
        var btf = BtfReader.Read(elf.FindSection(".BTF")!.Data);

        var ksyms = Assert.IsAssignableFrom<IBtfDatasec>(btf.Find(".ksyms", BtfKind.Datasec));
        var lookup = Assert.Single(ksyms.Functions, f => f.Name == "bpf_skb_ct_lookup");
        Assert.Equal(["skb_ctx", "bpf_tuple", "tuple__sz", "opts", "opts__sz"], lookup.Proto.Params.Select(p => p.Name));
        Assert.Equal("nf_conn", Assert.IsAssignableFrom<IBtfPtr>(lookup.Proto.ReturnType).Pointee!.Name);
        Assert.Contains(ksyms.Functions, f => f.Name == "bpf_xdp_ct_lookup");
        Assert.Contains(ksyms.Functions, f => f.Name == "bpf_ct_release");
    }

    [KernelTheory(ProgType = BpfProgType.SchedCls, NeedsModule = Module, MinKernel = "6.11")]
    [InlineData("Tc")]
    [InlineData("Xdp")]
    public void An_entry_is_made_looked_up_read_and_released(string program)
    {
        using var obj = Load("Conntrack");

        obj.Programs[program].TestRun(new byte[64]);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal((1UL, 0UL), (seen[0u], seen[2u]));
        Assert.Equal(Confirmed, seen[1u] & Confirmed);
    }

    [KernelFact(ProgType = BpfProgType.Tracing, NeedsModule = Module, MinKernel = "6.11")]
    public void A_function_of_a_module_is_traced_with_its_parameters_typed()
    {
        using var probes = Load("ConntrackProbes", new BpfLoadOptions
        {
            Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)Probe.CommLow, ["ExpectedHigh"] = (long)Probe.CommHigh },
        });
        using var entry = probes.Programs["OnLookup"].AttachTracing();
        using var exit = probes.Programs["OnReturn"].AttachTracing();
        using var obj = Load("Conntrack");

        Probe.Run(() => obj.Programs["Tc"].TestRun(new byte[64]));

        // Once where the entry is there, twice where it is made: each lookup is given the 12 bytes of an IPv4 tuple.
        var returns = probes.Global<ulong>("returns").Value;
        Assert.InRange(returns, 1UL, 2UL);
        Assert.Equal(returns * 12, probes.Global<ulong>("sizes").Value);
    }
}
