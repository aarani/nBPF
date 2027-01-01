using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Testing;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// <see cref="BpfAttachment.QueryState"/> for every kind of attachment: the kernel says it is there once attached, that it is not once something else
/// has taken it off, where something else can, and that it is not once disposed. In the collection that runs alone: these add routes and interfaces
/// and take the network namespace's one flow dissector.
/// </summary>
[Collection(TestCgroup.Collection)]
public class AttachmentStateTests
{
    private static BpfObject Load(string name) => BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o")));

    private static BpfProgram Program(BpfProgType type, int returns = 0) => BpfProgram.Load(type, [Asm.MovImm(Reg.R0, returns), Asm.Exit()]);

    private static BpfProgram Program(BpfProgType type, BpfAttachType expected, int returns) =>
        new(BpfSyscall.LoadProgram(type, [Asm.MovImm(Reg.R0, returns), Asm.Exit()], expectedAttachType: (uint)expected), type);

    private static uint Id(BpfProgram program) => program.GetInfo().Id;

    private static string Getpgid => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getpgid" : "__x64_sys_getpgid";

    private static string Getsid => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "__arm64_sys_getsid" : "__x64_sys_getsid";

    private static string Libc => File.ReadLines("/proc/self/maps")
        .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .Where(fields => fields.Length >= 6 && fields[5].EndsWith("/libc.so.6", StringComparison.Ordinal))
        .Select(fields => fields[5])
        .First();

    private static void Is(BpfAttachmentState expected, BpfAttachment attachment) => Assert.Equal(expected, attachment.QueryState());

    // Some kernels finish detaching a link a moment after it was asked for.
    private static void Becomes(BpfAttachmentState expected, BpfAttachment attachment) =>
        DetachSettle.Until(() => attachment.QueryState() == expected, $"the attachment is not {expected}");

    private static void AttachedUntilDisposed(BpfAttachment attachment)
    {
        Is(BpfAttachmentState.Attached, attachment);
        attachment.Dispose();
        Is(BpfAttachmentState.Detached, attachment);
    }

    /// <summary>What <c>bpftool link detach</c> does to the link that runs <paramref name="program"/>.</summary>
    private static void DetachFromOutside(BpfProgram program)
    {
        var id = Id(program);
        using var link = BpfLink.OpenById(Assert.Single(BpfLink.List(), l => l.ProgramId == id).Id);
        link.Detach();
    }

