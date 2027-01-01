using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// <see cref="BpfLoadOptions.OnFallback"/>. The attach fallbacks are the ones the kernel the test runs on really takes: netlink, BPF_PROG_ATTACH and the
/// ioctl on the old kernels of CI's matrix, and nothing on the new ones. The others are forced by a kernel that is said to lack what it has. The reports
/// of BTF, helpers, per-CPU data and weak symbols are looked at where each is tested.
/// </summary>
[Collection(TestCgroup.Collection)]
public class FallbackReportTests
{
    /// <summary>The running kernel, but for having no multi-probe links.</summary>
    private sealed class WithoutMultiProbes : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => KernelFeatures.Running.HasMapType(type);
        public bool HasProgramType(BpfProgType type) => KernelFeatures.Running.HasProgramType(type);
        public bool HasHelper(BpfProgType programType, int helperId) => KernelFeatures.Running.HasHelper(programType, helperId);

        public bool HasAttachFeature(BpfAttachFeature feature) =>
            feature is not (BpfAttachFeature.KprobeMulti or BpfAttachFeature.UprobeMulti) && KernelFeatures.Running.HasAttachFeature(feature);
    }

    /// <summary>The running kernel, but for having no batch commands.</summary>
    private sealed class WithoutBatch : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => KernelFeatures.Running.HasMapType(type);
        public bool HasProgramType(BpfProgType type) => KernelFeatures.Running.HasProgramType(type);
        public bool HasHelper(BpfProgType programType, int helperId) => KernelFeatures.Running.HasHelper(programType, helperId);
        public bool HasMapBatchOperations => false;
    }

    private static (BpfObject Object, List<BpfFallback> Reports) Load(string name, IKernelFeatures? features = null)
    {
        var reports = new List<BpfFallback>();
        var obj = BpfObject.Load(
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o")),
            new BpfLoadOptions { Features = features, OnFallback = reports.Add });
        return (obj, reports);
    }

    /// <summary>One report of the kind, for the program, when the fallback was taken, and none when it was not.</summary>
    private static void Reported(List<BpfFallback> reports, BpfFallbackKind kind, string program, bool taken)
    {
        var of = reports.Where(r => r.Kind == kind).ToList();
        if (!taken)
        {
            Assert.Empty(of);
            return;
        }

        var report = Assert.Single(of);
        Assert.Equal(program, report.Subject);
        Assert.Contains($"'{program}'", report.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void XDP_over_netlink_is_said_when_netlink_was_not_asked_for()
    {
        using var veth = TestVethPair.Create();
        var (obj, reports) = Load("xdp-drop");
        using var _ = obj;
        var program = obj.Programs["xdp_bad_udp"];

        using (var attachment = program.AttachXdp(veth.Index, XdpAttachMode.Generic))
            Reported(reports, BpfFallbackKind.NetlinkAttach, "xdp_bad_udp", attachment.Mechanism == XdpAttachMechanism.Netlink);

        reports.Clear();
        using (program.AttachXdp(veth.Index, XdpAttachMode.Generic, XdpAttachMechanism.Netlink))
            Reported(reports, BpfFallbackKind.NetlinkAttach, "xdp_bad_udp", taken: false);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void A_cgroup_attachment_without_a_link_is_said()
    {
        using var cgroup = TestCgroup.Create();
        var (obj, reports) = Load("cgroup-drop");
        using var _ = obj;

        using var attachment = obj.Programs["drop_egress"].AttachCgroup(cgroup.Path);

        Reported(reports, BpfFallbackKind.ProgAttach, "drop_egress", attachment.Mechanism == CgroupAttachMechanism.ProgAttach);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void A_perf_event_ioctl_is_said()
    {
        var (obj, reports) = Load("tracepoint-count");
        using var _ = obj;

        using var attachment = obj.Programs["count_getpgid"].AttachTracepoint();

        Reported(reports, BpfFallbackKind.PerfEventIoctl, "count_getpgid", attachment.Mechanism == PerfEventAttachMechanism.Ioctl);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void Without_multi_probe_links_the_load_and_the_attach_are_both_said()
    {
        var (obj, reports) = Load("multi-probe", new WithoutMultiProbes());
        using var _ = obj;
        Assert.Contains(reports, r => r is { Kind: BpfFallbackKind.PlainKprobeLoad, Subject: "kernel_entry" });
        reports.Clear();
        var function = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getpgid" : "__x64_sys_getpgid";

        using var attachment = obj.Programs["kernel_entry"].AttachKprobeMulti([function]);

        Assert.Equal(MultiProbeMechanism.PerProbe, attachment.Mechanism);
        Reported(reports, BpfFallbackKind.ProbePerFunction, "kernel_entry", taken: true);
        // The probes of the fallback say nothing of their own.
        Assert.Single(reports);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Batch_operations_done_one_key_at_a_time_are_said_once_for_a_map()
    {
        var (obj, reports) = Load("xdp-drop");
        using var _ = obj;
        var map = obj.Maps["output_map"].AsTyped<uint, ulong>();
        map.Features = new WithoutBatch();

        map.ReadAll();
        map.ReadAll();

        var report = Assert.Single(reports, r => r.Kind == BpfFallbackKind.MapOperationsOneByOne);
        Assert.Equal("output_map", report.Subject);
    }

    // XDP_FLAGS_REPLACE is from 5.7, BPF_F_REPLACE from 5.6.
    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_netlink_replace_the_kernel_does_not_check_is_said()
    {
        using var veth = TestVethPair.Create();
        var (obj, reports) = Load("xdp-drop");
        using var _ = obj;
        var program = obj.Programs["xdp_bad_udp"];
        using var attachment = program.AttachXdp(veth.Index, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);

        attachment.Update(program);

        Reported(reports, BpfFallbackKind.UncheckedReplace, "xdp_bad_udp", Environment.OSVersion.Version < new Version(5, 7));
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void A_cgroup_replace_without_BPF_F_REPLACE_is_said()
    {
        using var cgroup = TestCgroup.Create();
        var (obj, reports) = Load("cgroup-drop");
        using var _ = obj;
        using var attachment = obj.Programs["drop_egress"].AttachCgroup(cgroup.Path, CgroupAttachType.InetEgress, CgroupAttachMechanism.ProgAttach);

        attachment.Update(obj.Programs["drop_ingress"]);

        Reported(reports, BpfFallbackKind.UncheckedReplace, "drop_ingress", Environment.OSVersion.Version < new Version(5, 6));
    }

    [StructOpsCallsFact]
    public void A_struct_ops_registration_without_a_link_is_said()
    {
        var (obj, reports) = Load("struct-ops");
        using var _ = obj;

        using var attachment = obj.StructOps["by_map"].Attach();

        Reported(reports, BpfFallbackKind.StructOpsWithoutLink, "by_map", attachment.Mechanism == StructOpsAttachMechanism.Map);
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void A_USDT_probe_found_without_cookies_is_said()
    {
        _ = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args"); // loads the library
        var (obj, reports) = Load("usdt");
        using var owned = obj;

        using var attachment = obj.Programs["read_args"].AttachUsdt(UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId);

        Reported(reports, BpfFallbackKind.UsdtWithoutCookies, "read_args", !KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.PerfLinkCookie));
    }

    // Arenas are from 6.9, and an offset of 512 MiB or more into one from 7.0.
    [KernelFeatureFact(MapType = BpfMapType.Arena, ProgType = BpfProgType.SchedCls)]
    public void Arena_globals_put_at_the_start_are_said()
    {
        var (obj, reports) = Load("arena");
        using var _ = obj;

        Assert.Equal(Environment.OSVersion.Version < new Version(7, 0), reports.Any(r => r.Kind == BpfFallbackKind.ArenaDataAtStart));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Globals_that_cannot_be_mapped_are_said()
    {
        var (obj, reports) = Load("global-sections");
        using var _ = obj;

        // BPF_F_MMAPABLE is from 5.5.
        Assert.Equal(Environment.OSVersion.Version < new Version(5, 5), reports.Any(r => r.Kind == BpfFallbackKind.GlobalsNotMapped));
    }
}
