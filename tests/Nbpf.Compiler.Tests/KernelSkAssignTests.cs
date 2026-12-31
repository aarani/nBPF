using System.Net;
using System.Net.Sockets;
using System.Text;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Verify;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// <c>bpf_sk_assign</c> in a real kernel: a tc ingress program (<c>SkAssignSteering</c>) hands TCP and UDP flows sent to an address nobody has to a
/// proxy's sockets, over a veth pair between two network namespaces (<see cref="SkAssignNetwork"/>), and the ways the helper and the verifier say no.
/// The helper is from Linux 5.7. In an <c>sk_lookup</c> program (<c>SkLookupSteering</c>) it has another form, which selects the listener for a new connection.
/// </summary>
public class KernelSkAssignTests
{
    private const int TlsPort = 443, DnsPort = 53, TcpProxyPort = 15001, UdpProxyPort = 15053; // SkAssignSteering's
    private const long EEXIST = 17, EINVAL = 22, ESOCKTNOSUPPORT = 94, EOPNOTSUPP = 95, ENETUNREACH = 101;
    private const string Kernel = "5.7";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    // ------------------------------------------------------------ steering

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void An_IPv4_TCP_flow_to_an_address_nobody_has_is_accepted_by_the_proxy() => Tcp(AddressFamily.InterNetwork);

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void An_IPv6_TCP_flow_to_an_address_nobody_has_is_accepted_by_the_proxy() => Tcp(AddressFamily.InterNetworkV6);

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void IPv4_datagrams_to_an_address_nobody_has_reach_the_proxy() => Udp(AddressFamily.InterNetwork);

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void IPv6_datagrams_to_an_address_nobody_has_reach_the_proxy() => Udp(AddressFamily.InterNetworkV6);

    private static void Tcp(AddressFamily family)
    {
        using var network = SkAssignNetwork.Create();
        using var obj = Load();
        var original = new IPEndPoint(SkAssignNetwork.Unowned(family), TlsPort);
        using var proxy = Listen(network.Node, Loopback(family));
        Refused(network.Client, original); // with no program, nothing answers there

        using (Attach(network, obj.Programs["Steer"], TcAttachType.Ingress))
        {
            using var client = Connect(network.Client, original);
            using var accepted = Accept(proxy);
            Assert.Equal(original, accepted.LocalEndPoint);
            Assert.Equal(client.LocalEndPoint, accepted.RemoteEndPoint);
            for (var i = 0; i < 3; i++)
            {
                Passes(client, accepted, $"request {i}");
                Passes(accepted, client, $"response {i}");
            }

            Refused(network.Client, new IPEndPoint(original.Address, 8443)); // a port the program leaves alone
        }

        // Detached: the kernel takes the program off when the last copy of the link's descriptor is closed, which is not always when Dispose returns.
        Nbpf.Core.Tests.DetachSettle.Until(() => IsRefused(network.Client, original), "the program still steered the flow");
        var counts = Counts(obj);
        Assert.Equal((0ul, 0L), (counts.Failed, counts.Error));
        Assert.True(counts.ToProxy >= 1, "the SYN was not assigned to the listener");
        // The last ACK of the handshake goes to the request's socket, and what follows to the connection's.
        Assert.True(counts.ToFlow >= 4, $"{counts.ToFlow} segments were assigned to the flow's own socket");
    }

    private static void Udp(AddressFamily family)
    {
        using var network = SkAssignNetwork.Create();
        using var obj = Load();
        var original = new IPEndPoint(SkAssignNetwork.Unowned(family), DnsPort);
        using var proxy = network.Node.Run(() =>
        {
            var socket = new Socket(family, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = (int)Timeout.TotalMilliseconds };
            socket.SetSocketOption(family == AddressFamily.InterNetwork ? SocketOptionLevel.IP : SocketOptionLevel.IPv6, SocketOptionName.PacketInformation, true);
            socket.Bind(new IPEndPoint(Loopback(family), UdpProxyPort));
            return socket;
        });
        RefusedDatagram(network.Client, original);

        using (Attach(network, obj.Programs["Steer"], TcAttachType.Ingress))
        {
            using var client = Datagram(network.Client, original);
            client.Send("query"u8);
            var buffer = new byte[64];
            var flags = SocketFlags.None;
            EndPoint from = new IPEndPoint(family == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0);
            var length = proxy.ReceiveMessageFrom(buffer, 0, buffer.Length, ref flags, ref from, out var sentTo);
            Assert.Equal("query", Encoding.ASCII.GetString(buffer, 0, length));
            Assert.Equal(client.LocalEndPoint, from);
            Assert.Equal(original.Address, sentTo.Address);

            // The proxy answers from the address the client sent to, on a socket of its own for the flow, which takes what follows.
            using var flow = Transparent(network.Node, original, from);
            Passes(flow, client, "answer");
            for (var i = 0; i < 3; i++)
            {
                Passes(client, flow, $"query {i}");
                Passes(flow, client, $"answer {i}");
            }

            Assert.False(proxy.Poll(TimeSpan.Zero, SelectMode.SelectRead), "a later datagram of the flow reached the proxy's socket too");
            RefusedDatagram(network.Client, new IPEndPoint(original.Address, 5353)); // a port the program leaves alone
        }

        var counts = Counts(obj);
        Assert.Equal((0ul, 0L), (counts.Failed, counts.Error));
        Assert.Equal(1ul, counts.ToProxy);
        Assert.Equal(3ul, counts.ToFlow);
    }

