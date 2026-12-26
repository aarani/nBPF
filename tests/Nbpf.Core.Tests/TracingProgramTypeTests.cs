using System.Diagnostics;
using System.Globalization;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The tracing program types at the loader's own level, on every kernel from 5.4 up: what the probes find, what an older kernel is told it
/// lacks, and hand-assembled raw tracepoint and perf_event programs, which 5.4 has. What compiled programs of the newer types do is in
/// Nbpf.Compiler.Tests.
/// </summary>
public class TracingProgramTypeTests
{
    private static KernelFeatures Kernel => KernelFeatures.Running;

    // eng/kernel configures every one of these from the release it appears in. What the kernel has is read from its own BTF, not asked of the probes under test.
    [LinuxFact]
    public void Each_program_type_is_probed_as_present_from_its_release_on()
    {
        Assert.True(Kernel.HasProgramType(BpfProgType.RawTracepoint));
        Assert.True(Kernel.HasProgramType(BpfProgType.RawTracepointWritable));
        Assert.True(Kernel.HasProgramType(BpfProgType.PerfEvent));
        static bool Has(string since, string enumeration, string value) => KernelReleaseGate.Has(since, KernelAnswers.Lists(enumeration, value));

        Assert.Equal(Has("5.6", "bpf_prog_type", "BPF_PROG_TYPE_STRUCT_OPS"), Kernel.HasProgramType(BpfProgType.StructOps));
        Assert.Equal(Has("5.6", "bpf_map_type", "BPF_MAP_TYPE_STRUCT_OPS"), Kernel.HasMapType(BpfMapType.StructOps));
        Assert.Equal(Has("5.7", "bpf_prog_type", "BPF_PROG_TYPE_LSM"), Kernel.HasProgramType(BpfProgType.Lsm));
        Assert.Equal(Has("5.14", "bpf_prog_type", "BPF_PROG_TYPE_SYSCALL"), Kernel.HasProgramType(BpfProgType.Syscall));
    }

    [LinuxTheory]
    [InlineData(TracingAttachType.ModifyReturn, "security_file_open", 5, 7)]
    [InlineData(TracingAttachType.BtfTracepoint, "sys_enter", 5, 5)]
    [InlineData(TracingAttachType.Lsm, "file_open", 5, 7)]
    [InlineData(TracingAttachType.LsmCgroup, "socket_bind", 6, 0)]
    [InlineData(TracingAttachType.Iterator, "task", 5, 8)]
    public void A_btf_typed_program_loads_from_its_release_on_and_says_so_before(TracingAttachType type, string name, int major, int minor)
    {
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        var since = $"{major}.{minor}";
        var has = Kernel.HasAttachTarget(TracingAttachment.ProgramTypeFor(type), TracingAttachment.AttachTypeFor(type));
        if (!KernelReleaseGate.Has(since, has))
        {
            var e = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfProgram.LoadTracing(type, name, insns));
            Assert.Equal(since, e.MinimumKernel);
            return;
        }

