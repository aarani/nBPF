using System.Diagnostics;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Tracepoint programs attached to live tracepoints. The tracepoint-count fixture counts
/// getpgid() calls that pass a magic pid, so each test knows exactly how many hits to
/// expect.
/// Attached means every call is counted; detached means none is. Each test runs once per
/// mechanism: on 5.15+ <c>Auto</c> is a bpf_link and the forced ioctl run covers the
/// fallback; before 5.15 both are the ioctl.
/// </summary>
public class TracepointAttachTests
{
    private const int Calls = 5;

    /// <summary>"nBPT" as a pid: above any pid_max, so getpgid just fails with ESRCH. It
    /// differs from the kprobe tests' magic pid on purpose: those tests run in parallel
    /// with these and call getpgid too, and this fixture counts every caller's calls.</summary>
    internal const int MagicPid = 0x6E425054;

    private static readonly byte[] CountObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "tracepoint-count.bpf.o"));

    [DllImport("libc")]
    internal static extern int getpgid(int pid);

    [Theory]
    [InlineData("tracepoint/syscalls/sys_enter_execve", "syscalls", "sys_enter_execve")]
    [InlineData("tp/sched/sched_switch", "sched", "sched_switch")]
    public void Section_name_gives_the_category_and_name(string section, string category, string name)
    {
        Assert.Equal((category, name), TracepointAttachment.ParseSection(section));
    }

    [Theory]
    [InlineData("tracepoint/syscalls")]          // no name
    [InlineData("tracepoint/syscalls/")]         // empty name
    [InlineData("tracepoint//sys_enter_execve")] // empty category
    [InlineData("tracepoint/a/b/c")]             // names have no slashes
    [InlineData("tp")]
    [InlineData("xdp")]                          // not a tracepoint section at all
    public void Section_name_that_is_not_a_tracepoint_is_refused(string section)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TracepointAttachment.ParseSection(section));
        Assert.Contains(section, ex.Message);
    }

    [Fact]
    public void Non_tracepoint_program_is_refused()
    {
        // Checked before tracefs or any syscall, so an empty handle does.
        var xdp = new BpfProgram(new BpfProgHandle(), BpfProgType.Xdp);

        var ex = Assert.Throws<ArgumentException>(() => xdp.AttachTracepoint("syscalls", "sys_enter_getpgid"));
        Assert.Contains("Xdp", ex.Message);
    }

    [Fact]
    public void Hand_assembled_program_needs_the_tracepoint_spelled_out()
    {
        var handLoaded = new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint);

        Assert.Throws<InvalidOperationException>(() => handLoaded.AttachTracepoint());
    }

    [Theory]
    [InlineData("..", "x")]
    [InlineData("syscalls", "../../../etc/passwd")]
    [InlineData("", "sys_enter_getpgid")]
    public void Category_and_name_must_be_single_tracefs_directory_names(string category, string name)
    {
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint);

        Assert.ThrowsAny<ArgumentException>(() => program.AttachTracepoint(category, name));
    }

    [KernelFeatureFact(Tracefs = true)]
    public void Unknown_tracepoint_is_refused_by_name()
    {
        // The id lookup fails before anything reaches the kernel.
        var program = new BpfProgram(new BpfProgHandle(), BpfProgType.Tracepoint);

        var ex = Assert.Throws<ArgumentException>(
            () => program.AttachTracepoint("syscalls", "sys_enter_nbpf_missing"));
        Assert.Contains("syscalls/sys_enter_nbpf_missing", ex.Message);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void Counts_getpgid_calls_with_the_magic_pid_until_detached(PerfEventAttachMechanism mechanism)
    {
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs["count_getpgid"];
        Assert.Equal("tracepoint/syscalls/sys_enter_getpgid", program.SectionName);
        SetMagic(obj);

        using (var attachment = program.AttachTracepoint(mechanism))
        {
            Assert.Equal(("syscalls", "sys_enter_getpgid"), (attachment.Category, attachment.Name));
            Assert.NotEqual(PerfEventAttachMechanism.Auto, attachment.Mechanism);
            if (mechanism == PerfEventAttachMechanism.Ioctl)
                Assert.Equal(PerfEventAttachMechanism.Ioctl, attachment.Mechanism);

            // The program runs synchronously on the syscall's entry, so the count is
            // already there when getpgid returns; no waiting needed.
            ProbeRuns.Count(
                () =>
                {
                    for (int i = 0; i < Calls; i++)
                        getpgid(MagicPid);
                },
                ProbeCount.Exactly(program, "calls", () => Hits(obj), Calls));
        }

        // Detached. Closing the attachment may not finish detaching before close returns (see DetachSettle), so wait
        // until calls stop counting, and that is the check.
        DetachSettle.Settle(() => getpgid(MagicPid), () => Hits(obj));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void Two_programs_can_share_a_tracepoint()
    {
        // Unlike XDP's one-program-per-interface, a tracepoint runs every program
        // attached to it: each attachment has a perf event of its own.
        using var first = BpfObject.Load(CountObject);
        using var second = BpfObject.Load(CountObject);
        SetMagic(first);
        SetMagic(second);

        using (first.Programs["count_getpgid"].AttachTracepoint())
        using (second.Programs["count_getpgid"].AttachTracepoint())
        {
            ProbeRuns.Count(
                () => getpgid(MagicPid),
                ProbeCount.Exactly(first.Programs["count_getpgid"], "the first program's calls", () => Hits(first), 1),
                ProbeCount.Exactly(second.Programs["count_getpgid"], "the second program's calls", () => Hits(second), 1));
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void Auto_uses_a_link_exactly_when_the_kernel_has_perf_event_links()
    {
        using var obj = BpfObject.Load(CountObject);
        var program = obj.Programs["count_getpgid"];

        // Forcing a link either works (5.15+) or says what it needs, never a bare errno.
        bool hasLinks;
        try
        {
            using var link = program.AttachTracepoint(PerfEventAttachMechanism.Link);
            Assert.Equal(PerfEventAttachMechanism.Link, link.Mechanism);
            hasLinks = true;
        }
        catch (BpfFeatureUnsupportedException e)
        {
            Assert.Equal("5.15", e.MinimumKernel);
            hasLinks = false;
        }

        using var auto = program.AttachTracepoint();
        Assert.Equal(
            hasLinks ? PerfEventAttachMechanism.Link : PerfEventAttachMechanism.Ioctl,
            auto.Mechanism);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf, ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void Clang_sample_attaches_by_its_section_name_and_sees_an_exec()
    {
        // The phase 1 object, end to end: loaded, attached through SEC("tracepoint/
        // syscalls/sys_enter_execve") alone, and run by a real execve. Its counts map is
        // keyed by min_uid (0), and every exec on the machine bumps it, so only "at
        // least one" can be asserted.
        using var obj = BpfObject.Load(ObjectFixture.Bytes);
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();

        using (obj.Programs["handle_exec"].AttachTracepoint())
        {
            ProbeRuns.Count(
                () =>
                {
                    using var child = Process.Start(new ProcessStartInfo("/bin/true") { UseShellExecute = false })!;
                    child.WaitForExit();
                },
                ProbeCount.AtLeast(obj.Programs["handle_exec"], "execs", () => counts.TryGetValue(0u, out ulong execs) ? execs : 0, 1));
        }
    }

    private static void SetMagic(BpfObject obj)
        => obj.Maps["magic"].AsTyped<uint, ulong>().Update(0u, (ulong)MagicPid);

    private static ulong Hits(BpfObject obj) => obj.Maps["hits"].AsTyped<uint, ulong>()[0u];
}