    // ------------------------------------------------------------ selecting a socket in sk_lookup

    [KernelFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.15")]
    public void An_sk_lookup_program_selects_the_listener_for_an_IPv4_port_nobody_listens_on() => Select(AddressFamily.InterNetwork);

    [KernelFact(ProgType = BpfProgType.SkLookup, MinKernel = "5.15")]
    public void An_sk_lookup_program_selects_the_listener_for_an_IPv6_port_nobody_listens_on() => Select(AddressFamily.InterNetworkV6);

    private static void Select(AddressFamily family)
    {
        using var network = SkAssignNetwork.Create();
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("SkLookupSteering"));
        using var proxy = Listen(network.Node, Loopback(family));
        obj.Maps["listeners"].AsSockMap<uint>().Set(0u, proxy);
        var answers = obj.Maps["answers"].AsTyped<uint, SelectAnswers>();
        var original = new IPEndPoint(SkAssignNetwork.Unowned(family), TlsPort);
        Refused(network.Client, original); // with no program, nothing answers there

        // The thread's namespace, the node's: /proc/self's is the process's.
        using var link = network.Node.Run(() => obj.Programs["Steer"].AttachSkLookup("/proc/thread-self/ns/net"));
        using var client = Connect(network.Client, original);
        using var accepted = Accept(proxy);
        Assert.Equal(original, accepted.LocalEndPoint);
        Assert.Equal(client.LocalEndPoint, accepted.RemoteEndPoint);
        Passes(client, accepted, "request");
        Passes(accepted, client, "response");
        var steered = answers[0u];
        Assert.Equal((0L, -EEXIST, 0L), (steered.First, steered.Again, steered.Replaced));

        // There the program selects the listener and takes the selection back, so the kernel's own lookup finds nothing.
        Refused(network.Client, new IPEndPoint(original.Address, 8443));
        var cleared = answers[0u];
        Assert.Equal((0L, 1ul), (cleared.Cleared, cleared.LeftNone));
    }

    // ------------------------------------------------------------ what the helper answers when it will not

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void Flags_of_the_sk_lookup_helper_are_not_accepted() => NotAssigned("SteerWithFlags", TcAttachType.Ingress, -EINVAL, failures: 2);

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void A_socket_cannot_be_assigned_on_egress() => NotAssigned("AssignOnEgress", TcAttachType.Egress, -EOPNOTSUPP, failures: 1);

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void A_socket_of_another_network_namespace_is_not_assigned() =>
        NotAssigned("SteerToOtherNamespace", TcAttachType.Ingress, -ENETUNREACH, failures: 1, proxyInClient: true);

    /// <summary>A listener of a reuseport group was refused until Linux 6.6, which assigns it.</summary>
    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void A_reuseport_listener_is_assigned_from_Linux_6_6()
    {
        if (Environment.OSVersion.Version < new Version(6, 6))
        {
            NotAssigned("Steer", TcAttachType.Ingress, -ESOCKTNOSUPPORT, failures: 1, reusePort: true);
            return;
        }

        using var network = SkAssignNetwork.Create();
        using var obj = Load();
        var original = new IPEndPoint(SkAssignNetwork.Unowned(AddressFamily.InterNetwork), TlsPort);
        using var proxy = Listen(network.Node, IPAddress.Loopback, reusePort: true);
        using var attachment = Attach(network, obj.Programs["Steer"], TcAttachType.Ingress);
        using var client = Connect(network.Client, original);
        using var accepted = Accept(proxy);

        Assert.Equal(original, accepted.LocalEndPoint);
        Passes(client, accepted, "request");
        Assert.Equal(0ul, Counts(obj).Failed);
    }