        using var program = BpfProgram.LoadTracing(type, name, insns);
        Assert.Equal(new TracingTarget(type, name), program.TracingTarget);
        Assert.Equal(type is TracingAttachType.Lsm or TracingAttachType.LsmCgroup ? BpfProgType.Lsm : BpfProgType.Tracing, program.Type);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Lsm)]
    [InlineData(TracingAttachType.BtfTracepoint, "tracepoint")]
    [InlineData(TracingAttachType.Lsm, "security hook")]
    [InlineData(TracingAttachType.Iterator, "iterator")]
    public void A_name_the_kernel_does_not_have_is_refused_by_name(TracingAttachType type, string what)
    {
        if (KernelReleaseGate.IsOlderThan("5.8"))
            return; // no iterators to name one of

        var e = Assert.Throws<InvalidOperationException>(
            () => BpfProgram.LoadTracing(type, "nbpf_missing", [Asm.MovImm(Reg.R0, 0), Asm.Exit()]));
        Assert.Contains(what, e.Message);
        Assert.Contains("nbpf_missing", e.Message);
    }

    /// <summary>A program that writes 1 to the first entry of <paramref name="map"/>, whatever its type and context.</summary>
    private static BpfInsn[] Mark(BpfMap<uint, ulong> map)
    {
        var (lo, hi) = Asm.LoadMapFd(Reg.R1, map.Handle.Fd);
        return
        [
            lo, hi,
            Asm.MovReg(Reg.R2, Reg.R10),
            Asm.AddImm(Reg.R2, -4),
            Asm.StoreWordImm(Reg.R2, 0, 0),
            Asm.CallHelper(1), // bpf_map_lookup_elem
            Asm.JumpEqImm(Reg.R0, 0, 1),
            Asm.StoreDwordImm(Reg.R0, 0, 1),
            Asm.MovImm(Reg.R0, 0),
            Asm.Exit(),
        ];
    }

    private static void Eventually(Func<bool> condition, string what)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(10), what);
            Thread.SpinWait(100_000);
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.RawTracepoint)]
    public void A_raw_tracepoint_program_runs_until_detached()
    {
        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1, name: "t_raw_tp");
        using var program = BpfProgram.Load(BpfProgType.RawTracepoint, Mark(map), name: "t_raw_tp");

        using (var attachment = program.AttachRawTracepoint("sys_enter"))
        {
            Assert.Equal("sys_enter", attachment.Name);
            _ = File.Exists("/proc/self/status");
            Assert.Equal(1ul, map[0u]);
        }

        Eventually(() =>
        {
            map[0u] = 0;
            _ = File.Exists("/proc/self/status");
            return map[0u] == 0;
        }, "the program still runs after detaching");

        var e = Assert.Throws<BpfException>(() => program.AttachRawTracepoint("nbpf_missing"));
        Assert.Contains("nbpf_missing", e.Message);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.PerfEvent)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void A_perf_event_program_runs_on_the_samples_of_a_cpu_clock(PerfEventAttachMechanism mechanism)
    {
        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1, name: "t_perf");
        using var program = BpfProgram.Load(BpfProgType.PerfEvent, Mark(map), name: "t_perf");

        using var attachment = program.AttachPerfEvent(PerfEventOptions.CpuClock(1000), mechanism);
        Assert.True(attachment.EventCount >= 1);
        var links = KernelReleaseGate.Has("5.15", Kernel.HasAttachFeature(BpfAttachFeature.PerfLinkCookie)); // the cookie came with the link
        Assert.Equal(mechanism == PerfEventAttachMechanism.Ioctl || !links ? PerfEventAttachMechanism.Ioctl : PerfEventAttachMechanism.Link, attachment.Mechanism);
        Eventually(() => map[0u] == 1, "no sample ran the program");
    }

    [KernelFeatureFact(ProgType = BpfProgType.PerfEvent)]
    public void A_perf_event_program_follows_one_thread_where_asked()
    {
        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1, name: "t_perf");
        using var program = BpfProgram.Load(BpfProgType.PerfEvent, Mark(map), name: "t_perf");

        // "/proc/thread-self" reads as "<process>/task/<thread>".
        var thread = int.Parse(Path.GetFileName(new FileInfo("/proc/thread-self").LinkTarget!), CultureInfo.InvariantCulture);
        using var attachment = program.AttachPerfEvent(
            PerfEventOptions.Software(PerfSoftwareEvent.TaskClock, period: 100_000) with { ThreadId = thread });
        Assert.Equal(1, attachment.EventCount);

        // The event's clock runs only while this thread does.
        var spun = 0L;
        Eventually(() =>
        {
            for (var i = 0; i < 1_000_000; i++)
                spun += i;
            return map[0u] == 1;
        }, $"no sample ran the program (spun {spun})");
    }
}
