using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>Externs: <c>__kconfig</c> values, <c>__ksym</c> variables and symbols, and kfunc calls (the extern fixture, built by clang).</summary>
[Collection(TracingAttachTests.TestRuns)]
public class ExternTests
{
    private static byte[] Fixture => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "extern.bpf.o"));

#pragma warning disable CS0649 // filled by the kernel
    private struct Seen
    {
        public ulong Version, Config, Function, Missing, PerCpu, Task, Done, Unused;
    }
#pragma warning restore CS0649

    [Fact]
    public void Functions_in_ksyms_are_read_from_the_objects_btf()
    {
        var btf = BtfReader.Read(ElfReader.Read(Fixture).FindSection(".BTF")!.Data);
        var ksyms = Assert.IsAssignableFrom<IBtfDatasec>(btf.Find(".ksyms", BtfKind.Datasec));

        Assert.Contains(ksyms.Functions, f => f.Name == "bpf_task_from_pid");
        Assert.Contains(ksyms.Variables, v => v.Variable.Name == "bpf_prog_active");
    }

    // libbpf's rule: the name up to its last "___", and never the whole name of an extern that has one.
    [Theory]
    [InlineData("insert", "insert")]
    [InlineData("insert___compat", "insert")]
    [InlineData("insert___v2___compat", "insert___v2")]
    [InlineData("insert___v2", "insert")]
    [InlineData("set_callback___old", "set_callback_impl")]
    public void A_kfunc_is_found_by_its_name_without_the_flavour_suffix(string declared, string found)
    {
        var b = new BtfBlobBuilder();
        var proto = b.AddFuncProto(b.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed));
        foreach (var name in new[] { "insert", "insert___v2", "set_callback_impl" })
            b.AddFunc(name, proto, BtfLinkage.Global);
        var kernel = BtfReader.Read(b.Build());

        var resolved = Externs.KernelFunction(declared, new KernelTypes(() => kernel, _ => new([], null)), weak: false);

        Assert.Equal(found, kernel[resolved.BtfId].Name);
        // What makes the load report that it called a function by its name before 7.0.
        Assert.Equal(found.EndsWith("_impl", StringComparison.Ordinal), resolved.ByImplName);
    }

    // bpf_task_from_pid and bpf_rcu_read_lock are kfuncs from 6.2.
    [KernelFeatureFact(ProgType = BpfProgType.Tracing)]
    public void Externs_are_resolved_against_the_running_kernel()
    {
        if (Environment.OSVersion.Version < new Version(6, 2))
            return;

        var reports = new List<BpfFallback>();
        using var obj = BpfObject.Load(Fixture, new BpfLoadOptions { OnFallback = reports.Add });
        var program = obj.Programs["externs"];
        using var link = program.AttachTracing();

        // The fixture's three weak symbols that no kernel has.
        Assert.Equal(
            ["CONFIG_NO_SUCH_OPTION", "bpf_no_such_kfunc", "no_such_symbol"],
            reports.Where(r => r.Kind == BpfFallbackKind.WeakSymbolMissing).Select(r => r.Subject).Where(s => s!.Contains("no_such", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal));

        program.TestRunTracing();
        Assert.True(obj.BtfError is null, obj.BtfError);

        var seen = obj.Global<Seen>("seen").Value;
        var release = Environment.OSVersion.Version;
        Assert.Equal((ulong)((release.Major << 16) + (release.Minor << 8)), seen.Version & ~0xFFUL);
        Assert.NotEqual(0ul, seen.Function);
        Assert.Equal(0ul, seen.Missing);
        Assert.Equal(1ul, seen.PerCpu);
        Assert.Equal(1ul, seen.Task);
        Assert.Equal(1ul, seen.Done);
        if (File.Exists("/proc/config.gz"))
            Assert.NotEqual(0ul, seen.Config & 1); // CONFIG_BPF is y
    }
}