    /// <summary>
    /// The program tries to assign a proxy's listener and the helper answers <paramref name="error"/> each time; the packet goes on as it would have,
    /// and is refused since nothing listens where it was sent.
    /// </summary>
    private static void NotAssigned(string program, TcAttachType hook, long error, ulong failures, bool proxyInClient = false, bool reusePort = false)
    {
        using var network = SkAssignNetwork.Create();
        using var obj = Load();
        using var proxy = Listen(proxyInClient ? network.Client : network.Node, IPAddress.Loopback, reusePort);
        using (Attach(network, obj.Programs[program], hook))
            Refused(network.Client, new IPEndPoint(SkAssignNetwork.Unowned(AddressFamily.InterNetwork), TlsPort));

        var counts = Counts(obj);
        Assert.Equal((0ul, 0ul), (counts.ToProxy, counts.ToFlow));
        Assert.True(counts.Failed >= failures, $"the helper was refused {counts.Failed} times");
        Assert.Equal(error, counts.Error);
    }

    // ------------------------------------------------------------ what the compiler or the verifier refuses

    [Theory]
    [InlineData("SkAssignSteering")]
    [InlineData("SkLookupSteering")]
    public void The_steering_programs_compile(string name) => Assert.NotEmpty(ObjectWriterTests.WriteObject(name));

    [Theory]
    [InlineData("SkAssignUnchecked", "NBPF1001")]
    [InlineData("SkAssignFromCgroup", "NBPF5002")]
    [InlineData("SkLookupAssignUnchecked", "NBPF1001")]
    public void Misuse_the_compiler_sees_is_reported_at_its_line(string type, string code)
    {
        var (exit, error) = Run("asm", NegativePath, "--type", type);

        Assert.Equal(1, exit);
        var line = MarkedLine(type switch { "SkAssignFromCgroup" => "verifier NBPF7002", "SkLookupAssignUnchecked" => code + ", sk_lookup", _ => code });
        Assert.Matches($@"SkAssignMisuse\.cs\({line},\d+\): error {code}: ", error);
    }

