using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The cgroup hooks other than cgroup_skb's, attached to a live throwaway cgroup
/// (<see cref="TestCgroup"/>): cgroup_sock (sock_create, post_bind4), cgroup_sock_addr
/// (bind4, connect4, connect6, sendmsg4, recvmsg4), cgroup_device and cgroup_sysctl.
/// Each program of the cgroup-hooks fixture acts on one thing only and counts it in its
/// own slot (see cgroup-hooks.bpf.c); the same action from outside the cgroup is the
/// control. Each test runs once per mechanism, as <see cref="CgroupAttachTests"/> do.
/// </summary>
[Collection(TestCgroup.Collection)]
public class CgroupHookTests
{
    // Mirror cgroup-hooks.bpf.c.
    private const ushort ConnectFrom = 13141, ConnectTo = 13142;
    private const ushort SendmsgFrom = 13143, SendmsgTo = 13144;
    private const ushort BindDenied = 13145, PostBindDenied = 13146;
    private const ushort RecvmsgFrom = 13147, RecvmsgShown = 13148;
    private const ProtocolType RawProtocol = ProtocolType.Raw; // IPPROTO_RAW
    private const int SockMark = 0x6E425046;
    private const string DomainName = "/proc/sys/kernel/domainname";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly byte[] Payload = [0x6E, 0x42, 0x50, 0x46]; // "nBPF"

