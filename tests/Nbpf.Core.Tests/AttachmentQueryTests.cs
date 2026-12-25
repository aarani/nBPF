using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Asking the kernel what is attached: <see cref="InterfaceAttachments"/> and <see cref="BpfQuery"/>. Each test attaches something, finds it, takes it
/// off and finds it gone; some put it there in a way nBPF does not attach, which the question must see all the same. Interfaces are veth pairs of
/// their own. In the collection that runs alone: some move the process between cgroups and take the network namespace's one flow dissector.
/// </summary>
[Collection(TestCgroup.Collection)]
public class AttachmentQueryTests
{
    private const uint BPF_F_ALLOW_MULTI = 2;

    private static BpfProgram Trivial(BpfProgType type, int returns = 0) =>
        BpfProgram.Load(type, [Asm.MovImm(Reg.R0, returns), Asm.Exit()]);

    private static uint Id(BpfProgram program) => program.GetInfo().Id;

    private static void Netlink(byte[] request, uint sequence, string what)
    {
        var ack = RtNetlink.Request(request, sequence, what).Ack;
        Assert.True(ack.Errno == 0, $"{what}: errno {ack.Errno} {ack.Message}");
    }

    private static bool HasTcx => Environment.OSVersion.Version >= new Version(6, 6);

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void An_interface_with_nothing_on_it_says_so()
    {
        using var veth = TestVethPair.Create();

        var attached = InterfaceAttachments.Query(veth.Name);

        Assert.Equal((veth.Index, veth.Name), (attached.InterfaceIndex, attached.InterfaceName));
        Assert.False(attached.Any);
        Assert.Empty(attached.Xdp);
        Assert.Null(attached.Netkit);
        foreach (var hook in new[] { attached.Ingress, attached.Egress })
        {
            Assert.Empty(hook.Filters);
            Assert.Equal(HasTcx, hook.Tcx is not null);
            if (hook.Tcx is { } tcx)
                Assert.Empty(tcx.Programs);
        }

        Assert.Throws<ArgumentException>(() => InterfaceAttachments.Query(int.MaxValue));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void A_netlink_filter_is_listed_on_its_hook_until_it_is_deleted()
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.SchedCls);

        using (program.AttachTc(veth.Name, TcAttachType.Egress, TcAttachMechanism.Netlink))
        {
            var attached = InterfaceAttachments.Query(veth.Index);
            Assert.True(attached.Any);
            Assert.Empty(attached.Ingress.Filters);
            var filter = Assert.Single(attached.Egress.Filters);
            Assert.Equal((Id(program), "nbpf", true, (ushort)3, 0u), (filter.ProgramId!.Value, filter.Name, filter.DirectAction, filter.Protocol, filter.Chain));
            Assert.NotEqual(0, filter.Priority);
            Assert.NotEqual(0u, filter.Handle);
        }

