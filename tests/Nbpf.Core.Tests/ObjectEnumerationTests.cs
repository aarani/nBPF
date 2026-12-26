using System.Runtime.InteropServices;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Listing the kernel's programs, maps, BTF and links by id, opening them and reading what the kernel says of them. Each test attaches something of
/// its own and finds it among everything there is, which on a CI machine is a lot. In the collection that runs alone: some move the process into a
/// cgroup, and the counts of what is attached are only this test's while nothing else attaches.
/// </summary>
[Collection(TestCgroup.Collection)]
public class ObjectEnumerationTests
{
    private const uint NoSuchId = 0x7FFF_FFF0;

    private static readonly byte[] TcDrop = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "tc-drop.bpf.o"));

    private static string Getpgid => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getpgid" : "__x64_sys_getpgid";

    private static BpfProgram Trivial(BpfProgType type, string name, int returns = 0) =>
        BpfProgram.Load(type, [Asm.MovImm(Reg.R0, returns), Asm.Exit()], "GPL", name);

    private static BpfProgram Trivial(BpfProgType type, BpfAttachType expected, int returns) => new(
        BpfSyscall.LoadProgram(type, [Asm.MovImm(Reg.R0, returns), Asm.Exit()], expectedAttachType: (uint)expected), type);

    /// <summary>The link with the program, among everything the kernel lists.</summary>
    private static TInfo LinkOf<TInfo>(BpfProgram program) where TInfo : BpfLinkInfo
    {
        var id = program.GetInfo().Id;
        var link = Assert.Single(BpfLink.List(), l => l.ProgramId == id);
        return Assert.IsType<TInfo>(link);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void A_loaded_program_is_listed_and_opens_by_id()
    {
        using var program = Trivial(BpfProgType.SchedCls, "nbpf_listed", returns: 2);
        var info = program.GetInfo();
        Assert.NotEqual(0u, info.Id);

        Assert.Contains(info.Id, BpfProgram.ListIds());
        var listed = Assert.Single(BpfProgram.List(), p => p.Id == info.Id);
        Assert.Equal(BpfProgType.SchedCls, listed.Type);
        Assert.Equal("nbpf_listed", listed.Name);
        Assert.Equal(info.Tag, listed.Tag);
        Assert.Equal(16, listed.Tag.Length);
        Assert.NotEqual(0u, listed.XlatedLength);
        Assert.Empty(listed.MapIds);

        using var again = BpfProgram.OpenById(info.Id);
        Assert.Equal(BpfProgType.SchedCls, again.Type);
        Assert.Equal(2u, again.TestRun(new byte[64]));

        var missing = Assert.Throws<BpfException>(() => BpfProgram.OpenById(NoSuchId));
        Assert.Contains($"no BPF program with id {NoSuchId}", missing.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void A_map_is_listed_opens_by_id_and_is_among_its_programs_maps()
    {
        using var obj = BpfObject.Load(TcDrop);
        var hits = obj.Maps["hits"];
        var info = hits.GetInfo();

        Assert.Contains(info.Id, BpfObjectMap.ListIds());
        var listed = Assert.Single(BpfObjectMap.List(), m => m.Id == info.Id);
        Assert.Equal((hits.Type, hits.KeySize, hits.ValueSize, hits.MaxEntries), (listed.Type, listed.KeySize, listed.ValueSize, listed.MaxEntries));
        Assert.Equal("hits", listed.Name);

        Assert.Contains(info.Id, obj.Programs["drop_egress"].GetInfo().MapIds);

        hits.AsTyped<uint, ulong>()[0] = 42;
        using var again = BpfObjectMap.OpenById(info.Id, BpfMapAccess.ReadOnly);
        Assert.Equal(42ul, again.AsTyped<uint, ulong>()[0]);
        Assert.Throws<BpfPermissionException>(() => again.AsTyped<uint, ulong>()[0] = 1);

        Assert.Throws<BpfException>(() => BpfObjectMap.OpenById(NoSuchId));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.11")]
    public void The_kernels_btf_is_listed_under_its_name()
    {
        if (!File.Exists(KernelBtf.VmlinuxPath))
            return; // a kernel built without its BTF has none to list

        var vmlinux = Assert.Single(BpfBtfInfo.List(), b => b.Name == "vmlinux");
        Assert.True(vmlinux.IsKernel);
        Assert.NotEqual(0u, vmlinux.Size);
        Assert.Contains(vmlinux.Id, BpfBtfInfo.ListIds());

        using var handle = BpfBtfInfo.OpenById(vmlinux.Id);
        var data = BpfBtfInfo.ReadData(handle);
        Assert.Equal((int)vmlinux.Size, data.Length);
        Assert.NotNull(Nbpf.Btf.BtfReader.Read(data).Find("task_struct", Nbpf.Btf.BtfKind.Struct));
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true, MinKernel = "5.8")]
    public void A_cgroup_link_says_its_cgroup_and_hook()
    {
        using var parent = TestCgroup.Create();
        var child = Path.Combine(parent.Path, "child");
        Directory.CreateDirectory(child);
        try
        {
            using var program = Trivial(BpfProgType.CgroupSkb, "nbpf_cg_link", returns: 1);
            uint id;
            using (program.AttachCgroup(parent.Path, CgroupAttachType.InetEgress, CgroupAttachMechanism.Link))
            {
                var link = LinkOf<BpfCgroupLinkInfo>(program);
                Assert.Equal((BpfLinkType.Cgroup, (BpfAttachType?)BpfAttachType.CgroupInetEgress), (link.Type, link.AttachType));
                using (program.AttachCgroup(child, CgroupAttachType.InetEgress, CgroupAttachMechanism.Link))
                {
                    var other = Assert.Single(BpfLink.List().OfType<BpfCgroupLinkInfo>(), l => l.ProgramId == link.ProgramId && l.Id != link.Id);
                    Assert.NotEqual(link.CgroupId, other.CgroupId);
                }

                using var opened = BpfLink.OpenById(link.Id);
                Assert.Equal((BpfLinkType.Cgroup, link.ProgramId), (opened.Type, opened.ProgramId));
                Assert.Equal(link, opened.GetInfo());
                id = link.Id;
            }

            DetachSettle.Until(() => !BpfLink.ListIds().Contains(id), "the link is still listed");
        }
        finally
        {
            Directory.Delete(child);
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, MinKernel = "5.9")]
    public void An_xdp_link_says_its_interface()
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.Xdp, "nbpf_xdp_link", returns: 2);
        using var attachment = program.AttachXdp(veth.Index, XdpAttachMode.Generic, XdpAttachMechanism.Link);

        var link = LinkOf<BpfLinkInfo>(program);
        Assert.Equal((BpfLinkType.Xdp, (int?)veth.Index, (BpfAttachType?)BpfAttachType.Xdp), (link.Type, link.InterfaceIndex, link.AttachType));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.6")]
    public void A_tcx_link_says_its_interface_and_direction()
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.SchedCls, "nbpf_tcx_link");
        using var attachment = program.AttachTc(veth.Name, TcAttachType.Egress, TcAttachMechanism.Tcx);

        var link = LinkOf<BpfLinkInfo>(program);
        Assert.Equal((BpfLinkType.Tcx, (int?)veth.Index, (BpfAttachType?)BpfAttachType.TcxEgress), (link.Type, link.InterfaceIndex, link.AttachType));
    }

    [KernelFeatureFact(ProgType = BpfProgType.RawTracepoint, MinKernel = "5.8")]
    public void A_raw_tracepoint_link_says_its_tracepoint()
    {
        using var program = Trivial(BpfProgType.RawTracepoint, "nbpf_raw_link");
        using var attachment = program.AttachRawTracepoint("sched_process_exec");

        var link = LinkOf<BpfRawTracepointLinkInfo>(program);
        Assert.Equal("sched_process_exec", link.TracepointName);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing, MinKernel = "5.10")]
    public void A_tracing_link_says_its_attach_type()
    {
        using var program = BpfProgram.LoadTracing(TracingAttachType.Fentry, "bpf_fentry_test1", [Asm.MovImm(Reg.R0, 0), Asm.Exit()], name: "nbpf_tr_link");
        using var attachment = program.AttachTracing();

        var link = LinkOf<BpfTracingLinkInfo>(program);
        Assert.Equal((BpfAttachType?)BpfAttachType.TraceFentry, link.AttachType);
        // The function's id in the kernel's BTF, which the link's description has from 5.13.
        if (Environment.OSVersion.Version >= new Version(5, 13))
            Assert.Equal((uint)KernelBtf.LoadVmlinux().Find("bpf_fentry_test1", Nbpf.Btf.BtfKind.Func)!.Id, link.TargetBtfId);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing, MinKernel = "5.9")]
    public void An_iterator_link_says_its_target()
    {
        using var program = BpfProgram.LoadTracing(TracingAttachType.Iterator, "task", [Asm.MovImm(Reg.R0, 0), Asm.Exit()], name: "nbpf_it_link");
        using var iterator = program.AttachIterator();

        var link = LinkOf<BpfIteratorLinkInfo>(program);
        Assert.Equal("task", link.TargetName);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.9")]
    public void A_network_namespace_link_says_its_namespace()
    {
        using var program = Trivial(BpfProgType.SkLookup, BpfAttachType.SkLookup, returns: 1);
        using var attachment = program.AttachSkLookup();

        var link = LinkOf<BpfNetnsLinkInfo>(program);
        Assert.Equal((BpfAttachType?)BpfAttachType.SkLookup, link.AttachType);
        // "net:[4026531840]"
        var own = new FileInfo("/proc/self/ns/net").LinkTarget!;
        Assert.Equal(own, $"net:[{link.NetnsInode}]");
    }

    [KernelFeatureFact(ProgType = BpfProgType.Netfilter, MinKernel = "6.4")]
    public void A_netfilter_link_says_its_hook_and_priority()
    {
        using var program = Trivial(BpfProgType.Netfilter, BpfAttachType.Netfilter, returns: 1);
        using var attachment = program.AttachNetfilter(NetfilterFamily.IPv6, NetfilterHook.PostRouting, priority: 17);

        var link = LinkOf<BpfNetfilterLinkInfo>(program);
        Assert.Equal((NetfilterFamily.IPv6, NetfilterHook.PostRouting, 17), (link.Family, link.Hook, link.Priority));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkMsg, MinKernel = "6.10")]
    public void A_sockmap_link_says_its_map()
    {
        using var obj = BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "net-attach.bpf.o")));
        var program = obj.Programs["first_message"];
        using var attachment = program.AttachSockMap(obj.Maps["sockets"].Handle, TargetAttachMechanism.Link);

        var link = LinkOf<BpfSockMapLinkInfo>(program);
        Assert.Equal(obj.Maps["sockets"].GetInfo().Id, link.MapId);
        Assert.Equal((BpfAttachType?)BpfAttachType.SkMsgVerdict, link.AttachType);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe, Tracefs = true, MinKernel = "6.6")]
    public void A_perf_event_link_says_its_probe()
    {
        using var program = Trivial(BpfProgType.Kprobe, "nbpf_kp_link");
        using var attachment = program.AttachKprobe(Getpgid, mechanism: PerfEventAttachMechanism.Link);

        var link = LinkOf<BpfPerfEventLinkInfo>(program);
        Assert.Equal((BpfLinkPerfEventKind.Kprobe, Getpgid, 0u), (link.Kind, link.Name, link.Offset));
    }

    [AttachFeatureFact(KprobeMulti = true)]
    public void A_kprobe_multi_link_says_its_functions()
    {
        if (Environment.OSVersion.Version < new Version(6, 6))
            return; // kprobe_multi links are older than their description

        using var program = new BpfProgram(
            BpfSyscall.LoadProgram(BpfProgType.Kprobe, [Asm.MovImm(Reg.R0, 0), Asm.Exit()], expectedAttachType: (uint)BpfAttachType.TraceKprobeMulti),
            BpfProgType.Kprobe) { LoadedForMulti = true };
        var getsid = Getpgid.Replace("getpgid", "getsid", StringComparison.Ordinal);
        using var attachment = program.AttachKprobeMulti([Getpgid, getsid], mechanism: MultiProbeMechanism.Link);

        var link = LinkOf<BpfKprobeMultiLinkInfo>(program);
        Assert.Equal(2u, link.Count);
        Assert.Equal(2, link.Addresses.Count);
        Assert.Equal(2, link.Cookies.Count);
    }

    [AttachFeatureFact(UprobeMulti = true, UsdtTarget = true)]
    public void A_uprobe_multi_link_says_its_binary_and_offsets()
    {
        if (Environment.OSVersion.Version < new Version(6, 8))
            return; // uprobe_multi links are older than their description

        using var program = new BpfProgram(
            BpfSyscall.LoadProgram(BpfProgType.Kprobe, [Asm.MovImm(Reg.R0, 0), Asm.Exit()], expectedAttachType: (uint)BpfAttachType.TraceUprobeMulti),
            BpfProgType.Kprobe) { LoadedForMulti = true };
        using var attachment = program.AttachUprobeMulti(Nbpf.Core.Tests.UsdtTarget.Path, ["nbpf_multi_one", "nbpf_multi_two"]);

        var link = LinkOf<BpfUprobeMultiLinkInfo>(program);
        Assert.Equal(Path.GetFullPath(Nbpf.Core.Tests.UsdtTarget.Path), link.Path);
        Assert.Equal(2, link.Offsets.Count);
        Assert.All(link.Offsets, offset => Assert.NotEqual(0ul, offset));
        Assert.Equal(2, link.Cookies.Count);
    }
}