    private static readonly byte[] HooksObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "cgroup-hooks.bpf.o"));

    // ---- Pure: hook tables and argument checks -------------------------------------

    [Theory]
    [InlineData("cgroup/sock_create", CgroupAttachType.InetSockCreate)]
    [InlineData("cgroup/sock", CgroupAttachType.InetSockCreate)]
    [InlineData("cgroup/post_bind4", CgroupAttachType.Inet4PostBind)]
    [InlineData("cgroup/post_bind6", CgroupAttachType.Inet6PostBind)]
    [InlineData("cgroup/dev", CgroupAttachType.Device)]
    [InlineData("cgroup/sysctl", CgroupAttachType.Sysctl)]
    [InlineData("cgroup/bind4", CgroupAttachType.Inet4Bind)]
    [InlineData("cgroup/bind6", CgroupAttachType.Inet6Bind)]
    [InlineData("cgroup/connect4", CgroupAttachType.Inet4Connect)]
    [InlineData("cgroup/connect6", CgroupAttachType.Inet6Connect)]
    [InlineData("cgroup/sendmsg4", CgroupAttachType.Udp4Sendmsg)]
    [InlineData("cgroup/sendmsg6", CgroupAttachType.Udp6Sendmsg)]
    [InlineData("cgroup/recvmsg4", CgroupAttachType.Udp4Recvmsg)]
    [InlineData("cgroup/recvmsg6", CgroupAttachType.Udp6Recvmsg)]
    [InlineData("cgroup/getsockopt", CgroupAttachType.Getsockopt)]
    [InlineData("cgroup/setsockopt", CgroupAttachType.Setsockopt)]
    public void Section_name_gives_the_hook(string section, CgroupAttachType expected)
    {
        Assert.Equal(expected, CgroupAttachment.ParseSection(section));
    }

    [Fact]
    public void Every_hook_has_a_section_name_and_a_program_type()
    {
        foreach (var hook in Enum.GetValues<CgroupAttachType>())
        {
            // An lsm_cgroup section names a security hook, so it is a form and not one name in the list.
            if (hook == CgroupAttachType.LsmCgroup)
                Assert.Equal(hook, CgroupAttachment.ParseSection("lsm_cgroup/socket_bind"));
            else
                Assert.Contains(CgroupAttachment.Sections, s => s.AttachType == hook);
            Assert.NotEqual(BpfProgType.Unspec, CgroupAttachment.ProgramTypeFor(hook));
        }
    }

    [Fact]
    public void Hook_values_are_the_kernels_attach_types()
    {
        // enum bpf_attach_type, include/uapi/linux/bpf.h.
        Assert.Equal(2u, (uint)CgroupAttachType.InetSockCreate);
        Assert.Equal(6u, (uint)CgroupAttachType.Device);
        Assert.Equal(10u, (uint)CgroupAttachType.Inet4Connect);
        Assert.Equal(13u, (uint)CgroupAttachType.Inet6PostBind);
        Assert.Equal(18u, (uint)CgroupAttachType.Sysctl);
        Assert.Equal(20u, (uint)CgroupAttachType.Udp6Recvmsg);
        Assert.Equal(43u, (uint)CgroupAttachType.LsmCgroup);
    }

    [Theory]
    [InlineData(BpfProgType.CgroupSkb, CgroupAttachType.Inet4Connect)]
    [InlineData(BpfProgType.CgroupSockAddr, CgroupAttachType.Device)]
    [InlineData(BpfProgType.CgroupSock, CgroupAttachType.Sysctl)]
    [InlineData(BpfProgType.CgroupDevice, CgroupAttachType.InetEgress)]
    public void Program_of_the_wrong_type_for_the_hook_is_refused(BpfProgType type, CgroupAttachType hook)
    {
        var program = new BpfProgram(new BpfProgHandle(), type);

        var ex = Assert.Throws<ArgumentException>(() => program.AttachCgroup("/sys/fs/cgroup", hook));
        Assert.Contains(hook.ToString(), ex.Message);
        Assert.Contains(type.ToString(), ex.Message);
    }

    [Theory]
    [InlineData(BpfProgType.CgroupSockAddr, CgroupAttachType.Inet4Connect, CgroupAttachType.Inet4Bind)]
    [InlineData(BpfProgType.CgroupSock, CgroupAttachType.InetSockCreate, CgroupAttachType.Inet4PostBind)]
    public void Sock_program_is_refused_at_a_hook_other_than_its_own(
        BpfProgType type, CgroupAttachType loadedFor, CgroupAttachType other)
    {
        var program = new BpfProgram(new BpfProgHandle(), type, cgroupAttachType: loadedFor);

        var ex = Assert.Throws<ArgumentException>(() => program.AttachCgroup("/sys/fs/cgroup", other));
        Assert.Contains($"loaded for the {loadedFor} hook", ex.Message);
    }

    [Fact]
    public void Sock_addr_program_needs_its_hook_to_load()
    {
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 1), Asm.Exit()];

        var ex = Assert.Throws<ArgumentException>(() => BpfProgram.Load(BpfProgType.CgroupSockAddr, insns));
        Assert.Contains("LoadCgroup", ex.Message);
    }

    // ---- Loading ---------------------------------------------------------------------

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSockAddr)]
    public void Object_load_records_each_programs_hook()
    {
        using var obj = BpfObject.Load(HooksObject);

        Assert.Equal(CgroupAttachType.InetSockCreate, obj.Programs["deny_raw"].CgroupAttachType);
        Assert.Equal(CgroupAttachType.Inet4Connect, obj.Programs["redirect_connect4"].CgroupAttachType);
        Assert.Equal(BpfProgType.CgroupSockAddr, obj.Programs["redirect_connect4"].Type);
        Assert.Equal(BpfProgType.CgroupDevice, obj.Programs["deny_dev_full"].Type);
        Assert.Equal(BpfProgType.CgroupSysctl, obj.Programs["guard_domainname"].Type);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true)]
    public void Hand_assembled_program_loads_and_attaches_at_its_hook()
    {
        // Allows every connect: nothing in the cgroup notices it.
        ReadOnlySpan<BpfInsn> insns = [Asm.MovImm(Reg.R0, 1), Asm.Exit()];
        using var program = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Connect, insns);
        Assert.Equal(BpfProgType.CgroupSockAddr, program.Type);
        Assert.Equal(CgroupAttachType.Inet4Connect, program.CgroupAttachType);

        using var cgroup = TestCgroup.Create();
        using var attachment = program.AttachCgroup(cgroup.Path);
        Assert.Equal(CgroupAttachType.Inet4Connect, attachment.AttachType);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSock)]
    public void Sock_program_loaded_without_a_hook_is_a_sock_create_one()
    {
        ReadOnlySpan<BpfInsn> insns = [Asm.MovImm(Reg.R0, 1), Asm.Exit()];
        using var program = BpfProgram.Load(BpfProgType.CgroupSock, insns);

        Assert.Equal(CgroupAttachType.InetSockCreate, program.CgroupAttachType);
        Assert.Throws<ArgumentException>(() => program.AttachCgroup("/sys/fs/cgroup", CgroupAttachType.Inet4PostBind));
    }

    // ---- cgroup_sock -----------------------------------------------------------------

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSock, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Sock_create_denies_and_marks_sockets_created_in_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);

        using (var attachment = obj.Programs["deny_raw"].AttachCgroup(cgroup.Path, mechanism))
        {
            Assert.Equal(CgroupAttachType.InetSockCreate, attachment.AttachType);

            var ex = Assert.Throws<SocketException>(() => cgroup.Inside(RawSocket));
            Assert.Equal(SocketError.AccessDenied, ex.SocketErrorCode);
            Assert.Equal(1ul, Hits(obj, 0));

            // Allowed, and the program saw it: it set the mark.
            using (var udp = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)))
                Assert.Equal(SockMark, Mark(udp));

            // Outside the cgroup the hook doesn't run.
            using (RawSocket()) { }
            using (var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                Assert.Equal(0, Mark(udp));
            Assert.Equal(1ul, Hits(obj, 0));
        }

        // Detached: the cgroup may create it. Closing the attachment may not finish detaching before close returns, so an attempt
        // can still be denied; each denial ran the program once, which the count has to say.
        int denied = RetryWhileDenied(() => { using (cgroup.Inside(RawSocket)) { } });
        Assert.Equal(1ul + (ulong)denied, Hits(obj, 0));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSock, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Post_bind_denies_a_port_to_sockets_of_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);

        using (obj.Programs["deny_post_bind"].AttachCgroup(cgroup.Path, mechanism))
        {
            using (var inside = cgroup.Inside(UdpSocket))
                AssertDenied(() => inside.Bind(Loopback(PostBindDenied)));
            Assert.Equal(1ul, Hits(obj, 1));

            // post_bind runs after the kernel has taken the port. Newer kernels give it
            // back on a denial, but 5.4 leaves it with the denied socket until that
            // socket closes, which is why the socket above is closed first.
            using var outside = UdpSocket();
            FixedPort.Bind(outside, Loopback(PostBindDenied));
        }

        Assert.Equal(1ul, Hits(obj, 1));
    }

    // ---- cgroup_sock_addr --------------------------------------------------------------

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Bind_denies_a_port_to_sockets_of_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);
        using var inside = cgroup.Inside(UdpSocket);

        using (obj.Programs["deny_bind"].AttachCgroup(cgroup.Path, mechanism))
        {
            AssertDenied(() => inside.Bind(Loopback(BindDenied)));
            Assert.Equal(1ul, Hits(obj, 2));

            using var outside = UdpSocket();
            FixedPort.Bind(outside, Loopback(BindDenied));
        }

        // Detached: the cgroup's socket may bind it (the outside one has let go).
        // Closing the attachment may not finish detaching before close returns, so a bind can still be denied; each denial ran the program once.
        int denied = RetryWhileDenied(() => FixedPort.Bind(inside, Loopback(BindDenied)));
        Assert.Equal(1ul + (ulong)denied, Hits(obj, 2));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Connect4_redirects_sockets_of_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);
        using var asked = Receiver(Loopback(ConnectFrom));
        using var redirected = Receiver(Loopback(ConnectTo));

        using (obj.Programs["redirect_connect4"].AttachCgroup(cgroup.Path, mechanism))
        {
            using var inside = cgroup.Inside(UdpSocket);
            inside.Connect(Loopback(ConnectFrom));
            inside.Send(Payload);
            Assert.Equal(Payload, Receive(redirected).Data);
            Assert.Equal(1ul, Hits(obj, 3));

            using var outside = UdpSocket();
            outside.Connect(Loopback(ConnectFrom));
            outside.Send(Payload);
            Assert.Equal(Payload, Receive(asked).Data);
        }

        Assert.Equal(1ul, Hits(obj, 3));
        Assert.Equal(0, asked.Available);
        Assert.Equal(0, redirected.Available);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true, Ipv6Loopback = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Connect6_redirects_sockets_of_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);
        var from = new IPEndPoint(IPAddress.IPv6Loopback, ConnectFrom);
        using var asked = Receiver(from);
        using var redirected = Receiver(new IPEndPoint(IPAddress.IPv6Loopback, ConnectTo));

        using (obj.Programs["redirect_connect6"].AttachCgroup(cgroup.Path, mechanism))
        {
            using var inside = cgroup.Inside(() => UdpSocket(AddressFamily.InterNetworkV6));
            inside.Connect(from);
            inside.Send(Payload);
            Assert.Equal(Payload, Receive(redirected).Data);
            Assert.Equal(1ul, Hits(obj, 4));

            using var outside = UdpSocket(AddressFamily.InterNetworkV6);
            outside.Connect(from);
            outside.Send(Payload);
            Assert.Equal(Payload, Receive(asked).Data);
        }

        Assert.Equal(1ul, Hits(obj, 4));
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Sendmsg4_redirects_datagrams_of_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);
        using var asked = Receiver(Loopback(SendmsgFrom));
        using var redirected = Receiver(Loopback(SendmsgTo));
        using var inside = cgroup.Inside(UdpSocket);
        using var outside = UdpSocket();

        using (obj.Programs["redirect_sendmsg"].AttachCgroup(cgroup.Path, mechanism))
        {
            inside.SendTo(Payload, Loopback(SendmsgFrom));
            Assert.Equal(Payload, Receive(redirected).Data);
            Assert.Equal(1ul, Hits(obj, 5));

            outside.SendTo(Payload, Loopback(SendmsgFrom));
            Assert.Equal(Payload, Receive(asked).Data);
        }

        // Detached: the cgroup's datagram goes where it was sent.
        inside.SendTo(Payload, Loopback(SendmsgFrom));
        Assert.Equal(Payload, Receive(asked).Data);
        Assert.Equal(1ul, Hits(obj, 5));
        Assert.Equal(0, redirected.Available);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSockAddr, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Recvmsg4_rewrites_the_source_receivers_of_the_cgroup_see(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);
        using var sender = UdpSocket();
        FixedPort.Bind(sender, Loopback(RecvmsgFrom));
        using var inside = cgroup.Inside(() => Receiver(Loopback(0)));
        using var outside = Receiver(Loopback(0));

        using (obj.Programs["rewrite_recvmsg"].AttachCgroup(cgroup.Path, mechanism))
        {
            sender.SendTo(Payload, inside.LocalEndPoint!);
            Assert.Equal(RecvmsgShown, Receive(inside).From.Port);
            Assert.Equal(1ul, Hits(obj, 6));

            sender.SendTo(Payload, outside.LocalEndPoint!);
            Assert.Equal(RecvmsgFrom, Receive(outside).From.Port);
        }

        sender.SendTo(Payload, inside.LocalEndPoint!);
        Assert.Equal(RecvmsgFrom, Receive(inside).From.Port);
        Assert.Equal(1ul, Hits(obj, 6));
    }

    // ---- cgroup_device -----------------------------------------------------------------

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupDevice, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Device_program_denies_opening_a_device_from_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);

        using (var attachment = obj.Programs["deny_dev_full"].AttachCgroup(cgroup.Path, mechanism))
        {
            Assert.Equal(CgroupAttachType.Device, attachment.AttachType);

            Assert.Throws<UnauthorizedAccessException>(() => cgroup.Inside(OpenDevFull));
            Assert.Equal(1ul, Hits(obj, 7));

            // Other devices are allowed in the cgroup; /dev/full is allowed outside it.
            using (cgroup.Inside(() => File.OpenRead("/dev/zero"))) { }
            using (OpenDevFull()) { }
            Assert.Equal(1ul, Hits(obj, 7));
        }

        // Detached: the cgroup may open it. Closing the attachment may not finish detaching before close returns, so an open can still
        // be denied; each denial ran the program once, which the count has to say.
        int denied = RetryWhileDenied(() => { using (cgroup.Inside(OpenDevFull)) { } });
        Assert.Equal(1ul + (ulong)denied, Hits(obj, 7));
    }

    // ---- cgroup_sysctl -----------------------------------------------------------------

    [KernelFeatureTheory(ProgType = BpfProgType.CgroupSysctl, Cgroup2 = true)]
    [InlineData(CgroupAttachMechanism.Auto)]
    [InlineData(CgroupAttachMechanism.ProgAttach)]
    public void Sysctl_program_sees_reads_and_denies_writes_from_the_cgroup(CgroupAttachMechanism mechanism)
    {
        using var cgroup = TestCgroup.Create();
        using var obj = BpfObject.Load(HooksObject);
        byte[] current = ReadSysctlOnce();

        using (var attachment = obj.Programs["guard_domainname"].AttachCgroup(cgroup.Path, mechanism))
        {
            Assert.Equal(CgroupAttachType.Sysctl, attachment.AttachType);

            Assert.Equal(current, cgroup.Inside(ReadSysctlOnce));
            Assert.Equal(1ul, Hits(obj, 8));

            // Written back unchanged, so even if it got through nothing would change.
            Assert.Throws<UnauthorizedAccessException>(() => cgroup.Inside(() => WriteSysctlOnce(current))); // EPERM
            Assert.Equal(1ul, Hits(obj, 9));

            // Reads from outside the cgroup aren't seen.
            ReadSysctlOnce();
            Assert.Equal(1ul, Hits(obj, 8));
        }

        cgroup.Inside(ReadSysctlOnce);
        Assert.Equal(1ul, Hits(obj, 8));
    }

    // ---- Helpers -----------------------------------------------------------------------

    private static Socket RawSocket() => new(AddressFamily.InterNetwork, SocketType.Raw, RawProtocol);

    private static Socket UdpSocket() => UdpSocket(AddressFamily.InterNetwork);

    private static Socket UdpSocket(AddressFamily family) => new(family, SocketType.Dgram, ProtocolType.Udp);

    private static IPEndPoint Loopback(ushort port) => new(IPAddress.Loopback, port);

    private static Socket Receiver(IPEndPoint at)
    {
        var socket = UdpSocket(at.AddressFamily);
        socket.ReceiveTimeout = (int)Timeout.TotalMilliseconds;
        FixedPort.Bind(socket, at);
        return socket;
    }

    private static (byte[] Data, IPEndPoint From) Receive(Socket receiver)
    {
        var buffer = new byte[64];
        EndPoint from = new IPEndPoint(
            receiver.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
        int length = receiver.ReceiveFrom(buffer, ref from);
        return (buffer[..length], (IPEndPoint)from);
    }

    /// <summary>
    /// Runs <paramref name="action"/> until it is no longer denied (EPERM) and returns how many times it was. A detached program can
    /// keep denying for a moment: on some kernels closing a link does not finish detaching before close returns (see
    /// <see cref="DetachSettle"/>). Fails if it is still denied after a few seconds.
    /// </summary>
    private static int RetryWhileDenied(Action action)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int denied = 0; ; denied++)
        {
            try
            {
                action();
                return denied;
            }
            catch (Exception e) when (e is UnauthorizedAccessException or SocketException { SocketErrorCode: SocketError.AccessDenied }
                                      && clock.Elapsed < TimeSpan.FromSeconds(5))
            {
                Thread.Sleep(10);
            }
        }
    }

    private static void AssertDenied(Action action)
    {
        var ex = Assert.Throws<SocketException>(action);
        Assert.Equal(SocketError.AccessDenied, ex.SocketErrorCode); // EPERM
    }

    private static int Mark(Socket socket)
    {
        const int SOL_SOCKET = 1, SO_MARK = 36;
        Span<byte> value = stackalloc byte[4];
        socket.GetRawSocketOption(SOL_SOCKET, SO_MARK, value);
        return BitConverter.ToInt32(value);
    }

    private static FileStream OpenDevFull() => new("/dev/full", FileMode.Open, FileAccess.Write);

    // One read(2) and one write(2) apiece, unbuffered: the sysctl hook runs on each call.
    private static byte[] ReadSysctlOnce()
    {
        using var file = new FileStream(DomainName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 0);
        var buffer = new byte[256];
        int length = file.Read(buffer);
        return buffer[..length];
    }

    private static int WriteSysctlOnce(byte[] value)
    {
        using var file = new FileStream(DomainName, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);
        file.Write(value);
        return value.Length;
    }

    private static ulong Hits(BpfObject obj, uint slot) => obj.Maps["hits"].AsTyped<uint, ulong>()[slot];
}