        Assert.Empty(InterfaceAttachments.Query(veth.Index).Egress.Filters);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void Filters_nbpf_did_not_add_are_listed_classic_ones_without_a_program()
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.SchedCls);
        uint sequence = RtNetlink.NextSequence();
        Netlink(TcNetlink.EncodeAddClsact(sequence, veth.Index), sequence, "RTM_NEWQDISC");
        AddFilter(veth.Index, priority: 7, options => options.AddUInt32(NetUapi.TCA_BPF_FD, (uint)program.Handle.Fd), "foreign");
        AddFilter(veth.Index, priority: 9, options =>
        {
            // One classic instruction: BPF_RET | BPF_K, 0.
            var count = new byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(count, 1);
            options.AddAttribute(NetUapi.TCA_BPF_OPS_LEN, count);
            var instruction = new byte[8];
            BinaryPrimitives.WriteUInt16LittleEndian(instruction, 0x06);
            options.AddAttribute(NetUapi.TCA_BPF_OPS, instruction);
        }, name: null);

        var filters = InterfaceAttachments.Query(veth.Index).Ingress.Filters;

        Assert.Equal(2, filters.Count);
        var foreign = Assert.Single(filters, f => f.Priority == 7);
        Assert.Equal((Id(program), "foreign", true), (foreign.ProgramId!.Value, foreign.Name, foreign.DirectAction));
        var classic = Assert.Single(filters, f => f.Priority == 9);
        Assert.Null(classic.ProgramId);
    }

    /// <summary>`tc filter add dev X ingress prio N bpf …`, with what <paramref name="program"/> adds to the options.</summary>
    private static void AddFilter(int ifindex, uint priority, Action<NetlinkMessageBuilder> program, string? name)
    {
        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(
            NetUapi.RTM_NEWTFILTER, (ushort)(NetUapi.NLM_F_REQUEST | NetUapi.NLM_F_ACK | NetUapi.NLM_F_CREATE | NetUapi.NLM_F_EXCL), sequence);
        var header = message.Reserve(TcNetlink.TcMsgLength);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], ifindex);
        BinaryPrimitives.WriteUInt32LittleEndian(header[12..], TcNetlink.IngressParent);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], (priority << 16) | TcNetlink.AllProtocols);
        message.AddString(NetUapi.TCA_KIND, "bpf");
        int options = message.BeginNested(NetUapi.TCA_OPTIONS);
        program(message);
        if (name is not null)
        {
            message.AddString(NetUapi.TCA_BPF_NAME, name);
            message.AddUInt32(NetUapi.TCA_BPF_FLAGS, NetUapi.TCA_BPF_FLAG_ACT_DIRECT);
        }

        message.EndNested(options);
        Netlink(message.Build(), sequence, "RTM_NEWTFILTER");
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.6")]
    public void A_tcx_link_is_listed_with_its_link_and_a_revision_that_counts_changes()
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.SchedCls);
        using var another = Trivial(BpfProgType.SchedCls);
        var before = BpfQuery.Tcx(veth.Index, TcAttachType.Ingress);
        Assert.Empty(before.Programs);

        using (program.AttachTc(veth.Name, TcAttachType.Ingress, TcAttachMechanism.Tcx))
        {
            var attached = InterfaceAttachments.Query(veth.Index);
            var listed = Assert.Single(attached.Ingress.Tcx!.Programs);
            Assert.Equal(Id(program), listed.ProgramId);
            Assert.Equal(listed.LinkId, Assert.Single(BpfLink.List(), l => l.ProgramId == listed.ProgramId).Id);
            Assert.Empty(attached.Egress.Tcx!.Programs);
            Assert.Empty(attached.Ingress.Filters);
            var one = attached.Ingress.Tcx.Revision;
            Assert.True(one > before.Revision);

            using (another.AttachTc(veth.Name, TcAttachType.Ingress, TcAttachMechanism.Tcx))
            {
                var two = BpfQuery.Tcx(veth.Index, TcAttachType.Ingress);
                Assert.Equal([Id(program), Id(another)], two.Programs.Select(p => p.ProgramId));
                Assert.True(two.Revision > one);
                one = two.Revision;
            }

            DetachSettle.Until(() => BpfQuery.Tcx(veth.Index, TcAttachType.Ingress).Programs.Count == 1, "the second program is still listed");
            Assert.True(BpfQuery.Tcx(veth.Index, TcAttachType.Ingress).Revision > one);
        }

        DetachSettle.Until(() => BpfQuery.Tcx(veth.Index, TcAttachType.Ingress).Programs.Count == 0, "the program is still listed");
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.6")]
    public void A_program_attached_to_tcx_without_a_link_is_listed_without_one()
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.SchedCls);
        // BPF_PROG_ATTACH, which nBPF does not attach tc with: the program stays on the interface, with no link.
        Assert.Equal(0, BpfSyscall.TryProgAttach(veth.Index, program.Handle, BpfAttachType.TcxEgress, flags: 0));
        try
        {
            var listed = Assert.Single(InterfaceAttachments.Query(veth.Index).Egress.Tcx!.Programs);
            Assert.Equal((Id(program), 0u), (listed.ProgramId, listed.LinkId));
        }
        finally
        {
            Assert.Equal(0, BpfSyscall.TryProgDetach(veth.Index, program.Handle, BpfAttachType.TcxEgress));
        }

        Assert.Empty(InterfaceAttachments.Query(veth.Index).Egress.Tcx!.Programs);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMode.Generic)]
    [InlineData(XdpAttachMode.Native)]
    public void An_xdp_program_is_listed_under_its_mode(XdpAttachMode mode)
    {
        using var veth = TestVethPair.Create();
        using var program = Trivial(BpfProgType.Xdp, returns: 2);

        using (program.AttachXdp(veth.Index, mode))
        {
            var listed = Assert.Single(InterfaceAttachments.Query(veth.Index).Xdp);
            Assert.Equal((mode, Id(program)), (listed.Mode, listed.ProgramId));
        }

        DetachSettle.Until(() => InterfaceAttachments.Query(veth.Index).Xdp.Count == 0, "the program is still listed");
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void A_cgroup_hook_lists_its_programs_and_those_that_run_for_a_child()
    {
        using var parent = TestCgroup.Create();
        var child = Path.Combine(parent.Path, "child");
        Directory.CreateDirectory(child);
        try
        {
            using var program = Trivial(BpfProgType.CgroupSkb, returns: 1);
            using (program.AttachCgroup(parent.Path, CgroupAttachType.InetEgress, CgroupAttachMechanism.ProgAttach))
            {
                var attached = BpfQuery.Cgroup(parent.Path, CgroupAttachType.InetEgress);
                Assert.Equal(BpfAttachType.CgroupInetEgress, attached.AttachType);
                Assert.Equal(Id(program), Assert.Single(attached.Programs).ProgramId);
                Assert.Equal(BPF_F_ALLOW_MULTI, attached.AttachFlags);

                Assert.Empty(BpfQuery.Cgroup(child, CgroupAttachType.InetEgress).Programs);
                Assert.Contains(BpfQuery.Cgroup(child, CgroupAttachType.InetEgress, effective: true).Programs, p => p.ProgramId == Id(program));
                Assert.Empty(BpfQuery.Cgroup(parent.Path, CgroupAttachType.InetIngress).Programs);
            }

            Assert.Empty(BpfQuery.Cgroup(parent.Path, CgroupAttachType.InetEgress).Programs);
        }
        finally
        {
            Directory.Delete(child);
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void Every_cgroup_hook_the_kernel_has_can_be_asked_about()
    {
        using var cgroup = TestCgroup.Create();

        foreach (var hook in Enum.GetValues<CgroupAttachType>())
        {
            // LSM hooks of a cgroup are asked about only where the kernel has LSM programs at all.
            if (hook == CgroupAttachType.LsmCgroup && !KernelFeatures.Running.HasProgramType(BpfProgType.Lsm))
                continue;
            if (CgroupAttachment.HookSince(hook) is { } since && Environment.OSVersion.Version < Version.Parse(since))
            {
                var missing = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfQuery.Cgroup(cgroup.Path, hook));
                Assert.Equal(since, missing.MinimumKernel);
                continue;
            }

            Assert.Empty(BpfQuery.Cgroup(cgroup.Path, hook).Programs);
            // What runs for the cgroup includes what is attached to those above it, as systemd does, so it need not be empty.
            Assert.Equal(0u, BpfQuery.Cgroup(cgroup.Path, hook, effective: true).AttachFlags);
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.Lsm, Cgroup2 = true, MinKernel = "6.0")]
    public void A_cgroups_lsm_programs_are_listed_with_their_flags()
    {
        if (TracingAttachment.IsBpfLsmActive() != true || !File.Exists(KernelBtf.VmlinuxPath))
            return; // LSM programs attach only where the bpf LSM is active

        using var cgroup = TestCgroup.Create();
        using var program = BpfProgram.LoadTracing(TracingAttachType.LsmCgroup, "socket_bind", [Asm.MovImm(Reg.R0, 1), Asm.Exit()]);
        using (program.AttachCgroup(cgroup.Path, CgroupAttachType.LsmCgroup, CgroupAttachMechanism.ProgAttach))
        {
            var listed = Assert.Single(BpfQuery.Cgroup(cgroup.Path, CgroupAttachType.LsmCgroup).Programs);
            Assert.Equal((Id(program), BPF_F_ALLOW_MULTI), (listed.ProgramId, listed.AttachFlags));
        }

        Assert.Empty(BpfQuery.Cgroup(cgroup.Path, CgroupAttachType.LsmCgroup).Programs);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.9")]
    public void A_network_namespaces_sk_lookup_programs_are_listed()
    {
        using var program = new BpfProgram(
            BpfSyscall.LoadProgram(BpfProgType.SkLookup, [Asm.MovImm(Reg.R0, 1), Asm.Exit()], expectedAttachType: (uint)BpfAttachType.SkLookup),
            BpfProgType.SkLookup);
        var id = Id(program);

        using (program.AttachSkLookup())
            Assert.Contains(BpfQuery.SkLookup().Programs, p => p.ProgramId == id);

        DetachSettle.Until(() => !BpfQuery.SkLookup().Programs.Any(p => p.ProgramId == id), "the program is still listed");
    }

    [KernelFeatureFact(ProgType = BpfProgType.FlowDissector)]
    public void A_network_namespaces_flow_dissector_is_listed()
    {
        using var obj = BpfObject.Load(NetAttach());
        var program = obj.Programs["dissect"];

        using (program.AttachFlowDissector())
            Assert.Equal(Id(program), Assert.Single(BpfQuery.FlowDissector().Programs).ProgramId);

        DetachSettle.Until(() => BpfQuery.FlowDissector().Programs.Count == 0, "the program is still listed");
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkMsg, MinKernel = "5.18")]
    public void A_sockmaps_programs_are_listed_part_by_part()
    {
        using var obj = BpfObject.Load(NetAttach());
        var sockets = obj.Maps["sockets"].Handle;

        using (obj.Programs["first_message"].AttachSockMap(sockets, TargetAttachMechanism.ProgAttach))
        using (obj.Programs["pass_message"].AttachSockMap(sockets, SockMapAttachType.StreamVerdict, TargetAttachMechanism.ProgAttach))
        {
            Assert.Equal(Id(obj.Programs["first_message"]), Assert.Single(BpfQuery.SkMsg(sockets).Programs).ProgramId);
            Assert.Equal(Id(obj.Programs["pass_message"]), Assert.Single(BpfQuery.SkSkb(sockets, SockMapAttachType.StreamVerdict).Programs).ProgramId);
            Assert.Empty(BpfQuery.SkSkb(sockets, SockMapAttachType.StreamParser).Programs);
        }

        Assert.Empty(BpfQuery.SkMsg(sockets).Programs);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.7")]
    public void A_netkit_question_about_another_device_is_refused()
    {
        using var veth = TestVethPair.Create();

        var refused = Assert.ThrowsAny<BpfException>(() => BpfQuery.Netkit(veth.Index, NetkitAttachType.Primary));
        // A kernel built without CONFIG_NETKIT says so instead.
        Assert.True(refused is BpfFeatureUnsupportedException || refused.Message.Contains("is not a netkit device"), refused.Message);
    }

    [LinuxFact]
    public void Lirc_is_asked_about_its_device()
    {
        // No CI machine has an infrared receiver: a device that is not one is what can be asked, and is refused.
        Assert.ThrowsAny<BpfException>(() => BpfQuery.Lirc("/dev/null"));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void The_bpf_link_and_tcx_probes_agree_with_the_release()
    {
        var version = Environment.OSVersion.Version;
        Assert.Equal(version >= new Version(5, 7), KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.BpfLink));
        Assert.Equal(version >= new Version(6, 6), KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.Tcx));
    }

    private static byte[] NetAttach() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "net-attach.bpf.o"));
}
