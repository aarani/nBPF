using System.Diagnostics;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// uprobes on libc's getpgid, in the libc this test process has mapped. The uprobe-count
/// fixture counts calls that pass a magic pid, so the entry count is exact; the test makes
/// those calls itself, through P/Invoke. Each live test runs once per mechanism: on 5.15+
/// <c>Auto</c> is a bpf_link and the forced ioctl run covers the fallback.
/// </summary>
public class UprobeAttachTests
{
    private const int Calls = 5;

    /// <summary>Mirrors MAGIC_PID in uprobe-count.bpf.c ("nBPU"). The tracepoint and kprobe
    /// tests, which run in parallel with these and call getpgid too, use other values.</summary>
    private const int MagicPid = 0x6E425055;

    private static readonly byte[] CountObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "uprobe-count.bpf.o"));

    /// <summary>The libc this process has mapped, from /proc/self/maps.</summary>
    private static string Libc => File.ReadLines("/proc/self/maps")
        .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .Where(fields => fields.Length >= 6 && fields[5].EndsWith("/libc.so.6", StringComparison.Ordinal))
        .Select(fields => fields[5])
        .First();

    /// <summary>The fixture's programs for this machine.</summary>
    private static (string Entry, string Return) ForThisArchitecture => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => ("getpgid_entry_x64", "getpgid_return_x64"),
        Architecture.Arm64 => ("getpgid_entry_arm64", "getpgid_return_arm64"),
        var other => throw new PlatformNotSupportedException($"No uprobe fixture for {other}."),
    };

    [Theory]
    [InlineData("uprobe/usr/lib/libc.so.6:malloc", "usr/lib/libc.so.6", "malloc", 0ul, false)]
    [InlineData("uprobe//usr/lib/libc.so.6:malloc+0x10", "/usr/lib/libc.so.6", "malloc", 16ul, false)]
    [InlineData("uretprobe/./bin/app:main", "./bin/app", "main", 0ul, true)]
    public void Section_name_gives_the_probe(string section, string path, string function, ulong offset, bool isReturn)
    {
        Assert.Equal((path, function, offset, isReturn), UprobeAttachment.ParseSection(section));
    }

    [Theory]
    [InlineData("uprobe")]                           // plain: attached by hand
    [InlineData("uprobe/usr/lib/libc.so.6")]         // no function
    [InlineData("uprobe/usr/lib/libc.so.6:")]        // empty function
    [InlineData("uprobe/libc.so.6:malloc+zz")]       // not an offset
    [InlineData("uretprobe/libc.so.6:malloc+0x10")]  // a return probe takes no offset
    public void Section_name_that_names_no_probe_is_refused(string section)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => UprobeAttachment.ParseSection(section));
        Assert.Contains(section, ex.Message);
    }

    [Fact]
    public void Non_kprobe_program_is_refused()
    {
        var tracepoint = new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint);

        var ex = Assert.Throws<ArgumentException>(() => tracepoint.AttachUprobe("/bin/true", "main"));
        Assert.Contains("Tracepoint", ex.Message);
    }

    [Fact]
    public void Plain_uprobe_section_needs_the_target_spelled_out()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe, "uprobe");

        Assert.Throws<InvalidOperationException>(() => program.AttachUprobe());
    }

    [Fact]
    public void Process_id_must_be_positive()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        Assert.Throws<ArgumentOutOfRangeException>(() => program.AttachUprobe("/bin/true", "main", processId: 0));
    }

    [LinuxFact]
    public void Unknown_function_is_refused_before_anything_reaches_the_kernel()
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        var ex = Assert.Throws<ArgumentException>(() => program.AttachUprobe(Libc, "nbpf_no_such_function"));
        Assert.Contains("nbpf_no_such_function", ex.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void A_library_named_without_a_path_is_probed_where_it_is_found()
    {
        using var obj = BpfObject.Load(CountObject);

        using var attachment = obj.Programs[ForThisArchitecture.Entry].AttachUprobe("libc.so.6", "getpgid", processId: Environment.ProcessId);

        Assert.True(Path.IsPathRooted(attachment.BinaryPath), attachment.BinaryPath);
        ProbeRuns.Count(CallGetpgid, ProbeCount.Exactly(obj.Programs[ForThisArchitecture.Entry], "entries", () => Hits(obj, 0), Calls));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Kprobe)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void Entry_probe_counts_magic_getpgid_calls_until_detached(PerfEventAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(CountObject);
        string libc = Libc;

        using (var attachment = obj.Programs[ForThisArchitecture.Entry].AttachUprobe(libc, "getpgid", mechanism: mechanism))
        {
            Assert.Equal(libc, attachment.BinaryPath);
            Assert.Equal("getpgid", attachment.Function);
            Assert.False(attachment.IsReturnProbe);
            Assert.Null(attachment.ProcessId);
            Assert.Equal(ElfSymbols.FileOffsetOf(libc, "getpgid"), attachment.FileOffset);
            Assert.NotEqual(PerfEventAttachMechanism.Auto, attachment.Mechanism);
            if (mechanism == PerfEventAttachMechanism.Ioctl)
                Assert.Equal(PerfEventAttachMechanism.Ioctl, attachment.Mechanism);

            // The probe fires on the calling thread, before getpgid runs: no waiting.
            ProbeRuns.Count(CallGetpgid, ProbeCount.Exactly(obj.Programs[ForThisArchitecture.Entry], "entries", () => Hits(obj, 0), Calls));
        }

        // Detached. Closing the attachment may not finish detaching before close returns (see DetachSettle), so wait
        // until calls stop counting, and that is the check.
        DetachSettle.Settle(() => TracepointAttachTests.getpgid(MagicPid), () => Hits(obj, 0));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Kprobe)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void Return_probe_sees_getpgid_fail_until_detached(PerfEventAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(CountObject);

        using (var attachment = obj.Programs[ForThisArchitecture.Return].AttachUretprobe(Libc, "getpgid", mechanism: mechanism))
        {
            Assert.True(attachment.IsReturnProbe);

            // Any failing getpgid on the machine counts, so ours are a lower bound.
            ProbeRuns.Count(
                () =>
                {
                    for (int i = 0; i < Calls; i++)
                        Assert.Equal(-1, TracepointAttachTests.getpgid(MagicPid));
                },
                ProbeCount.AtLeast(obj.Programs[ForThisArchitecture.Return], "returns of -1", () => Hits(obj, 1), Calls));
        }

        // Detached. Closing the attachment may not finish detaching before close returns (see DetachSettle), so wait
        // until calls stop counting, and that is the check.
        DetachSettle.Settle(() => TracepointAttachTests.getpgid(MagicPid), () => Hits(obj, 1));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void A_process_filter_limits_the_probe_to_that_process()
    {
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs[ForThisArchitecture.Entry];
        string libc = Libc;

        // Filtered to some other process: this process's calls don't count.
        using var other = Process.Start(new ProcessStartInfo("sleep", "30") { UseShellExecute = false })!;
        try
        {
            using (var elsewhere = program.AttachUprobe(libc, "getpgid", processId: other.Id))
            {
                Assert.Equal(other.Id, elsewhere.ProcessId);
                CallGetpgid();
                Assert.Equal(0ul, Hits(obj, 0));
            }
        }
        finally
        {
            other.Kill();
        }

        // Filtered to this process: they do.
        using (program.AttachUprobe(libc, "getpgid", processId: Environment.ProcessId))
            ProbeRuns.Count(CallGetpgid, ProbeCount.Exactly(program, "entries", () => Hits(obj, 0), Calls));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void Auto_uses_a_link_exactly_when_the_kernel_has_perf_event_links()
    {
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs[ForThisArchitecture.Entry];

        bool hasLinks;
        try
        {
            using var link = program.AttachUprobe(Libc, "getpgid", mechanism: PerfEventAttachMechanism.Link);
            Assert.Equal(PerfEventAttachMechanism.Link, link.Mechanism);
            hasLinks = true;
        }
        catch (BpfFeatureUnsupportedException e)
        {
            Assert.Equal("5.15", e.MinimumKernel);
            hasLinks = false;
        }

        using var auto = program.AttachUprobe(Libc, "getpgid");
        Assert.Equal(hasLinks ? PerfEventAttachMechanism.Link : PerfEventAttachMechanism.Ioctl, auto.Mechanism);
    }

    private static void CallGetpgid()
    {
        for (int i = 0; i < Calls; i++)
            TracepointAttachTests.getpgid(MagicPid);
    }

    private static ulong Hits(BpfObject obj, uint slot) => obj.Maps["hits"].AsTyped<uint, ulong>()[slot];
}
