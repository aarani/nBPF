using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// fentry/fexit programs, loaded against the running kernel's BTF and attached to a live
/// kernel function. The fentry-count fixture traces bpf_fentry_test1, which the kernel
/// calls once per BPF_PROG_TEST_RUN of a tracing program, so a test can trigger it on
/// demand and expect exact counts. fentry is 5.5+; on 5.4 the load itself must say so.
/// </summary>
[Collection(TracingAttachTests.TestRuns)]
public class TracingAttachTests
{
    /// <summary>
    /// A test run of any tracing program calls <c>bpf_fentry_test1</c>, whose calls these tests count, so every class that test-runs one is in this collection,
    /// which runs its tests one at a time.
    /// </summary>
    internal const string TestRuns = "Test runs of tracing programs";

    private const int Runs = 3;

    private static readonly byte[] CountObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "fentry-count.bpf.o"));

    [Theory]
    [InlineData("fentry/do_unlinkat", TracingAttachType.Fentry, "do_unlinkat")]
    [InlineData("fexit/bpf_fentry_test1", TracingAttachType.Fexit, "bpf_fentry_test1")]
    [InlineData("fmod_ret/security_file_open", TracingAttachType.ModifyReturn, "security_file_open")]
    [InlineData("tp_btf/sched_process_exec", TracingAttachType.BtfTracepoint, "sched_process_exec")]
    [InlineData("lsm/file_open", TracingAttachType.Lsm, "file_open")]
    [InlineData("lsm_cgroup/socket_bind", TracingAttachType.LsmCgroup, "socket_bind")]
    [InlineData("iter/task_file", TracingAttachType.Iterator, "task_file")]
    public void Section_name_gives_the_target(string section, TracingAttachType type, string function)
    {
        Assert.Equal(new TracingTarget(type, function), TracingAttachment.ParseSection(section));
    }

    [Theory]
    [InlineData("fentry/")]
    [InlineData("fexit/a/b")]
    public void Section_name_without_a_function_is_refused(string section)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TracingAttachment.ParseSection(section));
        Assert.Contains(section, ex.Message);
    }

    [Theory]
    [InlineData("fentry.s/do_unlinkat", TracingAttachType.Fentry)]
    [InlineData("fmod_ret.s/security_file_open", TracingAttachType.ModifyReturn)]
    [InlineData("lsm.s/file_open", TracingAttachType.Lsm)]
    [InlineData("iter.s/task_file", TracingAttachType.Iterator)]
    public void A_sleepable_section_says_so(string section, TracingAttachType type)
    {
        var target = TracingAttachment.ParseSection(section)!;
        Assert.Equal((type, true), (target.AttachType, target.Sleepable));
    }

    [Fact]
    public void Other_sections_are_not_tracing_targets()
    {
        Assert.Null(TracingAttachment.ParseSection("kprobe/do_unlinkat"));
    }

    [Fact]
    public void Non_tracing_program_is_refused()
    {
        var kprobe = new BpfProgram(new BpfProgHandle(), BpfProgType.Kprobe);

        var ex = Assert.Throws<ArgumentException>(() => kprobe.AttachTracing());
        Assert.Contains("Kprobe", ex.Message);
    }

    [Fact]
    public void Tracing_programs_are_loaded_for_a_function_not_through_plain_load()
    {
        Assert.Throws<ArgumentException>(
            () => BpfProgram.Load(BpfProgType.Tracing, [Asm.MovImm(Reg.R0, 0), Asm.Exit()]));
    }

    // Needs a kernel with fentry, not just kernel BTF: on one without (5.4), "needs 5.5"
    // rightly comes first, before any function name is looked at.
    [KernelFeatureFact(ProgType = BpfProgType.Tracing)]
    public void Unknown_function_is_refused_before_loading()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => BpfProgram.LoadTracing(
            TracingAttachType.Fentry, "nbpf_no_such_function", [Asm.MovImm(Reg.R0, 0), Asm.Exit()]));
        Assert.Contains("nbpf_no_such_function", ex.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing)]
    public void Fentry_and_fexit_count_calls_until_detached()
    {
        using var obj = BpfObject.Load(CountObject);
        var entry = obj.Programs["count_entry"];
        var exit = obj.Programs["count_exit"];
        Assert.Equal(new TracingTarget(TracingAttachType.Fentry, "bpf_fentry_test1"), entry.TracingTarget);
        Assert.Equal(new TracingTarget(TracingAttachType.Fexit, "bpf_fentry_test1"), exit.TracingTarget);

        using (var entryAttachment = entry.AttachTracing())
        using (var exitAttachment = exit.AttachTracing())
        {
            Assert.Equal("bpf_fentry_test1", entryAttachment.Function);
            Assert.Equal(TracingAttachType.Fexit, exitAttachment.AttachType);

            // Each test run calls bpf_fentry_test1(1) once; both programs see it.
            for (int i = 0; i < Runs; i++)
                entry.TestRunTracing();
            Assert.Equal((ulong)Runs, Hits(obj, 0));
            Assert.Equal((ulong)Runs, Hits(obj, 1));
        }

        // Detached: the function still runs, uncounted. Closing the attachment may not finish detaching before close returns
        // (6.1 counted the next three calls too, 6 against 3; see DetachSettle), so wait until calls stop counting, and that is the check.
        DetachSettle.Settle(() => entry.TestRunTracing(), () => Hits(obj, 0));
        DetachSettle.Settle(() => entry.TestRunTracing(), () => Hits(obj, 1));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing)]
    public void Hand_assembled_fentry_loads_attaches_and_detaches()
    {
        var attachesAgain = KernelReleaseGate.Has("5.13", KernelAttachesAgain());
        using var program = LoadEmptyFentry();

        using (var attachment = program.AttachTracing())
            Assert.Equal("bpf_fentry_test1", attachment.Function);

        // Detached, it can be attached again, from 5.13: before that the first attach clears the
        // program's saved target, and the second one is refused saying so (5.10's kernel source and its
        // CI run both show it; the boundary is the v5.12 and v5.13 tags of kernel/bpf/syscall.c).
        if (!attachesAgain)
        {
            var refused = Assert.Throws<BpfFeatureUnsupportedException>(() => program.AttachTracing());
            Assert.Equal("5.13", refused.MinimumKernel);
            return;
        }

        using var again = program.AttachTracing();
        Assert.Equal(TracingAttachType.Fentry, again.AttachType);
    }

    private static BpfProgram LoadEmptyFentry() => BpfProgram.LoadTracing(
        TracingAttachType.Fentry, "bpf_fentry_test1", [Asm.MovImm(Reg.R0, 0), Asm.Exit()], name: "t_fentry");

    /// <summary>Whether the kernel attaches a detached tracing program a second time: asked with bpf(2) itself, of a program of its own.</summary>
    private static bool KernelAttachesAgain()
    {
        const int ENOENT = 2;
        using var program = LoadEmptyFentry();
        var first = BpfSyscall.TryRawTracepointOpen(program.Handle);
        Assert.True(first >= 0, $"the first attach failed with errno {-first}");
        BpfFdHandle.CloseFd(first);

        var second = BpfSyscall.TryRawTracepointOpen(program.Handle);
        if (second < 0)
        {
            Assert.Equal(-ENOENT, second);
            return false;
        }

        BpfFdHandle.CloseFd(second);
        return true;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing, Pinning = true)]
    public void A_pinned_fentry_link_stays_attached_until_it_is_unpinned()
    {
        using var pins = new PinDirectory();
        using var obj = BpfObject.Load(CountObject);
        var entry = obj.Programs["count_entry"];

        using (var attachment = entry.AttachTracing())
        {
            // Before 5.7 what holds the program is an fd of BPF_RAW_TRACEPOINT_OPEN, not a bpf_link.
            if (!KernelReleaseGate.Has("5.7", KernelAnswers.IsLink(attachment.LinkHandle!.Fd)))
            {
                Assert.Equal("5.7", Assert.Throws<BpfFeatureUnsupportedException>(() => attachment.Pin(pins["fentry"])).MinimumKernel);
                return;
            }

            attachment.Pin(pins["fentry"]);
        }

        entry.TestRunTracing();
        Assert.Equal(1UL, Hits(obj, 0));
        BpfFs.Unpin(pins["fentry"]);
        DetachSettle.Settle(() => entry.TestRunTracing(), () => Hits(obj, 0));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing, Pinning = true)]
    public void An_opened_fentry_program_attaches_when_its_section_is_given()
    {
        using var pins = new PinDirectory();
        using (var obj = BpfObject.Load(CountObject))
            obj.Programs["count_entry"].Pin(pins["entry"]);

        using (var bare = BpfProgram.Open(pins["entry"]))
            Assert.Contains("section name", Assert.Throws<ArgumentException>(() => bare.AttachTracing()).Message);

        using var program = BpfProgram.Open(pins["entry"], "fentry/bpf_fentry_test1");
        using var attachment = program.AttachTracing();
        Assert.Equal("bpf_fentry_test1", attachment.Function);
    }

    [KernelBtfFact]
    public void Fentry_object_on_a_kernel_without_fentry_says_it_needs_5_5()
    {
        // Where fentry exists the load just works, and the tests above cover it. Where it
        // doesn't (5.4), the load must say what's missing, not fail with a bare EINVAL.
        if (KernelFeatures.Running.HasProgramType(BpfProgType.Tracing))
        {
            using var loaded = BpfObject.Load(CountObject);
            Assert.Equal(2, loaded.Programs.Count);
            return;
        }

        var ex = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfObject.Load(CountObject));
        Assert.Equal("5.5", ex.MinimumKernel);
        Assert.Contains("BPF_PROG_TYPE_TRACING", ex.Feature);
    }

    [LinuxFact]
    public void Missing_fentry_is_reported_before_the_function_is_looked_up()
    {
        // What 5.4 showed: there, bpf_fentry_test1 is missing from the kernel's BTF too
        // (it arrived with fentry), and looking it up first blamed the function. Pretend
        // to be such a kernel; the error must name the program type, and kernel BTF must
        // not even be needed to say so.
        var options = new BpfLoadOptions { Features = new WithoutTracing(KernelFeatures.Running) };

        var ex = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfObject.Load(CountObject, options));
        Assert.Equal("5.5", ex.MinimumKernel);
        Assert.Contains("BPF_PROG_TYPE_TRACING", ex.Feature);
    }

    private static ulong Hits(BpfObject obj, uint slot) => obj.Maps["hits"].AsTyped<uint, ulong>()[slot];

    /// <summary>The running kernel's answers, except that it has no tracing programs.</summary>
    private sealed class WithoutTracing(IKernelFeatures inner) : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => inner.HasMapType(type);
        public bool HasProgramType(BpfProgType type) => type != BpfProgType.Tracing && inner.HasProgramType(type);
        public bool HasHelper(BpfProgType programType, int helperId) => inner.HasHelper(programType, helperId);
    }
}
