using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Nbpf.Testing;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// <c>Nbpf.Testing</c>'s test runs against the running kernel: the XDP, tc, cgroup and lightweight tunnel fixtures of the other tests, and
/// test-run.bpf.c, whose programs change what they are given. Nothing is attached, except for the programs the kernel's own test functions run.
/// </summary>
public class TestRunTests
{
    private const string PeerAddress = "10.0.0.2", NatAddress = "10.0.0.99";

    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static BpfObject Load(string name) => BpfObject.Load(Fixture(name + ".bpf.o"));

    private static ulong Count(BpfObject obj, string map, uint slot) => obj.Maps[map].AsTyped<uint, ulong>()[slot];

    private static PacketBuilder Udp(ushort port, string destination = PeerAddress) =>
        new PacketBuilder().Ethernet().IPv4("10.0.0.1", destination).Udp(40000, port).Payload("test");

    private static PacketBuilder Udp6(ushort port) => new PacketBuilder().Ethernet().IPv6("fd00::1", "fd00::2").Udp(40000, port).Payload("test");

    private static bool Since(string version) => Requirements.KernelVersion(version) is null;

    // ---- XDP ----

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Xdp_gives_the_verdict_and_the_packet_that_comes_out()
    {
        using var obj = Load("xdp-drop");
        var program = new XdpProgram(obj.Programs["xdp_bad_udp"]);

        var frame = Udp(XdpTestRunTests.BlockedPort).Build();
        var dropped = program.Run(frame);
        Assert.Equal(XdpAction.Drop, dropped.Action);
        Assert.Equal(frame, dropped.Data);
        Assert.Empty(dropped.Metadata);
        Assert.Equal(XdpTestRunTests.BlockedPort, dropped.Packet.Udp!.DestinationPort);
        Assert.True(dropped.Packet.ChecksumsValid);

        Assert.Equal(XdpAction.Pass, program.Run(Udp(XdpTestRunTests.OtherPort).Build()).Action);
        Assert.Equal(XdpAction.Drop, program.Run(new PacketBuilder().Ethernet().Vlan(5).IPv4("10.0.0.1", PeerAddress)
            .Udp(1, XdpTestRunTests.BlockedPort).Build()).Action);
        Assert.Equal(XdpAction.Pass, program.Run(Udp6(XdpTestRunTests.BlockedPort).Build()).Action);
        Assert.Equal(2ul, Count(obj, "output_map", 0));

        Assert.Equal(XdpAction.Drop, program.Run(frame, new XdpRunOptions { Repeat = 5 }).Action);
        Assert.Equal(7ul, Count(obj, "output_map", 0));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Xdp_hands_back_the_rewritten_packet_and_its_metadata()
    {
        using var obj = Load("test-run");
        var program = new XdpProgram(obj.Programs["reflect"]);
        var frame = new PacketBuilder().Ethernet("02:00:00:00:00:0a", "02:00:00:00:00:0b").IPv4("10.0.0.1", PeerAddress, ip => ip.Ttl = 9)
            .Udp(1, 2).Payload("x").Build();

        var result = program.Run(frame);

        Assert.Equal(XdpAction.Tx, result.Action);
        Assert.Equal(PhysicalAddress.Parse("02-00-00-00-00-0B"), result.Packet.Ethernet!.Source);
        Assert.Equal(PhysicalAddress.Parse("02-00-00-00-00-0A"), result.Packet.Ethernet.Destination);
        Assert.Equal(8, result.Packet.IPv4!.Ttl);
        Assert.True(result.Packet.ChecksumsValid);
        Assert.Equal(frame.Length, result.Data.Length);
        // The metadata the program adds: nothing was there before, and the packet came in on loopback (ifindex 1). Before 5.15 it is not handed back.
        Assert.Equal(Since("5.15") ? Meta(0, 1) : [], result.Metadata);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, MinKernel = "5.15")]
    public void Xdp_takes_metadata_and_the_interface_the_packet_comes_in_on()
    {
        using var pair = TestVethPair.Create();
        using var obj = Load("test-run");
        var program = new XdpProgram(obj.Programs["reflect"]);

        var result = program.Run(Udp(2).Build(), new XdpRunOptions { Metadata = new byte[] { 7, 0, 0, 0 }, IngressIfindex = (uint)pair.Index });

        Assert.Equal(XdpAction.Tx, result.Action);
        Assert.Equal(Meta(7, (uint)pair.Index), result.Metadata);
        Assert.Equal(2, result.Packet.Udp!.DestinationPort);
    }

