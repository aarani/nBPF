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
    private const int SoPriority = 12, SoMark = 36, SolSocket = 1;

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

        // Before 6.0 a test run gives whether the program said BPF_OK, not the code it returned.
        Assert.Equal(Environment.OSVersion.Version.Major < 6 ? 1u : (uint)BpfRetCode.Ok, program.TestRun(frame));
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

        // The program accepts at the local input hook and drops anywhere else.
        using (obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv4, NetfilterHook.LocalIn))
        {
            Assert.True(Arrives(sender, receiver));
            Assert.True(Seen(obj, 0) > 0);
        }

        using (obj.Programs["Filter"].AttachNetfilter(NetfilterFamily.IPv4, NetfilterHook.LocalOut))
            Assert.False(Arrives(sender, receiver));

        Assert.True(Arrives(sender, receiver));
    }
}
