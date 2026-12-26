using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The programs on cgroups, sockets, routes and netfilter, compiled from C#, loaded and attached in a real kernel: what each does to the traffic or the calls
/// it sees is what says the context it read and the value it returned are right.
/// </summary>
[Collection(TestCgroup.Collection)]
public class KernelProgramTypeTests
{
    private const int SoPriority = 12, SoMark = 36, SolSocket = 1, Inet = 2, Inet6 = 10;

    private static BpfObject Load(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name));

    private static ulong Seen(BpfObject obj, uint slot) => obj.Maps["seen"].AsTyped<uint, ulong>()[slot];

    private static Socket Udp() => new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };

    private static Socket Listener(int port)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
        socket.Listen();
        return socket;
    }

    private static int Port(Socket socket) => ((IPEndPoint)socket.LocalEndPoint!).Port;

    /// <summary>Whether a datagram sent from <paramref name="sender"/> arrives at <paramref name="receiver"/>.</summary>
    private static bool Arrives(Socket sender, Socket receiver)
    {
        var buffer = new byte[64];
        try
        {
            sender.SendTo([1, 2, 3, 4], receiver.LocalEndPoint!);
            return receiver.Receive(buffer) == 4;
        }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.TimedOut or SocketError.WouldBlock or SocketError.AccessDenied)
        {
            return false;
        }
    }

    [KernelFact(ProgType = BpfProgType.CgroupSockopt, MinKernel = "5.15")]
    public void Each_cgroup_program_decides_what_the_processes_in_its_cgroup_may_do()
    {
        using var obj = Load("CgroupPrograms");
        using var cgroup = TestCgroup.Create();
        using var egress = obj.Programs["Egress"].AttachCgroup(cgroup.Path);
        using var create = obj.Programs["Create"].AttachCgroup(cgroup.Path);
        using var connect = obj.Programs["Connect"].AttachCgroup(cgroup.Path);
        using var option = obj.Programs["SetOption"].AttachCgroup(cgroup.Path);

        // cgroup_skb egress: the discard port is dropped, another is not.
        using var discard = Udp();
        discard.Bind(new IPEndPoint(IPAddress.Loopback, 9));
        using var other = Udp();
        other.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var sender = cgroup.Inside(Udp);
        Assert.False(Arrives(sender, discard));
        Assert.True(Arrives(sender, other));
        Assert.True(Seen(obj, 0) >= 2);

        // sock_create: the socket made in the cgroup has the priority the program gave it.
        var priority = new byte[4];
        sender.GetRawSocketOption(SolSocket, SoPriority, priority);
        Assert.Equal(6, BinaryPrimitives.ReadInt32LittleEndian(priority));
        other.GetRawSocketOption(SolSocket, SoPriority, priority);
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(priority));

        // connect4: port 4000 is rewritten to 4001, port 4002 refused.
        using var listener = Listener(4001);
        using var refused = Listener(4002);
        using (var client = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)))
        {
            client.Connect(IPAddress.Loopback, 4000);
            Assert.Equal(4001, ((IPEndPoint)client.RemoteEndPoint!).Port);
        }

        using (var client = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)))
        {
            var error = Assert.Throws<SocketException>(() => client.Connect(IPAddress.Loopback, 4002));
            Assert.Equal(SocketError.AccessDenied, error.SocketErrorCode);
        }

        // setsockopt: one value of one option is refused.
        var mark = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(mark, 0xBAD);
        Assert.Throws<SocketException>(() => sender.SetRawSocketOption(SolSocket, SoMark, mark));
        BinaryPrimitives.WriteInt32LittleEndian(mark, 7);
        sender.SetRawSocketOption(SolSocket, SoMark, mark);
    }

    [KernelFact(ProgType = BpfProgType.CgroupSysctl, MinKernel = "5.15")]
    public void The_device_and_sysctl_programs_refuse_what_they_name()
    {
        using var obj = Load("CgroupPrograms");
        using var cgroup = TestCgroup.Create();
        using var device = obj.Programs["Device"].AttachCgroup(cgroup.Path);
        using var sysctl = obj.Programs["Sysctl"].AttachCgroup(cgroup.Path);
        const string setting = "/proc/sys/kernel/printk_ratelimit";
        var value = File.ReadAllText(setting);

        cgroup.Inside(() =>
        {
            Assert.Throws<UnauthorizedAccessException>(() => File.OpenHandle("/dev/urandom").Dispose());
            File.OpenHandle("/dev/zero").Dispose();
            Assert.Equal(value, File.ReadAllText(setting));
            Assert.ThrowsAny<Exception>(() => File.WriteAllText(setting, value));
            return true;
        });

        File.WriteAllText(setting, value); // outside the cgroup
        Assert.True(Seen(obj, 3) >= 1);
    }

    [KernelFact(ProgType = BpfProgType.SockOps, MinKernel = "5.15")]
    public void A_sockops_program_is_told_of_a_connection_made_in_its_cgroup()
    {
        using var obj = Load("SocketPrograms");
        using var cgroup = TestCgroup.Create();
        using var events = obj.Programs["Events"].AttachCgroup(cgroup.Path);
        using var listener = Listener(0);
        using var client = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));
        client.Connect(listener.LocalEndPoint!);

        // remote_port holds the port in network byte order.
        Assert.Equal((uint)Port(listener), BinaryPrimitives.ReverseEndianness((uint)Seen(obj, 0)));
    }

    /// <summary>The two ends of a TCP connection over loopback.</summary>
    private static (Socket Client, Socket Server) Connection()
    {
        using var listener = Listener(0);
        var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(listener.LocalEndPoint!);
        var server = listener.Accept();
        server.ReceiveTimeout = 500;
        return (client, server);
    }

    private static int ReceiveAll(Socket socket, int expected)
    {
        var buffer = new byte[4096];
        var total = 0;
        try
        {
            while (total < expected)
            {
                var read = socket.Receive(buffer);
                if (read == 0)
                    break;
                total += read;
            }
        }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.TimedOut or SocketError.WouldBlock)
        {
        }

        return total;
    }

    [KernelFact(ProgType = BpfProgType.SkMsg, MinKernel = "5.15")]
    public void A_message_program_sees_what_the_sockets_of_its_sockmap_send()
    {
        using var obj = Load("SocketPrograms");
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        using var attachment = obj.Programs["Message"].AttachSockMap(sockets.Handle);
        var (client, server) = Connection();
        using (client)
        using (server)
        {
            sockets.Set(0, client);
            client.Send("hello"u8);

            Assert.Equal(5, ReceiveAll(server, 5));
            Assert.Equal(5ul, Seen(obj, 1));
        }
    }

    [KernelFact(ProgType = BpfProgType.SkSkb, MinKernel = "5.15")]
    public void A_stream_parser_and_a_verdict_decide_what_a_socket_of_the_sockmap_receives()
    {
        using var obj = Load("SocketPrograms");
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        using var parser = obj.Programs["Parse"].AttachSockMap(sockets.Handle);
        using var verdict = obj.Programs["Verdict"].AttachSockMap(sockets.Handle);
        var (client, server) = Connection();
        using (client)
        using (server)
        {
            sockets.Set(0, server);
            client.Send("hello"u8);

            Assert.Equal(5, ReceiveAll(server, 5));
            Assert.Equal(5ul, Seen(obj, 3));

            // More than the verdict lets through, in one message.
            client.Send(new byte[2000]);
            Assert.Equal(0, ReceiveAll(server, 2000));
        }
    }

    [KernelFact(ProgType = BpfProgType.SkReuseport, MinKernel = "5.15")]
    public void A_reuseport_program_runs_for_each_datagram_of_its_group()
    {
        using var obj = Load("SocketPrograms");
        using var receiver = Udp();
        receiver.SetRawSocketOption(SolSocket, 15, [1, 0, 0, 0]); // SO_REUSEPORT
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var attachment = obj.Programs["Choose"].AttachSocket(receiver);
        using var sender = Udp();

        Assert.True(Arrives(sender, receiver));
        Assert.Equal((ulong)ProtocolType.Udp, Seen(obj, 2));
    }

    [KernelFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.15")]
    public void A_sk_lookup_program_decides_which_connections_find_a_socket()
    {
        using var obj = Load("SocketPrograms");
        using var listener = Listener(4100);
        using var open = Listener(0);

        using (obj.Programs["Lookup"].AttachSkLookup())
        {
            using var dropped = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            Assert.Throws<SocketException>(() => dropped.Connect(IPAddress.Loopback, 4100));
            using var passed = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            passed.Connect(IPAddress.Loopback, Port(open));
        }

        using var after = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        after.Connect(IPAddress.Loopback, 4100);
    }

    [KernelFact(ProgType = BpfProgType.SocketFilter, MinKernel = "5.15")]
    public void A_socket_filter_decides_what_its_socket_receives()
    {
        using var obj = Load("PacketProgramTypes");
        using var receiver = Udp();
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        // A filter on a UDP socket sees the datagram from its UDP header, so its first byte is the high byte of the sender's port.
        using var high = Udp();
        high.Bind(new IPEndPoint(IPAddress.Loopback, 0xFF10));
        using var low = Udp();
        low.Bind(new IPEndPoint(IPAddress.Loopback, 0x1010));

        using (obj.Programs["Filter"].AttachSocket(receiver))
        {
            Assert.False(Arrives(high, receiver));
            Assert.True(Arrives(low, receiver));
        }

        Assert.True(Arrives(high, receiver));
    }

    [KernelFact(ProgType = BpfProgType.FlowDissector, MinKernel = "5.15")]
    public void A_flow_dissector_fills_in_the_keys_and_takes_its_namespaces_place_once()
    {
        using var obj = Load("PacketProgramTypes");
        var program = obj.Programs["Dissect"];
        var frame = new byte[64];
        frame[12] = 0x08;

        // Before 6.0 a test run gives whether the program said BPF_OK, not the code it returned: the function it calls returned a bool then.
        var givesTheCode = KernelReleaseGate.Has("6.0", KernelAnswers.ReturnTypeOf("bpf_flow_dissect") == "u32");
        Assert.Equal(givesTheCode ? (uint)BpfRetCode.Ok : 1u, program.TestRun(frame));
        using var attachment = program.AttachFlowDissector();
        Assert.Equal(TargetAttachMechanism.Link, attachment.Mechanism);
        Assert.Throws<BpfException>(() => program.AttachFlowDissector().Dispose());
    }

    [KernelFact(ProgType = BpfProgType.LwtXmit, MinKernel = "5.15")]
    public void A_lightweight_tunnel_program_runs_on_what_its_route_sends()
    {
        using var obj = Load("PacketProgramTypes");
        var destination = IPNetwork.Parse("10.213.0.1/32");
        using var sender = Udp();

        using (obj.Programs["Transmit"].AttachLwtRoute(destination, "lo"))
        {
            Assert.Throws<BpfException>(() => obj.Programs["Transmit"].AttachLwtRoute(destination, "lo").Dispose());
            sender.SendTo([1, 2, 3, 4], new IPEndPoint(IPAddress.Parse("10.213.0.1"), 9));
        }

        var ran = Seen(obj, 0);
        Assert.True(ran >= 1);

        // The route went with the attachment, so what is sent now does not go through the program: it has no route, or takes the default one.
        try
        {
            sender.SendTo([1], new IPEndPoint(IPAddress.Parse("10.213.0.1"), 9));
        }
        catch (SocketException)
        {
        }

        Assert.Equal(ran, Seen(obj, 0));
    }

    [KernelFact(ProgType = BpfProgType.LircMode2, MinKernel = "5.15", NeedsFile = "/dev/lirc0")] // the kernel's rc-loopback device
    public void A_decoder_is_given_the_samples_of_its_lirc_device()
    {
        const string device = "/dev/lirc0";
        using var obj = Load("LircPrograms");
        using var attachment = obj.Programs["Decode"].AttachLirc(device);

        // What is sent on the loopback device comes back to it as pulses and spaces: an odd number of durations in microseconds, a pulse first.
        var pulses = new byte[5 * sizeof(uint)];
        for (var i = 0; i < 5; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(pulses.AsSpan(i * sizeof(uint)), 500);
        using (var lirc = new FileStream(device, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 0))
            lirc.Write(pulses);

        for (var i = 0; i < 50 && Seen(obj, 0) < 3; i++)
            Thread.Sleep(20);
        Assert.True(Seen(obj, 0) >= 3, $"{Seen(obj, 0)} pulses of 3");
    }

    [KernelFact(ProgType = BpfProgType.Netfilter)]
    public void A_netfilter_program_accepts_or_drops_at_its_hook()
    {
        using var obj = Load("NetfilterPrograms");
        using var receiver = Udp();
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var sender = Udp();

        // The program drops at the local output hook and accepts at the others.
        using (obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv4, NetfilterHook.LocalIn))
        {
            Assert.True(Arrives(sender, receiver));
            Assert.True(Seen(obj, 0) > 0);
        }

        using (obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv4, NetfilterHook.LocalOut))
            Assert.False(Arrives(sender, receiver));

        Assert.True(Arrives(sender, receiver));
    }

    [KernelFact(ProgType = BpfProgType.Netfilter, Ipv6Loopback = true)]
    public void A_netfilter_program_hooks_IPv6_as_well()
    {
        using var obj = Load("NetfilterPrograms");
        using var receiver = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };
        receiver.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 0));
        using var sender = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp);

        using (obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv6, NetfilterHook.LocalIn))
        {
            Assert.True(Arrives(sender, receiver));
            Assert.True(Seen(obj, 0) > 0);
        }

        using (obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv6, NetfilterHook.LocalOut))
            Assert.False(Arrives(sender, receiver));

        Assert.True(Arrives(sender, receiver));
    }

    /// <summary>A UDP datagram to <paramref name="port"/> of loopback with <paramref name="length"/> bytes of data, in IPv4 fragments of an Ethernet's size.</summary>
    private static IEnumerable<byte[]> Fragments(int port, int length)
    {
        const int header = 20, piece = 1480, moreFragments = 0x2000;
        var datagram = new byte[8 + length];
        BinaryPrimitives.WriteUInt16BigEndian(datagram, 4000);
        BinaryPrimitives.WriteUInt16BigEndian(datagram.AsSpan(2), (ushort)port);
        BinaryPrimitives.WriteUInt16BigEndian(datagram.AsSpan(4), (ushort)datagram.Length); // and no checksum, which IPv4 allows

        for (var offset = 0; offset < datagram.Length; offset += piece)
        {
            var size = Math.Min(piece, datagram.Length - offset);
            var packet = new byte[header + size];
            packet[0] = 0x45;
            BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(2), (ushort)packet.Length);
            BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(4), 0x4E42); // the pieces of one datagram share their id
            BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(6), (ushort)((offset + size < datagram.Length ? moreFragments : 0) | offset / 8));
            packet[8] = 64;
            packet[9] = (byte)ProtocolType.Udp;
            IPAddress.Loopback.GetAddressBytes().CopyTo(packet, 12);
            IPAddress.Loopback.GetAddressBytes().CopyTo(packet, 16);
            datagram.AsSpan(offset, size).CopyTo(packet.AsSpan(header));
            yield return packet;
        }
    }

    [KernelFact(ProgType = BpfProgType.Netfilter, MinKernel = "6.6")]
    public void A_netfilter_program_attached_with_defragmentation_sees_a_datagram_whole()
    {
        using var obj = Load("NetfilterPrograms");
        using var receiver = Udp();
        receiver.ReceiveTimeout = 5000;
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var raw = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.Raw); // the IP header is what is sent

        // Before routing, where without defragmentation each fragment is still a packet of its own.
        using var attachment = obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv4, NetfilterHook.PreRouting, defragment: true);
        foreach (var fragment in Fragments(Port(receiver), 4000))
            raw.SendTo(fragment, new IPEndPoint(IPAddress.Loopback, 0));

        Assert.Equal(4000, receiver.Receive(new byte[8192]));
        Assert.True(Seen(obj, 1) >= 1, "no packet of the whole datagram's length was seen");
    }

    [KernelFact(ProgType = BpfProgType.FlowDissector, MinKernel = "5.15")]
    public void A_flow_dissector_is_attached_the_way_it_is_asked_to_be()
    {
        using var obj = Load("PacketProgramTypes");
        var program = obj.Programs["Dissect"];
        const string own = "/proc/self/ns/net";

        using (var attachment = program.AttachFlowDissector(mechanism: TargetAttachMechanism.ProgAttach))
        {
            Assert.Equal(TargetAttachMechanism.ProgAttach, attachment.Mechanism);
            var refused = Assert.Throws<BpfException>(() => program.AttachFlowDissector().Dispose());
            Assert.Contains("attached the other way", refused.Message);
        }

        using (var attachment = program.AttachFlowDissector(mechanism: TargetAttachMechanism.Link))
            Assert.Equal(TargetAttachMechanism.Link, attachment.Mechanism);

        using (var attachment = program.AttachFlowDissector(own))
        {
            Assert.Equal(TargetAttachMechanism.Link, attachment.Mechanism);
            var refused = Assert.Throws<BpfException>(() => program.AttachFlowDissector(own, TargetAttachMechanism.Link).Dispose());
            Assert.Contains("and it takes one", refused.Message);
        }

        Assert.Throws<ArgumentException>(() => program.AttachFlowDissector(own, TargetAttachMechanism.ProgAttach));
    }

    [KernelFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.15")]
    public void A_refused_sk_lookup_attach_says_why()
    {
        using var obj = Load("SocketPrograms");
        var program = obj.Programs["Lookup"];
        var wrong = Assert.Throws<BpfException>(() => program.AttachSkLookup("/proc/self/status").Dispose());
        Assert.Contains("is not a network namespace", wrong.Message);

        var links = new List<TargetAttachment>();
        try
        {
            for (var i = 0; i < 64; i++)
                links.Add(program.AttachSkLookup("/proc/self/ns/net"));
            var full = Assert.Throws<BpfException>(() => program.AttachSkLookup().Dispose());
            Assert.Contains("64 sk_lookup links", full.Message);
        }
        finally
        {
            links.ForEach(link => link.Dispose());
        }
    }

    [KernelFact(ProgType = BpfProgType.SkReuseport, MinKernel = "5.15")]
    public void A_migrating_reuseport_program_moves_the_connections_of_a_closing_listener()
    {
        using var obj = Load("MigratePrograms");

        static Socket Member(int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            socket.SetRawSocketOption(SolSocket, 15, [1, 0, 0, 0]); // SO_REUSEPORT
            socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            socket.Listen();
            return socket;
        }

        using var closing = Member(0);
        var port = Port(closing);
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(IPAddress.Loopback, port); // waits to be accepted by the only listener there is
        using var staying = Member(port);
        using var attachment = obj.Programs["Move"].AttachSocket(staying);

        closing.Close();

        // Without the attach type that says the program migrates, the connection is reset with its listener.
        Assert.True(staying.Poll(5_000_000, SelectMode.SelectRead), "the connection did not move");
        using var moved = staying.Accept();
        Assert.Equal(((IPEndPoint)client.LocalEndPoint!).Port, ((IPEndPoint)moved.RemoteEndPoint!).Port);
        Assert.True(Seen(obj, 0) >= 1);
        Assert.Equal((ulong)Inet, Seen(obj, 1)); // the family of migrating_sk
    }

    private static Socket Ipv6(SocketType type) => new(AddressFamily.InterNetworkV6, type, type == SocketType.Stream ? ProtocolType.Tcp : ProtocolType.Udp);

    [KernelFact(ProgType = BpfProgType.CgroupSkb, MinKernel = "5.15", Ipv6Loopback = true)]
    public void A_cgroup_packet_program_reads_the_IPv6_addresses_of_the_socket()
    {
        using var obj = Load("ContextAccessorPrograms");
        using var cgroup = TestCgroup.Create();
        using var addresses = obj.Programs["Addresses"].AttachCgroup(cgroup.Path);
        using var receiver = Ipv6(SocketType.Dgram);
        receiver.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 0));
        using var sender = cgroup.Inside(() => Ipv6(SocketType.Dgram));
        sender.Connect(receiver.LocalEndPoint!); // the addresses are the socket's, which an unconnected one does not have
        sender.Send([1]);

        // The last word of ::1, in network byte order.
        var one = (ulong)(uint)IPAddress.HostToNetworkOrder(1);
        Assert.Equal(one, Seen(obj, 0));
        Assert.Equal(one, Seen(obj, 1));
    }

    [KernelFact(ProgType = BpfProgType.CgroupSockAddr, MinKernel = "5.15", Ipv6Loopback = true)]
    public void A_connect6_program_rewrites_the_address_and_reads_the_socket()
    {
        using var obj = Load("ContextAccessorPrograms");
        using var cgroup = TestCgroup.Create();
        using var connect = obj.Programs["Connect6"].AttachCgroup(cgroup.Path);
        using var listener = Ipv6(SocketType.Stream);
        listener.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 0));
        listener.Listen();
        using var client = cgroup.Inside(() => Ipv6(SocketType.Stream));

        client.Connect(IPAddress.Parse("::2"), Port(listener));

        using var accepted = listener.Accept();
        Assert.Equal((ulong)Inet6, Seen(obj, 2));
        Assert.Equal((ulong)ProtocolType.Tcp, Seen(obj, 3));
    }

    [KernelFact(ProgType = BpfProgType.SockOps, MinKernel = "5.15")]
    public void A_sockops_program_reads_the_headers_the_socket_and_the_reply_union()
    {
        using var obj = Load("ContextAccessorPrograms");
        using var cgroup = TestCgroup.Create();
        using var established = obj.Programs["Established"].AttachCgroup(cgroup.Path);
        using var listener = Listener(0);
        using var client = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));

        client.Connect(listener.LocalEndPoint!);

        Assert.Equal((ulong)Port(listener), Seen(obj, 4));
        Assert.Equal((ulong)Inet, Seen(obj, 5));
        Assert.Equal(0x1234ul, Seen(obj, 6));
        Assert.Equal(0x1234ul, Seen(obj, 7));
        Assert.Equal(0ul, Seen(obj, 8));
    }

    [KernelFact(ProgType = BpfProgType.SkMsg, MinKernel = "5.15")]
    public void A_message_program_reads_the_socket_that_sends()
    {
        using var obj = Load("ContextAccessorPrograms");
        var sockets = obj.Maps["sockets"].AsSockMap<uint>();
        using var attachment = obj.Programs["Message"].AttachSockMap(sockets.Handle);
        var (client, server) = Connection();
        using (client)
        using (server)
        {
            sockets.Set(0, client);
            client.Send("hello"u8);

            Assert.Equal(5, ReceiveAll(server, 5));
            Assert.Equal((ulong)Inet, Seen(obj, 9));
        }
    }

    [KernelFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.15")]
    public void A_sk_lookup_program_finds_no_socket_selected_yet()
    {
        using var obj = Load("ContextAccessorPrograms");
        using var listener = Listener(0);

        using (obj.Programs["Selected"].AttachSkLookup())
        {
            using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            client.Connect(listener.LocalEndPoint!);
        }

        Assert.Equal(1ul, Seen(obj, 10));
        Assert.Equal(0ul, Seen(obj, 11));
    }

    [KernelFact(ProgType = BpfProgType.CgroupSockopt, MinKernel = "5.15")]
    public void A_socket_option_program_reads_the_socket_and_the_value()
    {
        using var obj = Load("ContextAccessorPrograms");
        using var cgroup = TestCgroup.Create();
        using var option = obj.Programs["Option"].AttachCgroup(cgroup.Path);
        using var socket = cgroup.Inside(Udp);
        var mark = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(mark, 7);

        socket.SetRawSocketOption(SolSocket, SoMark, mark);

        Assert.Equal((ulong)Inet, Seen(obj, 12));
        Assert.Equal(7ul, Seen(obj, 13));
    }
}