    [Theory]
    [InlineData("bpf_skc_lookup_tcp#99", "this socket is looked up here")]
    [InlineData("bpf_sk_lookup_udp#85", "this socket is looked up here")]
    [InlineData("bpf_ringbuf_reserve#131", "this ring buffer record is reserved here")]
    [InlineData("bpf_task_acquire#1234", "what is acquired here")]
    public void An_unreleased_reference_is_explained_by_what_took_it(string call, string words)
    {
        var log = $"4: (85) call {call}\n6: (95) exit\nUnreleased reference id=2 alloc_insn=4\nprocessed 6 insns (limit 1000000)\n";

        var advice = VerifierAdvice.Explain(VerifierLog.Parse(log), new AdviceContext("tc", "GPL", null));

        Assert.Equal((DiagnosticCodes.VerifierReference, 4), (advice.Code, advice.Insn));
        Assert.Contains(words, advice.Message);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = Kernel)]
    public void A_socket_that_is_not_released_is_refused_and_reported_at_the_lookup()
    {
        var (exit, error) = Run("verify", NegativePath, "--type", "SkAssignUnreleased");

        Assert.Equal(1, exit);
        Assert.Matches($@"SkAssignMisuse\.cs\({MarkedLine("verifier NBPF7007")},\d+\): error NBPF7007: this socket is looked up here", error);
    }

    [KernelFact(ProgType = BpfProgType.CgroupSkb, MinKernel = Kernel)]
    public void The_kernel_refuses_the_helper_in_a_cgroup_program()
    {
        // The compiler refuses this itself; with its check off the kernel is the one to say it.
        var (exit, error) = Run("verify", NegativePath, "--type", "SkAssignFromCgroup", "--no-helper-check");

        Assert.Equal(1, exit);
        Assert.Matches($@"SkAssignMisuse\.cs\({MarkedLine("verifier NBPF7002")},\d+\): error NBPF7002: 'bpf_sk_assign'", error);
    }

    private static (int Code, string Error) Run(params string[] args)
    {
        var error = new StringWriter();
        var code = Cli.Run(args, new StringWriter(), error);
        return (code, error.ToString());
    }

    /// <summary>The line of SkAssignMisuse.cs that ends in <c>// </c><paramref name="marker"/>.</summary>
    private static int MarkedLine(string marker)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "nBPF.sln")))
            root = root.Parent!;
        var path = Path.Combine(root.FullName, "tests", "Nbpf.Compiler.NegativeFixtures", "SkAssignMisuse.cs");
        return File.ReadAllLines(path).Select((text, i) => (text, line: i + 1)).Single(p => p.text.EndsWith("// " + marker, StringComparison.Ordinal)).line;
    }

    // ------------------------------------------------------------ programs and sockets

    private static BpfObject Load() => BpfObject.Load(ObjectWriterTests.WriteObject("SkAssignSteering"));

    private static SteerCounts Counts(BpfObject obj) => obj.Maps["counts"].AsTyped<uint, SteerCounts>()[0u];

    private static IDisposable Attach(SkAssignNetwork network, BpfProgram program, TcAttachType hook)
    {
        var attachment = network.Node.Run(() => program.AttachTc(SkAssignNetwork.NodeDevice, hook));
        return new Detach(() => network.Node.Run(attachment.Dispose));
    }

    private sealed class Detach(Action detach) : IDisposable
    {
        public void Dispose() => detach();
    }

    private static IPAddress Loopback(AddressFamily family) => family == AddressFamily.InterNetwork ? IPAddress.Loopback : IPAddress.IPv6Loopback;

    private static Socket Listen(SkAssignNamespace netns, IPAddress address, bool reusePort = false) => netns.Run(() =>
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        if (reusePort)
            socket.SetRawSocketOption(SockOptLevel.Socket, Nbpf.Kernel.SocketOption.Reuseport, BitConverter.GetBytes(1));
        socket.Bind(new IPEndPoint(address, TcpProxyPort));
        socket.Listen();
        return socket;
    });

    private static Socket Connect(SkAssignNamespace netns, IPEndPoint to)
    {
        var socket = netns.Run(() => new Socket(to.AddressFamily, SocketType.Stream, ProtocolType.Tcp));
        try
        {
            using var deadline = new CancellationTokenSource(Timeout);
            socket.ConnectAsync(to, deadline.Token).AsTask().GetAwaiter().GetResult();
            socket.ReceiveTimeout = socket.SendTimeout = (int)Timeout.TotalMilliseconds;
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static void Refused(SkAssignNamespace netns, IPEndPoint to)
    {
        var refusal = Assert.ThrowsAny<SocketException>(() => Connect(netns, to).Dispose());
        Assert.Equal(SocketError.ConnectionRefused, refusal.SocketErrorCode);
    }

    /// <summary>Whether a connection is refused; one that is made is closed, and any other failure is the test's.</summary>
    private static bool IsRefused(SkAssignNamespace netns, IPEndPoint to)
    {
        try
        {
            Connect(netns, to).Dispose();
            return false;
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionRefused)
        {
            return true;
        }
    }

    private static Socket Accept(Socket listener)
    {
        Assert.True(listener.Poll(Timeout, SelectMode.SelectRead), "no connection reached the listener");
        var socket = listener.Accept();
        socket.ReceiveTimeout = socket.SendTimeout = (int)Timeout.TotalMilliseconds;
        return socket;
    }

    private static Socket Datagram(SkAssignNamespace netns, IPEndPoint to)
    {
        var socket = netns.Run(() => new Socket(to.AddressFamily, SocketType.Dgram, ProtocolType.Udp));
        socket.ReceiveTimeout = (int)Timeout.TotalMilliseconds;
        socket.Connect(to);
        return socket;
    }

    /// <summary>A transparent proxy's socket for one flow: bound to an address that is not its own, and connected to the client.</summary>
    private static Socket Transparent(SkAssignNamespace netns, IPEndPoint local, EndPoint client) => netns.Run(() =>
    {
        var v4 = local.AddressFamily == AddressFamily.InterNetwork;
        var socket = new Socket(local.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = (int)Timeout.TotalMilliseconds };
        socket.SetRawSocketOption((int)(v4 ? SocketOptionLevel.IP : SocketOptionLevel.IPv6),
            v4 ? IpSocketOption.Transparent : Ipv6SocketOption.Transparent, BitConverter.GetBytes(1));
        socket.Bind(local);
        socket.Connect(client);
        return socket;
    });

    /// <summary>Nothing takes a datagram there, so the sender is told the port is unreachable.</summary>
    private static void RefusedDatagram(SkAssignNamespace netns, IPEndPoint to)
    {
        using var socket = Datagram(netns, to);
        socket.Send("?"u8);
        var refusal = Assert.ThrowsAny<SocketException>(() => socket.Receive(new byte[16]));
        Assert.Equal(SocketError.ConnectionRefused, refusal.SocketErrorCode);
    }

    /// <summary>What one socket sends, the other receives: a segment or a datagram.</summary>
    private static void Passes(Socket from, Socket to, string text)
    {
        var sent = Encoding.ASCII.GetBytes(text);
        Assert.Equal(sent.Length, from.Send(sent));
        var received = new byte[64];
        var length = 0;
        while (length < sent.Length)
        {
            var read = to.Receive(received, length, received.Length - length, SocketFlags.None);
            Assert.NotEqual(0, read);
            length += read;
        }

        Assert.Equal(text, Encoding.ASCII.GetString(received, 0, length));
    }
}