    private static byte[] Meta(uint received, uint ingressIfindex)
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, received);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), ingressIfindex);
        return bytes;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, MinKernel = "5.18")]
    public void Xdp_live_frames_runs_the_program_on_each_frame_and_hands_nothing_back()
    {
        using var obj = Load("xdp-drop");
        var program = new XdpProgram(obj.Programs["xdp_bad_udp"]);

        var result = program.Run(Udp(XdpTestRunTests.BlockedPort).Build(), new XdpRunOptions { LiveFrames = true, Repeat = 100 });

        Assert.Empty(result.Data);
        Assert.Equal(100ul, Count(obj, "output_map", 0));
    }

    [AttachFeatureFact(XdpFrags = true)]
    public void Xdp_takes_a_packet_of_several_buffers_and_hands_it_all_back()
    {
        using var obj = Load("xdp-frags");
        var frame = Udp(1).Payload(new byte[9000]).Build();

        var result = new XdpProgram(obj.Programs["buffer_length"]).Run(frame);

        Assert.Equal((uint)frame.Length, result.ReturnValue);
        Assert.Equal(frame, result.Data);
    }

    // ---- tc ----

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void Tc_gives_the_verdict_and_counts_what_it_drops()
    {
        using var obj = Load("tc-drop");
        var egress = new TcProgram(obj.Programs["drop_egress"]);
        var ingress = new TcProgram(obj.Programs["drop_ingress"]);
        const ushort Blocked = 13134; // PORT_TO_BLOCK in tc-drop.bpf.c

        var dropped = egress.Run(Udp(Blocked).Build());
        Assert.Equal(TcAction.Shot, dropped.Action);
        Assert.Equal(Blocked, dropped.Packet.Udp!.DestinationPort);
        Assert.Equal(TcAction.Ok, egress.Run(Udp(Blocked + 1).Build()).Action);
        Assert.Equal(TcAction.Shot, ingress.Run(Udp(Blocked).Build(), new SkbRunOptions { Repeat = 3 }).Action);
        Assert.Equal(1ul, Count(obj, "hits", 0));
        Assert.Equal(3ul, Count(obj, "hits", 1));
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void Tc_rewrites_are_read_back_with_their_checksums()
    {
        using var obj = Load("test-run");
        var program = new TcProgram(obj.Programs["redirect_address"]);

        var result = program.Run(Udp(53).Build(), new SkbRunOptions { Context = new SkbContext { Priority = 3 } });

        Assert.Equal(TcAction.Ok, result.Action);
        Assert.Equal(IPAddress.Parse(NatAddress), result.Packet.IPv4!.Destination);
        Assert.Equal("test"u8.ToArray(), result.Packet.Payload.ToArray());
        Assert.True(result.Packet.IPv4.ChecksumValid);
        Assert.True(result.Packet.Udp!.ChecksumValid);
        Assert.Equal(3u, result.Context.Cb[0]);
        Assert.Equal((uint)result.Data.Length, result.Context.Cb[1]);

        // A packet that is not rewritten comes out as it went in. TC_ACT_UNSPEC is -1.
        var other = Udp(53, "10.0.0.3").Build();
        Assert.Equal(other, program.Run(other).Data);
        Assert.Equal(TcAction.Unspec, program.Run(other, new SkbRunOptions { Context = new SkbContext { Priority = 7 } }).Action);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Tc_takes_a_context_and_hands_it_back()
    {
        using var obj = Load("test-run");
        var program = new TcProgram(obj.Programs["redirect_address"]);

        var result = program.Run(Udp(53).Build(), new SkbRunOptions { Context = new SkbContext { Mark = 41, Priority = 3 } });
        Assert.Equal((42u, 3u), (result.Context.Mark, result.Context.Priority));

        Assert.Equal(TcAction.Shot, program.Run(Udp(53).Build(), new SkbRunOptions { Context = new SkbContext { Mark = 0xdead } }).Action);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.19")]
    public void Tc_reads_the_linear_part_directly_and_the_fragments_through_helpers()
    {
        using var obj = Load("test-run");
        var lengths = new TcProgram(obj.Programs["linear_length"]);
        var frame = Udp(53).Build();
        const int Headers = 14 + 20; // Ethernet and IPv4: the UDP header and the payload go in a fragment

        var whole = lengths.Run(frame);
        Assert.Equal(((uint)frame.Length, (uint)frame.Length), (whole.Context.Cb[0], whole.Context.Cb[1]));

        var split = lengths.Run(frame, new SkbRunOptions { LinearLength = Headers });
        Assert.Equal(((uint)Headers, (uint)frame.Length), (split.Context.Cb[0], split.Context.Cb[1]));
        Assert.Equal(frame, split.Data);

        // The helpers reach what the program cannot read directly: the UDP checksum they fix is in the fragment. The IP header stays in the linear part,
        // which newer kernels refuse a run without.
        var rewritten = new TcProgram(obj.Programs["redirect_address"]).Run(frame, new SkbRunOptions { LinearLength = Headers });
        Assert.Equal(IPAddress.Parse(NatAddress), rewritten.Packet.IPv4!.Destination);
        Assert.True(rewritten.Packet.ChecksumsValid);
        Assert.Equal("test"u8.ToArray(), rewritten.Packet.Payload.ToArray());
    }

    [KernelFeatureFact(ProgType = BpfProgType.SchedCls)]
    public void The_linear_part_is_an_Ethernet_header_at_least_and_the_frame_at_most()
    {
        using var obj = Load("test-run");
        var program = new TcProgram(obj.Programs["linear_length"]);
        var frame = Udp(53).Build();

        Assert.Throws<ArgumentOutOfRangeException>(() => program.Run(frame, new SkbRunOptions { LinearLength = 13 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => program.Run(frame, new SkbRunOptions { LinearLength = frame.Length + 1 }));
        // All of the frame is what every kernel does, so this runs on the ones that take no fragments too.
        Assert.Equal((uint)frame.Length, program.Run(frame, new SkbRunOptions { LinearLength = frame.Length }).Context.Cb[0]);
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit, MinKernel = "6.19")]
    public void A_lightweight_tunnel_run_takes_no_fragments()
    {
        using var obj = Load("lwt");
        var program = new LwtProgram(obj.Programs["route_xmit"]);

        var refused = Assert.ThrowsAny<BpfException>(() => program.Run(Udp(53).Build(), new SkbRunOptions { LinearLength = 14 + 20 }));
        Assert.Equal(22, refused.Errno); // EINVAL
    }

    // ---- the other programs that see a socket buffer ----

    [KernelFeatureFact(ProgType = BpfProgType.SocketFilter)]
    public void A_socket_filter_sees_the_packet_from_its_network_header()
    {
        using var obj = Load("test-run");
        var program = new SocketFilterProgram(obj.Programs["keep_ipv4"]);
        var frame = Udp(53).Build();

        var kept = program.Run(frame);
        Assert.Equal((uint)frame.Length - 14, kept.BytesKept);
        Assert.False(kept.Dropped);
        Assert.Equal(frame[14..], kept.Data);
        Assert.Equal(53, kept.Packet.Udp!.DestinationPort);

        Assert.True(program.Run(Udp6(53).Build()).Dropped);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb)]
    public void A_cgroup_skb_program_allows_or_refuses()
    {
        using var obj = Load("cgroup-drop");
        var program = new CgroupProgram(obj.Programs["drop_egress"]);
        const ushort Blocked = 13133; // PORT_TO_BLOCK in cgroup-drop.bpf.c

        var refused = program.Run(Udp(Blocked).Build());
        Assert.False(refused.Allowed);
        Assert.Equal(Blocked, refused.Packet.Udp!.DestinationPort);
        Assert.True(program.Run(Udp(Blocked + 1).Build()).Allowed);
        Assert.Equal(1ul, Count(obj, "hits", 0));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit)]
    public void A_lightweight_tunnel_program_runs_on_the_packet_of_a_route()
    {
        using var obj = Load("lwt");
        var program = new LwtProgram(obj.Programs["route_xmit"]);
        var frame = Udp(53).Build();

        var result = program.Run(frame, new SkbRunOptions { Repeat = 2 });

        Assert.Equal(BpfRetCode.Ok, result.Verdict);
        Assert.Equal(frame[14..], result.Data);
        Assert.Equal(2ul, Count(obj, "seen", 2));
    }

    // ---- the programs that see no socket buffer ----

    [KernelFeatureFact(ProgType = BpfProgType.FlowDissector)]
    public void A_flow_dissector_fills_in_the_flow_keys()
    {
        using var obj = Load("test-run");
        var program = new FlowDissectorProgram(obj.Programs["dissect_ipv4"]);

        var result = program.Run(Udp(53).Build(), BpfFlowDissectorFlags.ParseFirstFragment);

        Assert.Equal(BpfRetCode.Ok, result.Verdict);
        Assert.Equal(IPAddress.Parse("10.0.0.1"), result.SourceAddress);
        Assert.Equal(IPAddress.Parse(PeerAddress), result.DestinationAddress);
        var keys = result.Keys;
        Assert.Equal((40000, 53, 17, 14, 34, EtherType.Ip), (keys.Sport, keys.Dport, keys.IpProto, keys.Nhoff, keys.Thoff, keys.AddrProto));
        Assert.Equal((byte)BpfFlowDissectorFlags.ParseFirstFragment, keys.IsFrag);

        Assert.Equal(BpfRetCode.Drop, program.Run(Udp6(53).Build()).Verdict);
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.15")]
    public void An_sk_lookup_program_is_asked_about_a_lookup()
    {
        using var obj = Load("test-run-sk-lookup");
        var program = new SkLookupProgram(obj.Programs["firewall"]);
        static IPEndPoint At(string address, int port) => new(IPAddress.Parse(address), port);

        SkAction Verdict(string remote, int remotePort, string local, int localPort, ProtocolType protocol = ProtocolType.Tcp) =>
            program.Run(new SkLookupInput { Remote = At(remote, remotePort), Local = At(local, localPort), Protocol = protocol }).Verdict;

        Assert.Equal(SkAction.Pass, Verdict("10.0.0.1", 5000, PeerAddress, 80));
        Assert.Equal(SkAction.Drop, Verdict("10.0.0.1", 5000, PeerAddress, 81));
        Assert.Equal(SkAction.Drop, Verdict("10.0.0.1", 5000, PeerAddress, 80, ProtocolType.Udp));
        Assert.Equal(SkAction.Drop, Verdict("10.0.0.1", 4444, PeerAddress, 80));
        Assert.Equal(SkAction.Pass, Verdict("10.0.0.3", 4444, PeerAddress, 80));
        Assert.Equal(SkAction.Pass, Verdict("fd00::1", 4444, "fd00::2", 80));
        Assert.Equal(SkAction.Drop, Verdict("fd00::1", 4444, "fd00::bad", 80));
        Assert.Equal(0ul, program.Run(new SkLookupInput { Remote = At("10.0.0.3", 1), Local = At(PeerAddress, 80) }).SocketCookie);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Netfilter)]
    public void A_netfilter_program_is_run_at_a_hook()
    {
        using var obj = Load("test-run-netfilter");
        var program = new NetfilterProgram(obj.Programs["filter"]);
        var small = Udp(53).Build();
        var large = Udp(53).Payload(new byte[100]).Build();

        Assert.Equal(NfVerdict.Accept, program.Run(small, NetfilterHook.LocalOut).Verdict);
        Assert.Equal(NfVerdict.Drop, program.Run(large, NetfilterHook.LocalOut).Verdict);
        Assert.Equal(NfVerdict.Accept, program.Run(small, NetfilterHook.PreRouting).Verdict);
        Assert.Equal(NfVerdict.Drop, program.Run(Udp6(53).Build(), NetfilterHook.PreRouting).Verdict);
        Assert.Equal(NfVerdict.Accept, program.Run(Udp6(53).Build(), NetfilterHook.LocalIn).Verdict);
    }

    [KernelFeatureFact(ProgType = BpfProgType.RawTracepoint, MinKernel = "5.10")]
    public void A_raw_tracepoint_program_is_given_arguments_and_a_cpu()
    {
        using var obj = Load("test-run");
        var program = new RawTracepointProgram(obj.Programs["sum"]);

        Assert.Equal(12u, program.Run(5, 7).ReturnValue);
        var cpu = Environment.ProcessorCount - 1;
        Assert.Equal((uint)cpu + 100, program.RunOnCpu(cpu, 42, 0).ReturnValue);
        Assert.Equal(100u, program.RunOnCpu(0, 42, 0).ReturnValue);
    }

    [KernelFeatureFact(ProgType = BpfProgType.StructOps, MinKernel = "5.16")]
    public void The_dummy_struct_ops_is_run_with_its_state()
    {
        using var obj = Load("test-run-struct-ops");
        var program = obj.Programs["swap_state"];

        var state = 7;
        Assert.Equal(7u, program.RunStructOps(ref state).ReturnValue);
        Assert.Equal(90, state);
        Assert.Equal(uint.MaxValue, program.RunStructOps(0ul).ReturnValue); // no state: -1
    }

    // ---- what is refused before it reaches the kernel ----

    private static BpfProgram Of(BpfProgType type) => new(new BpfProgHandle(), type);

    [Fact]
    public void A_program_without_a_test_run_of_that_shape_is_refused()
    {
        var frame = Udp(1).Build();
        Assert.Throws<InvalidOperationException>(() => new CgroupProgram(Of(BpfProgType.CgroupSock)).Run(frame));
        Assert.Throws<InvalidOperationException>(() => new LwtProgram(Of(BpfProgType.LwtSeg6Local)).Run(frame));
        Assert.Throws<InvalidOperationException>(() => Of(BpfProgType.Xdp).RunSkb(frame));
        Assert.Throws<InvalidOperationException>(() => Of(BpfProgType.Kprobe).RunStructOps());
        Assert.Throws<ArgumentOutOfRangeException>(() => new TcProgram(Of(BpfProgType.SchedCls)).Run(frame, new SkbRunOptions { Repeat = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new XdpProgram(Of(BpfProgType.Xdp)).Run(frame, new XdpRunOptions { Repeat = 0 }));
        Assert.Throws<ArgumentException>(() => new SkLookupProgram(Of(BpfProgType.SkLookup)).Run(
            new SkLookupInput { Remote = new IPEndPoint(IPAddress.Loopback, 1), Local = new IPEndPoint(IPAddress.IPv6Loopback, 2) }));
    }

    // ---- requirements ----

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void The_requirements_of_this_kernel_are_met_and_others_say_why_not()
    {
        Assert.Null(Requirements.All(
            Requirements.Linux(), Requirements.BpfPrivileges(), Requirements.ProgramType(BpfProgType.Xdp), Requirements.MapType(BpfMapType.Array),
            Requirements.KernelVersion("5.4")));
        Assert.Contains("999.0", Requirements.KernelVersion("999.0"));
        Assert.Contains("nothing", Requirements.Probe(_ => false, "nothing"));
    }
}

/// <summary>The test runs that call the kernel's <c>bpf_fentry_test1</c>, whose calls other tests count: see <see cref="TracingAttachTests.TestRuns"/>.</summary>
[Collection(TracingAttachTests.TestRuns)]
public class TracingTestRunTests
{
    private static BpfObject Load(string name) => BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o")));

    [KernelFeatureFact(ProgType = BpfProgType.Tracing)]
    public void The_fentry_test_run_runs_what_is_attached()
    {
        using var obj = Load("fentry-count");
        var program = new TracingProgram(obj.Programs["count_entry"]);

        using (program.Attach())
        {
            Assert.Equal(0u, program.Run().ReturnValue);
            program.Run();
        }

        Assert.Equal(2ul, obj.Maps["hits"].AsTyped<uint, ulong>()[0u]);
    }

    [ModifyReturnTestFact]
    public void An_fmod_ret_program_takes_the_place_of_the_test_function()
    {
        using var obj = Load("test-run-modify-return");
        var program = new TracingProgram(obj.Programs["replace_return"]);

        var before = program.Run();
        using (program.Attach())
        {
            // The function whose return the program takes over no longer runs, and it returns what the program does.
            var attached = program.Run();
            Assert.Equal(before.TestFunctionsThatRan - 1, attached.TestFunctionsThatRan);
            Assert.NotEqual(before.TestFunctionsReturned, attached.TestFunctionsReturned);
        }
    }
}

/// <summary>
/// A fact that attaches an fmod_ret program to <c>bpf_modify_return_test</c>: skipped where the kernel does not let one take its place. Kernels up to
/// 6.1 do only with error injection (<c>CONFIG_FUNCTION_ERROR_INJECTION</c>); later ones list the function as one to take over.
/// </summary>
internal sealed class ModifyReturnTestFactAttribute : FactAttribute
{
    public override string? Skip
    {
        get => base.Skip
            ?? KernelFeatureRequirement.SkipReason(BpfMapType.Unspec, BpfProgType.Tracing)
            ?? Requirements.All(Requirements.KernelVersion("5.10"), Requirements.KernelBtf())
            ?? Refused();
        set => base.Skip = value;
    }

    private static string? Refused()
    {
        try
        {
            BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "test-run-modify-return.bpf.o"))).Dispose();
            return null;
        }
        catch (BpfVerifierException e) when (e.VerifierLog.Contains("is not modifiable", StringComparison.Ordinal))
        {
            return "The running kernel does not let fmod_ret take bpf_modify_return_test's place (it needs CONFIG_FUNCTION_ERROR_INJECTION).";
        }
    }
}