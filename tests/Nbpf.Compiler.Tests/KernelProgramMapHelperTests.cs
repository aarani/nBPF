using System.Net;
using System.Net.Sockets;
using System.Text;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The maps and helpers only some program types may use, from C#, in a real kernel.</summary>
[Collection(TestCgroup.Collection)]
public class KernelProgramMapHelperTests
{
    private static BpfObject Load(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name));

    private static Socket Tcp() => new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

    private static Socket Listener()
    {
        var socket = Tcp();
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        socket.Listen();
        return socket;
    }

    /// <summary>The two ends of a TCP connection over loopback.</summary>
    private static (Socket Client, Socket Server) Connection()
    {
        using var listener = Listener();
        var client = Tcp();
        client.Connect(listener.LocalEndPoint!);
        var server = listener.Accept();
        server.ReceiveTimeout = 500;
        return (client, server);
    }

    private static string Received(Socket socket)
    {
        var buffer = new byte[64];
        try
        {
            return Encoding.ASCII.GetString(buffer, 0, socket.Receive(buffer));
        }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.TimedOut or SocketError.WouldBlock)
        {
            return "";
        }
    }

    [KernelFact(ProgType = BpfProgType.SockOps, MinKernel = "5.15", Cgroup2 = true)]
    public void A_sockops_program_puts_its_connections_socket_into_the_socket_maps()
    {
        using var obj = Load("SocketMapHelpers");
        using var cgroup = TestCgroup.Create();
        using var enroll = obj.Programs["Enroll"].AttachCgroup(cgroup.Path);
        var (listener, client) = cgroup.Inside(() => (Listener(), Tcp()));
        using (listener)
        using (client)
        {
            client.Connect(listener.LocalEndPoint!);
            using var server = listener.Accept();

            var seen = obj.Maps["seen"].AsTyped<uint, long>();
            Assert.Equal([0L, 0L], new[] { seen[0u], seen[1u] });
            Assert.True(obj.Maps["socks"].AsSockMap<uint>().TryGetCookie(0, out var byIndex));
            Assert.True(obj.Maps["named"].AsSockMap<ulong>().TryGetCookie(42, out var byName));
            Assert.Equal(byIndex, byName);
        }
    }

    [KernelTheory(ProgType = BpfProgType.SkMsg)]
    [InlineData("Forward", false)]
    [InlineData("ForwardByName", true)]
    public void A_message_program_sends_what_it_is_given_to_another_socket_of_the_map(string program, bool byName)
    {
        using var obj = Load("SocketMapHelpers");
        var socks = obj.Maps["socks"].AsSockMap<uint>();
        var named = obj.Maps["named"].AsSockMap<ulong>();
        using var verdict = obj.Programs[program].AttachSockMap(socks.Handle);
        var (client, server) = Connection();
        var (otherClient, other) = Connection();
        using (client)
        using (server)
        using (otherClient)
        using (other)
        {
            socks.Set(0, client);
            if (byName)
                named.Set(7, other);
            else
                socks.Set(1, other);
            client.Send("hello"u8);

            Assert.Equal("hello", Received(other));
            Assert.Equal("", Received(server));
        }
    }

    [KernelTheory(ProgType = BpfProgType.SkSkb)]
    [InlineData("Relay", false)]
    [InlineData("RelayByName", true)]
    public void A_verdict_program_hands_what_a_socket_receives_to_another(string program, bool byName)
    {
        using var obj = Load("SocketMapHelpers");
        var socks = obj.Maps["socks"].AsSockMap<uint>();
        var named = obj.Maps["named"].AsSockMap<ulong>();
        using var verdict = obj.Programs[program].AttachSockMap(socks.Handle);
        var (client, server) = Connection();
        var (otherClient, other) = Connection();
        using (client)
        using (server)
        using (otherClient)
        using (other)
        {
            if (byName)
                named.Set(7, other);
            else
                socks.Set(1, other);
            socks.Set(0, server);
            client.Send("hello"u8);

            Assert.Equal("hello", Received(other));
        }
    }

    [KernelFact(ProgType = BpfProgType.SkReuseport, MinKernel = "5.15")]
    public void A_reuseport_program_picks_the_socket_of_its_array()
    {
        using var obj = Load("ReuseportHelpers");
        using var first = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };
        using var second = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };
        first.SetRawSocketOption(1, 15, [1, 0, 0, 0]); // SOL_SOCKET, SO_REUSEPORT
        second.SetRawSocketOption(1, 15, [1, 0, 0, 0]);
        first.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        second.Bind(first.LocalEndPoint!);
        obj.Maps["workers"].AsSockMap<uint>().Set(1, second);
        using var attachment = obj.Programs["Pick"].AttachSocket(first);

        // From several ports, which the kernel's own choice would spread over both sockets.
        for (var i = 0; i < 8; i++)
        {
            using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            sender.SendTo("x"u8, first.LocalEndPoint!);
            Assert.Equal("x", Received(second));
        }
    }

    [KernelFact(ProgType = BpfProgType.CgroupSkb, MinKernel = "5.15", Cgroup2 = true)]
    public void A_cgroup_program_counts_in_its_cgroups_storage()
    {
        using var obj = Load("CgroupStorageCounts");
        using var cgroup = TestCgroup.Create();
        using var count = obj.Programs["Count"].AttachCgroup(cgroup.Path);
        using var receiver = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var sender = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));
        for (var i = 0; i < 3; i++)
            sender.SendTo("x"u8, receiver.LocalEndPoint!);

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(3ul, seen[0u]);
        Assert.Equal(3ul, seen[1u]);
    }

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true, MinKernel = "5.15")]
    public void An_LSM_program_counts_in_a_files_inode_storage()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("InodeChecks"), new BpfLoadOptions
        {
            Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)ProbeThread.CommLow, ["ExpectedHigh"] = (long)ProbeThread.CommHigh },
        });
        var file = Path.GetTempFileName();
        try
        {
            using var attachment = new LsmProgram(obj.Programs["OnPermission"]).Attach();
            ProbeThread.Run(() =>
            {
                for (var i = 0; i < 3; i++)
                    File.ReadAllBytes(file);
            });

            // What the storage of the file's inode counted: every open of the three.
            var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
            Assert.True(seen[0u] >= 3, $"{seen[0u]} checks of 3 opens");
        }
        finally
        {
            File.Delete(file);
        }
    }
}
