using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The helpers only some program types may call, from C#, in a real kernel: what each did is read from the sockets, the sysctls and the maps.</summary>
[Collection(TestCgroup.Collection)]
public class KernelProgramHelperTests
{
    private static BpfObject Load(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name));

    private static long Seen(BpfObject obj, uint slot) => obj.Maps["seen"].AsTyped<uint, long>()[slot];

    private static Socket Tcp() => new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

    private static Socket Listener()
    {
        var socket = Tcp();
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        socket.Listen();
        return socket;
    }

    [KernelFact(ProgType = BpfProgType.CgroupSockAddr, MinKernel = "5.15")]
    public void A_connect_program_binds_the_socket_and_sets_and_reads_its_options()
    {
        using var obj = Load("CgroupHelpers");
        using var cgroup = TestCgroup.Create();
        using var connect = obj.Programs["Connect"].AttachCgroup(cgroup.Path);
        using var listener = Listener();
        using var client = cgroup.Inside(Tcp);
        client.Connect(listener.LocalEndPoint!);

        Assert.Equal(0, Seen(obj, 0));
        Assert.Equal(IPAddress.Parse("127.0.0.2"), ((IPEndPoint)client.LocalEndPoint!).Address);
        Assert.Equal(0, Seen(obj, 1));
        Assert.Equal(0, Seen(obj, 2));
        Assert.Equal(5, Seen(obj, 3));
    }

    [KernelFact(ProgType = BpfProgType.SockOps, MinKernel = "5.15", Cgroup2 = true)]
    public void A_sockops_program_sets_and_reads_its_connections_options()
    {
        using var obj = Load("SocketOptionHelpers");
        using var cgroup = TestCgroup.Create();
        using var prioritize = obj.Programs["Prioritize"].AttachCgroup(cgroup.Path);
        using var listener = Listener();
        using var client = cgroup.Inside(Tcp);
        client.Connect(listener.LocalEndPoint!);

        Assert.Equal([0L, 0L, 4L], new[] { Seen(obj, 0), Seen(obj, 1), Seen(obj, 2) });
        Assert.Equal(4, Priority(client));
    }

    [KernelFact(ProgType = BpfProgType.CgroupSockopt, MinKernel = "5.15", Cgroup2 = true)] // the helpers came to cgroup/setsockopt in 5.15
    public void A_setsockopt_program_sets_and_reads_options_of_the_callers_socket()
    {
        using var obj = Load("SocketOptionHelpers");
        using var cgroup = TestCgroup.Create();
        using var keepalive = obj.Programs["OnKeepalive"].AttachCgroup(cgroup.Path);
        using var socket = cgroup.Inside(Tcp);
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);

        Assert.Equal([0L, 0L, 6L], new[] { Seen(obj, 3), Seen(obj, 4), Seen(obj, 5) });
        Assert.Equal(6, Priority(socket));
    }

    /// <summary>SO_PRIORITY of a socket, as getsockopt gives it.</summary>
    private static int Priority(Socket socket)
    {
        var value = new byte[sizeof(int)];
        Assert.Equal(sizeof(int), socket.GetRawSocketOption(Nbpf.Kernel.SockOptLevel.Socket, Nbpf.Kernel.SocketOption.Priority, value));
        return BinaryPrimitives.ReadInt32LittleEndian(value);
    }

    [KernelFact(ProgType = BpfProgType.CgroupSysctl, MinKernel = "5.15")]
    public void A_sysctl_program_reads_the_name_and_value_and_replaces_what_is_written()
    {
        using var obj = Load("CgroupHelpers");
        using var cgroup = TestCgroup.Create();
        using var sysctl = obj.Programs["Sysctl"].AttachCgroup(cgroup.Path);
        const string setting = "/proc/sys/kernel/printk_ratelimit";
        var before = File.ReadAllText(setting);
        try
        {
            cgroup.Inside(() =>
            {
                File.WriteAllText(setting, "3");
                return true;
            });

            if (!MayDropTheNewSysctlValue(Environment.OSVersion.Version))
                Assert.Equal("7", File.ReadAllText(setting).Trim());
            Assert.Equal("printk_ratelimit".Length, Seen(obj, 4));
            Assert.Equal(before.Length, Seen(obj, 5));
            Assert.Equal(1, Seen(obj, 6));
            Assert.Equal(0, Seen(obj, 7));
        }
        finally
        {
            File.WriteAllText(setting, before);
        }
    }

    /// <summary>
    /// Whether the kernel may take a sysctl program's new value and then drop it: from Linux 5.18, where a program's answer became 0 or an error, until
    /// commit 2566c3b24219 ("bpf: Restore sysctl new-value from 1 to 0"), which is in 7.2 and in the stable releases below. A distribution's kernel that
    /// backported it without saying so in its version is only excused the check.
    /// </summary>
    private static bool MayDropTheNewSysctlValue(Version kernel)
    {
        if (kernel < new Version(5, 18) || kernel >= new Version(7, 2))
            return false;
        var fixedIn = (kernel.Major, kernel.Minor) switch { (6, 1) => 178, (6, 6) => 145, (6, 12) => 96, (6, 18) => 39, (7, 1) => 4, _ => int.MaxValue };
        return kernel.Build < fixedIn;
    }

    [KernelFact(ProgType = BpfProgType.SockOps, MinKernel = "5.15")]
    public void A_sockops_program_writes_a_TCP_option_that_the_other_end_reads()
    {
        using var obj = Load("SockOpsHelpers");
        using var cgroup = TestCgroup.Create();
        using var options = obj.Programs["Options"].AttachCgroup(cgroup.Path);
        var (listener, client) = cgroup.Inside(() => (Listener(), Tcp()));
        using (listener)
        using (client)
        {
            client.Connect(listener.LocalEndPoint!);
            using var accepted = listener.Accept();
            client.Send([1, 2, 3, 4]);
            Assert.Equal(4, accepted.Receive(new byte[16]));
            Assert.Equal(0x1234, Seen(obj, 0));
        }
    }

    [KernelFact(ProgType = BpfProgType.SkMsg, MinKernel = "5.15")]
    public void The_verifier_takes_the_message_helpers()
    {
        using var obj = Load("MessageHelpers");
        Assert.Equal(BpfProgType.SkMsg, obj.Programs["Shape"].Type);
    }

    [KernelFact(ProgType = BpfProgType.LwtXmit, MinKernel = "5.15")]
    public void A_tunnel_program_pushes_a_header_and_has_the_packet_routed_again()
    {
        using var obj = Load("TunnelHelpers");
        using var outer = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 2000 };
        outer.Bind(new IPEndPoint(IPAddress.Loopback, 4545));
        using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        using var route = obj.Programs["Encapsulate"].AttachLwtRoute(IPNetwork.Parse("10.214.0.1/32"), "lo");
        sender.SendTo([1, 2, 3, 4], new IPEndPoint(IPAddress.Parse("10.214.0.1"), 9));

        var packet = new byte[128];
        var length = outer.Receive(packet);
        Assert.Equal(0, Seen(obj, 0));
        // What the tunnel's socket receives is the packet as it was sent: IPv4, UDP and the four bytes.
        Assert.Equal(20 + 8 + 4, length);
        Assert.Equal(0x0AD60001u, BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(16)));
    }

    [KernelFact(ProgType = BpfProgType.LircMode2, MinKernel = "5.15", NeedsFile = "/dev/lirc0")] // the kernel's rc-loopback device, which a container has not
    public void A_decoder_reports_keys_and_pointer_moves()
    {
        const string device = "/dev/lirc0";
        using var obj = Load("LircHelpers");
        using var attachment = obj.Programs["Keys"].AttachLirc(device);
        var pulse = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(pulse, 500);
        using (var lirc = new FileStream(device, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 0))
            lirc.Write(pulse);

        for (var i = 0; i < 50 && Seen(obj, 3) == 0; i++)
            Thread.Sleep(20);
        // Each slot holds what the helper answered, plus one: 1 is success.
        Assert.Equal([1L, 1L, 1L], new[] { Seen(obj, 1), Seen(obj, 2), Seen(obj, 3) });
    }
}