    // ---- network devices ----------------------------------------------------------------

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void An_XDP_netlink_attachment_follows_the_program_it_is_updated_to()
    {
        using var veth = TestVethPair.Create();
        using var first = Program(BpfProgType.Xdp, returns: 2);
        using var second = Program(BpfProgType.Xdp, returns: 2);
        using var attachment = first.AttachXdp(veth.Index, XdpAttachMode.Generic, XdpAttachMechanism.Netlink);
        Assert.Equal(Id(first), attachment.ProgramId);
        Is(BpfAttachmentState.Attached, attachment);

        attachment.Update(second);

        Assert.Equal(Id(second), attachment.ProgramId);
        AttachedUntilDisposed(attachment);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void A_tc_filter_is_looked_for_on_the_interface()
    {
        using var veth = TestVethPair.Create();
        using var first = Program(BpfProgType.SchedCls);
        using var second = Program(BpfProgType.SchedCls);
        using var ingress = first.AttachTc(veth.Index, TcAttachType.Ingress, TcAttachMechanism.Netlink);
        using var egress = first.AttachTc(veth.Index, TcAttachType.Egress, TcAttachMechanism.Netlink);
        Is(BpfAttachmentState.Attached, ingress);
        ingress.Update(second);
        Assert.Equal(Id(second), ingress.ProgramId);
        Is(BpfAttachmentState.Attached, ingress);
        AttachedUntilDisposed(egress);
        Is(BpfAttachmentState.Attached, ingress);

        veth.Dispose();

        Becomes(BpfAttachmentState.Detached, ingress);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.6")]
    public void A_TCX_link_detached_from_outside_is_detached()
    {
        using var veth = TestVethPair.Create();
        using var program = Program(BpfProgType.SchedCls);
        using var attachment = program.AttachTc(veth.Index, TcAttachType.Ingress, TcAttachMechanism.Tcx);
        Is(BpfAttachmentState.Attached, attachment);

        DetachFromOutside(program);

        Becomes(BpfAttachmentState.Detached, attachment);
    }

    [NetkitFact]
    public void A_netkit_attachment_goes_with_its_pair()
    {
        using var pair = TestNetkitPair.Create();
        using var program = Program(BpfProgType.SchedCls);
        using var primary = program.AttachNetkit(pair.Index, NetkitAttachType.Primary);
        using var peer = program.AttachNetkit(pair.Index, NetkitAttachType.Peer);
        Is(BpfAttachmentState.Attached, primary);
        Is(BpfAttachmentState.Attached, peer);

        pair.Dispose();

        Becomes(BpfAttachmentState.Detached, primary);
        Becomes(BpfAttachmentState.Detached, peer);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.LwtXmit)]
    [InlineData("10.219.77.1/32")]
    [InlineData("2001:db8:219:77::1/128")]
    public void A_route_that_is_removed_has_lost_its_program(string route)
    {
        var destination = IPNetwork.Parse(route);
        var ipv6 = destination.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6;
        using var veth = TestVethPair.Create();
        if (ipv6 && !Socket.OSSupportsIPv6)
            return;
        TestRoutes.AddAddress(veth.Index, IPAddress.Parse("10.219.3.1"), 24);
        if (ipv6)
        {
            TestRoutes.EnableIpv6(veth.Name);
            TestRoutes.AddAddress(veth.Index, IPAddress.Parse("2001:db8:219:3::1"), 64);
        }

        using var obj = Load("lwt");
        using var attachment = obj.Programs["route_out"].AttachLwtRoute(destination, veth.Name);
        Is(BpfAttachmentState.Attached, attachment);

        TestRoutes.Delete(destination, veth.Index);

        Is(BpfAttachmentState.Detached, attachment);
    }

    // ---- cgroups, sockets, sockmaps and namespaces --------------------------------------

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void A_cgroup_attachment_without_a_link_is_looked_for_on_the_hook()
    {
        using var cgroup = TestCgroup.Create();
        using var first = Program(BpfProgType.CgroupSkb, returns: 1);
        using var second = Program(BpfProgType.CgroupSkb, returns: 1);
        using var attachment = first.AttachCgroup(cgroup.Path, CgroupAttachType.InetEgress, CgroupAttachMechanism.ProgAttach);
        Is(BpfAttachmentState.Attached, attachment);
        attachment.Update(second);
        Assert.Equal(Id(second), attachment.ProgramId);
        Is(BpfAttachmentState.Attached, attachment);

        using (var directory = CgroupAttachment.OpenCgroup(cgroup.Path))
            Assert.Equal(0, BpfSyscall.TryProgDetach(directory.Fd, second.Handle, (BpfAttachType)(uint)CgroupAttachType.InetEgress));

        Is(BpfAttachmentState.Detached, attachment);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SocketFilter)]
    public void A_sockets_program_cannot_be_asked_about()
    {
        using var program = Program(BpfProgType.SocketFilter);
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        using var attachment = program.AttachSocket(socket);
        Is(BpfAttachmentState.Unknown, attachment);

        attachment.Dispose();

        Is(BpfAttachmentState.Detached, attachment);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkMsg, MinKernel = "5.8")]
    public void A_sockmap_program_is_looked_for_where_the_kernel_can_say()
    {
        using var obj = Load("net-attach");
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        var program = obj.Programs["first_message"];
        using var attachment = program.AttachSockMap(sockets.Handle, TargetAttachMechanism.ProgAttach);
        // A sockmap can be asked what it has from 5.18.
        var asked = Environment.OSVersion.Version >= new Version(5, 18);
        Is(asked ? BpfAttachmentState.Attached : BpfAttachmentState.Unknown, attachment);

        Assert.Equal(0, BpfSyscall.TryProgDetach(sockets.Handle.Fd, program.Handle, BpfAttachType.SkMsgVerdict));

        Is(asked ? BpfAttachmentState.Detached : BpfAttachmentState.Unknown, attachment);
        attachment.Dispose();
        Is(BpfAttachmentState.Detached, attachment);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkMsg, MinKernel = "6.10")]
    public void A_sockmap_link_is_asked_what_it_holds()
    {
        using var obj = Load("net-attach");
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();

        AttachedUntilDisposed(obj.Programs["first_message"].AttachSockMap(sockets.Handle, TargetAttachMechanism.Link));
    }

    [KernelFeatureFact(ProgType = BpfProgType.FlowDissector)]
    public void A_flow_dissector_is_looked_for_in_the_network_namespace()
    {
        using var obj = Load("net-attach");
        var program = obj.Programs["dissect"];
        using (var attachment = program.AttachFlowDissector(mechanism: TargetAttachMechanism.ProgAttach))
        {
            Is(BpfAttachmentState.Attached, attachment);
            Assert.Equal(0, BpfSyscall.TryProgDetach(0, program.Handle, BpfAttachType.FlowDissector));
            Is(BpfAttachmentState.Detached, attachment);
        }

        // A link from 5.8, BPF_PROG_ATTACH before.
        AttachedUntilDisposed(program.AttachFlowDissector());
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.9")]
    public void A_sk_lookup_link_is_asked_what_it_holds()
    {
        using var program = Program(BpfProgType.SkLookup, BpfAttachType.SkLookup, returns: 1);

        AttachedUntilDisposed(program.AttachSkLookup());
    }

    [KernelFeatureFact(ProgType = BpfProgType.Netfilter, MinKernel = "6.4")]
    public void A_netfilter_link_is_asked_what_it_holds()
    {
        using var program = Program(BpfProgType.Netfilter, BpfAttachType.Netfilter, returns: 1);

        AttachedUntilDisposed(program.AttachNetfilter(NetfilterFamily.IPv6, NetfilterHook.PostRouting, priority: 31));
    }

    // ---- probes and tracing -------------------------------------------------------------

    [KernelFeatureTheory(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void A_tracepoint_attachment(PerfEventAttachMechanism mechanism)
    {
        using var program = Program(BpfProgType.Tracepoint);

        AttachedUntilDisposed(program.AttachTracepoint("syscalls", "sys_enter_getpgid", mechanism));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Kprobe)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void A_kprobe_and_a_uprobe_attachment(PerfEventAttachMechanism mechanism)
    {
        using var program = Program(BpfProgType.Kprobe);

        AttachedUntilDisposed(program.AttachKprobe(Getpgid, mechanism: mechanism));
        AttachedUntilDisposed(program.AttachUprobe(Libc, "getpgid", mechanism: mechanism));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.PerfEvent)]
    [InlineData(PerfEventAttachMechanism.Auto)]
    [InlineData(PerfEventAttachMechanism.Ioctl)]
    public void A_perf_event_programs_attachment(PerfEventAttachMechanism mechanism)
    {
        using var program = Program(BpfProgType.PerfEvent);

        AttachedUntilDisposed(program.AttachPerfEvent(PerfEventOptions.CpuClock(10), mechanism));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Kprobe)]
    public void A_probe_for_each_function_is_there_when_every_one_is()
    {
        using var program = Program(BpfProgType.Kprobe);

        AttachedUntilDisposed(program.AttachKprobeMulti([Getpgid, Getsid], mechanism: MultiProbeMechanism.PerProbe));
    }

    // One kprobe_multi or uprobe_multi link where the kernel has them, a probe for each function where not.
    [AttachFeatureFact(UsdtTarget = true)]
    public void Multi_probe_and_USDT_attachments()
    {
        _ = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args"); // loads the library
        using var multi = Load("multi-probe");
        using var usdt = Load("usdt");

        AttachedUntilDisposed(multi.Programs["kernel_entry"].AttachKprobeMulti([Getpgid, Getsid]));
        AttachedUntilDisposed(multi.Programs["user_entry"].AttachUprobeMulti(UsdtTarget.Path, "nbpf_multi_*"));
        AttachedUntilDisposed(usdt.Programs["read_args"].AttachUsdt(UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId));
    }

    // Before 5.8 the kernel describes no link: a tracing attachment, which nothing outside can detach, is then there while it is held.
    [KernelFeatureFact(ProgType = BpfProgType.RawTracepoint)]
    public void A_raw_tracepoint_attachment()
    {
        using var program = Program(BpfProgType.RawTracepoint);

        AttachedUntilDisposed(program.AttachRawTracepoint("sys_enter"));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracing)]
    public void A_tracing_attachment()
    {
        using var obj = Load("fentry-count");

        AttachedUntilDisposed(obj.Programs.Values.First(p => p.TracingTarget?.AttachType == TracingAttachType.Fentry).AttachTracing());
    }

    // An iterator link and a system-wide LSM link have no detach of their own: only closing them takes them off.
    [KernelFeatureFact(ProgType = BpfProgType.Tracing, MinKernel = "5.8")]
    public void An_iterator_link_is_asked_what_it_holds()
    {
        using var program = BpfProgram.LoadTracing(TracingAttachType.Iterator, "task", [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);

        AttachedUntilDisposed(program.AttachIterator());
    }

    [BpfLsmFact]
    public void An_LSM_link_is_asked_what_it_holds()
    {
        using var program = BpfProgram.LoadTracing(TracingAttachType.Lsm, "file_open", [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);

        AttachedUntilDisposed(program.AttachTracing());
    }

    [BpfLsmFact(MinKernel = "6.0", Cgroup2 = true)]
    public void A_cgroups_LSM_attachment()
    {
        using var cgroup = TestCgroup.Create();
        using var program = BpfProgram.LoadTracing(TracingAttachType.LsmCgroup, "socket_bind", [Asm.MovImm(Reg.R0, 1), Asm.Exit()]);

        using (var link = program.AttachCgroup(cgroup.Path, CgroupAttachType.LsmCgroup))
        {
            Is(BpfAttachmentState.Attached, link);
            DetachFromOutside(program);
            Becomes(BpfAttachmentState.Detached, link);
        }

        using var attachment = program.AttachCgroup(cgroup.Path, CgroupAttachType.LsmCgroup, CgroupAttachMechanism.ProgAttach);
        Is(BpfAttachmentState.Attached, attachment);
        using (var directory = CgroupAttachment.OpenCgroup(cgroup.Path))
            Assert.Equal(0, BpfSyscall.TryProgDetach(directory.Fd, program.Handle, (BpfAttachType)(uint)CgroupAttachType.LsmCgroup));
        Is(BpfAttachmentState.Detached, attachment);
    }

    // ---- infrared -----------------------------------------------------------------------

    [LircFact]
    public void A_lirc_program_is_looked_for_on_its_device()
    {
        using var program = Program(BpfProgType.LircMode2);
        using var attachment = program.AttachLirc(LircFactAttribute.Device);
        Is(BpfAttachmentState.Attached, attachment);

        using (var device = File.OpenHandle(LircFactAttribute.Device, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            Assert.Equal(0, BpfSyscall.TryProgDetach((int)device.DangerousGetHandle(), program.Handle, BpfAttachType.LircMode2));

        Is(BpfAttachmentState.Detached, attachment);
        attachment.Dispose();
        Is(BpfAttachmentState.Detached, attachment);
    }

    // ---- struct_ops ---------------------------------------------------------------------

    [StructOpsCallsFact]
    public unsafe void A_struct_ops_map_says_whether_its_registration_is_in_place()
    {
        using var obj = Load("struct-ops");
        using var attachment = obj.StructOps["by_map"].Attach(StructOpsAttachMechanism.Map);
        Is(BpfAttachmentState.Attached, attachment);

        var key = 0;
        Assert.Equal(0, BpfSyscall.TryDeleteElem(attachment.Map, &key));

        Is(BpfAttachmentState.Detached, attachment);
        attachment.Dispose(); // what is gone already is no error
        Is(BpfAttachmentState.Detached, attachment);
    }

    [StructOpsCallsFact]
    public void A_struct_ops_link_is_asked_what_it_holds()
    {
        if (Environment.OSVersion.Version < new Version(6, 4))
            return; // a struct_ops link is from 6.4
        using var obj = Load("struct-ops");

        AttachedUntilDisposed(obj.StructOps["by_link"].Attach());
    }
}

/// <summary>A test that attaches an LSM program, which takes a kernel with the bpf LSM among its active ones.</summary>
internal sealed class BpfLsmFactAttribute : FactAttribute
{
    public string? MinKernel { get; set; }
    public bool Cgroup2 { get; set; }

    public override string? Skip
    {
        get => base.Skip
            ?? KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.Lsm, cgroup2: Cgroup2)
            ?? (MinKernel is { } oldest ? Requirements.KernelVersion(oldest) : null)
            ?? (File.Exists(KernelBtf.VmlinuxPath) ? null : "The kernel has no BTF.")
            ?? (TracingAttachment.IsBpfLsmActive() == true ? null : "The bpf LSM is not among the active ones.");
        set => base.Skip = value;
    }
}

/// <summary>A test on a lirc device: the loopback one of a kernel built with it, as CI's test kernels are.</summary>
internal sealed class LircFactAttribute : FactAttribute
{
    public const string Device = "/dev/lirc0";

    public override string? Skip
    {
        get => base.Skip
            ?? KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.LircMode2)
            ?? (File.Exists(Device) ? null : $"There is no {Device}.");
        set => base.Skip = value;
    }
}
