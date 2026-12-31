using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Kprobe programs attached to a live kernel function: the getpgid syscall wrapper, entry
/// and return. The kprobe-count fixture counts calls that pass the same magic pid the
/// tracepoint tests use, so the entry count is exact. Each test runs once per mechanism:
/// on 5.15+ <c>Auto</c> is a bpf_link and the forced ioctl run covers the fallback;
/// before 5.15 both are the ioctl. Needs kprobes (CONFIG_KPROBE_EVENTS), not tracefs:
/// the probe is created through the kprobe perf PMU.
/// </summary>
public class KprobeAttachTests
{
    private const int Calls = 5;

    /// <summary>Mirrors MAGIC_PID in kprobe-count.bpf.c ("nBPF"), which is compiled in.
    /// The tracepoint tests use another value so that the two classes, which run in
    /// parallel, can't count each other's calls.</summary>
    private const int MagicPid = 0x6E425046;

    private static readonly byte[] CountObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "kprobe-count.bpf.o"));

    /// <summary>The fixture's programs for this machine, and the wrapper they probe.</summary>
    private static (string Entry, string Return, string Wrapper) ForThisArchitecture =>
        RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => ("getpgid_entry_x64", "getpgid_return_x64", "__x64_sys_getpgid"),
            Architecture.Arm64 => ("getpgid_entry_arm64", "getpgid_return_arm64", "__arm64_sys_getpgid"),
            var other => throw new PlatformNotSupportedException($"No kprobe fixture for {other}."),
        };

    [Theory]
    [InlineData("kprobe/do_sys_openat2", "do_sys_openat2", 0ul, false)]
    [InlineData("kprobe/do_sys_openat2+0x10", "do_sys_openat2", 16ul, false)]
    [InlineData("kprobe/do_sys_openat2+16", "do_sys_openat2", 16ul, false)]
    [InlineData("kretprobe/do_sys_openat2", "do_sys_openat2", 0ul, true)]
    public void Section_name_gives_the_probe(string section, string function, ulong offset, bool isReturnProbe)
    {
        Assert.Equal((function, offset, isReturnProbe), KprobeAttachment.ParseSection(section));
    }

    [Theory]
    [InlineData("kprobe/")]                       // no function
    [InlineData("kprobe/+0x10")]                  // offset of nothing
    [InlineData("kprobe/do_sys_openat2+")]        // empty offset
    [InlineData("kprobe/do_sys_openat2+0xzz")]    // not hex
    [InlineData("kprobe/a/b")]                    // function names have no slashes
    [InlineData("kretprobe/do_sys_openat2+0x10")] // a return probe takes no offset
    [InlineData("tracepoint/syscalls/sys_enter_getpgid")]
    public void Section_name_that_is_not_a_kprobe_is_refused(string section)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => KprobeAttachment.ParseSection(section));
        Assert.Contains(section, ex.Message);
    }

    [Fact]
    public void Non_kprobe_program_is_refused()
    {
        // Checked before sysfs or any syscall, so an empty handle does.
        var tracepoint = new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint);

        var ex = Assert.Throws<ArgumentException>(() => tracepoint.AttachKprobe("do_sys_openat2"));
        Assert.Contains("Tracepoint", ex.Message);
    }

    [Fact]
    public void Hand_assembled_program_needs_the_function_spelled_out()
    {
        var handLoaded = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        Assert.Throws<InvalidOperationException>(() => handLoaded.AttachKprobe());
    }

    [Theory]
    [InlineData("")]
    [InlineData("do sys openat2")]
    [InlineData("do_sys_openat2\0")]
    public void Function_must_look_like_a_kernel_symbol(string function)
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        Assert.ThrowsAny<ArgumentException>(() => program.AttachKprobe(function));
        Assert.ThrowsAny<ArgumentException>(() => program.AttachKretprobe(function));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Kprobe)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void Entry_probe_counts_magic_getpgid_calls_until_detached(PerfEventAttachMechanism mechanism)
    {
        var (entry, _, wrapper) = ForThisArchitecture;
        using var obj = BpfObject.Load(CountObject);

        // From the section name alone: SEC("kprobe/<wrapper>").
        using (var attachment = obj.Programs[entry].AttachKprobe(mechanism))
        {
            Assert.Equal(wrapper, attachment.Function);
            Assert.False(attachment.IsReturnProbe);
            Assert.NotEqual(PerfEventAttachMechanism.Auto, attachment.Mechanism);
            if (mechanism == PerfEventAttachMechanism.Ioctl)
                Assert.Equal(PerfEventAttachMechanism.Ioctl, attachment.Mechanism);

            // The probe fires synchronously in the syscall, so no waiting is needed.
            ProbeRuns.Count(CallGetpgid, ProbeCount.Exactly(obj.Programs[entry], "entries", () => Hits(obj, 0), Calls));
        }

        // Detached. Closing the attachment may not finish detaching before close returns (see DetachSettle), so wait
        // until calls stop counting, and that is the check.
        DetachSettle.Settle(() => TracepointAttachTests.getpgid(MagicPid), () => Hits(obj, 0));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Kprobe)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void Return_probe_sees_getpgid_fail_with_esrch_until_detached(PerfEventAttachMechanism mechanism)
    {
        var (_, @return, wrapper) = ForThisArchitecture;
        using var obj = BpfObject.Load(CountObject);

        // By function name, through the explicit kretprobe API.
        using (var attachment = obj.Programs[@return].AttachKretprobe(wrapper, mechanism))
        {
            Assert.True(attachment.IsReturnProbe);
            Assert.Equal(0ul, attachment.Offset);

            // Every -ESRCH return on the machine counts, so ours are a lower bound.
            ProbeRuns.Count(
                () =>
                {
                    for (int i = 0; i < Calls; i++)
                        Assert.Equal(-1, TracepointAttachTests.getpgid(MagicPid));
                },
                ProbeCount.AtLeast(obj.Programs[@return], "returns of -ESRCH", () => Hits(obj, 1), Calls));
        }

        // Detached. Closing the attachment may not finish detaching before close returns (see DetachSettle), so wait
        // until calls stop counting, and that is the check.
        DetachSettle.Settle(() => TracepointAttachTests.getpgid(MagicPid), () => Hits(obj, 1));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void Unknown_function_is_refused_by_the_kernel_with_its_name()
    {
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs[ForThisArchitecture.Entry];

        var ex = Assert.Throws<BpfException>(() => program.AttachKprobe("nbpf_no_such_function"));
        Assert.Contains("nbpf_no_such_function", ex.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void Auto_uses_a_link_exactly_when_the_kernel_has_perf_event_links()
    {
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs[ForThisArchitecture.Entry];

        bool hasLinks;
        try
        {
            using var link = program.AttachKprobe(PerfEventAttachMechanism.Link);
            Assert.Equal(PerfEventAttachMechanism.Link, link.Mechanism);
            hasLinks = true;
        }
        catch (BpfFeatureUnsupportedException e)
        {
            Assert.Equal("5.15", e.MinimumKernel);
            hasLinks = false;
        }

        using var auto = program.AttachKprobe();
        Assert.Equal(hasLinks ? PerfEventAttachMechanism.Link : PerfEventAttachMechanism.Ioctl, auto.Mechanism);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe, Pinning = true)]
    public void A_pinned_kprobe_link_keeps_the_probe_until_its_last_pin_goes()
    {
        const int EOPNOTSUPP = 95;
        using var pins = new PinDirectory();
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs[ForThisArchitecture.Entry];

        using (var ioctl = program.AttachKprobe(PerfEventAttachMechanism.Ioctl))
        {
            var refused = Assert.Throws<InvalidOperationException>(() => ioctl.Pin(pins["ioctl"]));
            Assert.Contains("PERF_EVENT_IOC_SET_BPF", refused.Message);
        }

        using (var attachment = program.AttachKprobe())
        {
            if (attachment.Mechanism == PerfEventAttachMechanism.Ioctl)
                return; // before 5.15 there is no link to pin, as the refusal above said
            attachment.Pin(pins["kprobe"]);
            Assert.False(attachment.DetachesOnProcessExit);
        }

        // Disposed, probe and all, and still counting.
        ProbeRuns.Count(CallGetpgid, ProbeCount.AtLeast(program, "entries after dispose", () => Hits(obj, 0), Calls));

        using (var link = BpfLink.Open(pins["kprobe"]))
        {
            Assert.Equal(BpfLinkType.PerfEvent, link.Type);
            var cannot = Assert.Throws<BpfException>(link.Detach);
            Assert.Equal(EOPNOTSUPP, cannot.Errno);
            link.Pin(pins["second"]);
        }

        BpfFs.Unpin(pins["kprobe"]);
        ProbeRuns.Count( // the second pin holds it
            () => TracepointAttachTests.getpgid(MagicPid),
            ProbeCount.AtLeast(program, "entries with the second pin", () => Hits(obj, 0), 1));
        BpfFs.Unpin(pins["second"]);
        DetachSettle.Settle(() => TracepointAttachTests.getpgid(MagicPid), () => Hits(obj, 0));
    }

    private static void CallGetpgid()
    {
        for (int i = 0; i < Calls; i++)
            TracepointAttachTests.getpgid(MagicPid);
    }

    private static ulong Hits(BpfObject obj, uint slot) => obj.Maps["hits"].AsTyped<uint, ulong>()[slot];
}
