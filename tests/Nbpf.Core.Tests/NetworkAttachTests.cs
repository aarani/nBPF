using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The programs on sockmaps, sockets, cgroups and the flow dissector, from a C object, on every kernel the loader runs on: what takes another's place,
/// and the ways to attach that the sections do not name. In the collection that runs alone: these move the process between cgroups and take the
/// network namespace's one flow dissector.
/// </summary>
[Collection(TestCgroup.Collection)]
public class NetworkAttachTests
{
    private const int EBUSY = 16;

    private static BpfObject Load() => BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "net-attach.bpf.o")));

    private static ulong Seen(BpfObject obj, uint slot) => obj.Maps["seen"].AsTyped<uint, ulong>()[slot];

    private static void Until(Func<bool> done, string what)
    {
        for (var attempt = 0; attempt < 250 && !done(); attempt++)
            Thread.Sleep(20);
        Assert.True(done(), what);
    }

    /// <summary>The two ends of a TCP connection over loopback.</summary>
    private static (Socket Client, Socket Server) Connection()
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(listener.LocalEndPoint!);
        return (client, listener.Accept());
    }

    // Before 5.8 the kernel removes whatever is in the map's part when told to detach a program from it, so there the older attachment would take the newer one off.
    [KernelFeatureFact(ProgType = BpfProgType.SkMsg, MinKernel = "5.8")]
    public void A_program_attached_to_a_sockmap_replaces_the_one_there_and_stays_when_that_one_is_disposed()
    {
        using var obj = Load();
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        var older = obj.Programs["first_message"].AttachSockMap(sockets.Handle, TargetAttachMechanism.ProgAttach);
        using var newer = obj.Programs["second_message"].AttachSockMap(sockets.Handle, TargetAttachMechanism.ProgAttach);
        older.Dispose();

        var (client, server) = Connection();
        using (client)
        using (server)
        {
            sockets.Set(0, client);
            client.Send("hello"u8);
            Until(() => Seen(obj, 2) > 0, "the program attached last did not see the message");
            Assert.Equal(0ul, Seen(obj, 1));
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkMsg, MinKernel = "6.10")]
    public void A_sockmap_part_a_link_holds_takes_no_other_program()
    {
        using var obj = Load();
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        using var link = obj.Programs["first_message"].AttachSockMap(sockets.Handle, TargetAttachMechanism.Link);
        Assert.Equal(TargetAttachMechanism.Link, link.Mechanism);

        foreach (var mechanism in new[] { TargetAttachMechanism.ProgAttach, TargetAttachMechanism.Link })
        {
            var refused = Assert.Throws<BpfException>(() => obj.Programs["second_message"].AttachSockMap(sockets.Handle, mechanism).Dispose());
            Assert.Equal(EBUSY, refused.Errno);
            Assert.Contains("a bpf_link holds this part", refused.Message);
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkSkb)]
    public void A_program_in_a_bare_sk_skb_section_attaches_as_the_part_it_is_given()
    {
        using var obj = Load();
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        using var parser = obj.Programs["whole_message"].AttachSockMap(sockets.Handle, SockMapAttachType.StreamParser);
        using var verdict = obj.Programs["pass_message"].AttachSockMap(sockets.Handle, SockMapAttachType.StreamVerdict);

        var (client, server) = Connection();
        using (client)
        using (server)
        {
            sockets.Set(0, server);
            client.Send("hello"u8);
            Until(() => Seen(obj, 3) > 0, "the verdict did not see the message");
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.SocketFilter)]
    public void A_socket_filter_chooses_among_the_sockets_of_a_reuseport_group()
    {
        using var obj = Load();

        static Socket Member(int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 2000 };
            socket.SetRawSocketOption(NetUapi.SOL_SOCKET, NetUapi.SO_REUSEPORT, [1, 0, 0, 0]);
            socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            return socket;
        }

        using var first = Member(0);
        using var second = Member(((IPEndPoint)first.LocalEndPoint!).Port);
        using var attachment = obj.Programs["second_socket"].AttachReuseport(first);

        // From several ports, which the kernel's own choice would spread over both sockets.
        var buffer = new byte[16];
        for (byte i = 0; i < 16; i++)
        {
            using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            sender.SendTo([i], first.LocalEndPoint!);
            Assert.Equal(1, second.Receive(buffer));
            Assert.Equal(i, buffer[0]);
        }

        Assert.Equal(0, first.Available);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void A_cgroup_skb_program_that_names_no_direction_attaches_to_either()
    {
        using var obj = Load();
        var program = obj.Programs["either_direction"];
        using var cgroup = TestCgroup.Create();
        using var receiver = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 2000 });
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var sender = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));
        Assert.Throws<InvalidOperationException>(() => program.AttachCgroup(cgroup.Path));

        var buffer = new byte[16];
        foreach (var direction in new[] { CgroupAttachType.InetIngress, CgroupAttachType.InetEgress })
        {
            var before = Seen(obj, 0);
            using (program.AttachCgroup(cgroup.Path, direction))
            {
                sender.SendTo([1], receiver.LocalEndPoint!);
                Assert.Equal(1, receiver.Receive(buffer));
            }

            Assert.True(Seen(obj, 0) > before, $"nothing seen at {direction}");
        }
    }

    // Before 5.8 a flow dissector has no bpf_link: Auto falls back to BPF_PROG_ATTACH, whose target is 0.
    [KernelFeatureFact(ProgType = BpfProgType.FlowDissector)]
    public void A_flow_dissector_is_attached_by_a_link_where_there_is_one_and_by_BPF_PROG_ATTACH_before()
    {
        using var obj = Load();
        var program = obj.Programs["dissect"];
        var expected = Environment.OSVersion.Version < new Version(5, 8) ? TargetAttachMechanism.ProgAttach : TargetAttachMechanism.Link;

        using (var attachment = program.AttachFlowDissector())
            Assert.Equal(expected, attachment.Mechanism);

        using (var attachment = program.AttachFlowDissector(mechanism: TargetAttachMechanism.ProgAttach))
            Assert.Equal(TargetAttachMechanism.ProgAttach, attachment.Mechanism);

        // Both were detached: a namespace with a dissector takes no link, and before 5.8 no second program.
        using var again = program.AttachFlowDissector();
        Assert.Equal(expected, again.Mechanism);
    }

    // Whether there is a link is what Auto found, not what the release number says: the refusal has to agree with it.
    [KernelFeatureFact(ProgType = BpfProgType.FlowDissector)]
    public void A_flow_dissector_link_to_what_is_no_namespace_is_refused_for_the_reason_the_kernel_has()
    {
        using var obj = Load();
        var program = obj.Programs["dissect"];
        bool hasLink;
        using (var attachment = program.AttachFlowDissector())
            hasLink = attachment.Mechanism == TargetAttachMechanism.Link;

        var refused = Assert.ThrowsAny<BpfException>(() => program.AttachFlowDissector("/proc/self/status").Dispose());
        AssertRefusedLink(refused, hasLink, "is not a network namespace", "5.8");
    }

    [KernelFeatureFact(ProgType = BpfProgType.SkMsg)]
    public void A_sockmap_link_to_another_map_is_refused_for_the_reason_the_kernel_has()
    {
        using var obj = Load();
        var program = obj.Programs["first_message"];
        bool hasLink;
        using (var attachment = program.AttachSockMap(obj.Maps["sockets"].AsSockMap<uint>().Handle))
            hasLink = attachment.Mechanism == TargetAttachMechanism.Link;

        var refused = Assert.ThrowsAny<BpfException>(
            () => program.AttachSockMap(obj.Maps["seen"].AsTyped<uint, ulong>().Handle, TargetAttachMechanism.Link).Dispose());
        AssertRefusedLink(refused, hasLink, "is not a sockmap or sockhash", "6.10");
    }

    private static void AssertRefusedLink(BpfException refused, bool hasLink, string wrongTarget, string since)
    {
        if (hasLink)
        {
            Assert.IsNotType<BpfFeatureUnsupportedException>(refused);
            Assert.Contains(wrongTarget, refused.Message);
        }
        else
        {
            Assert.Equal(since, Assert.IsType<BpfFeatureUnsupportedException>(refused).MinimumKernel);
        }
    }
}
