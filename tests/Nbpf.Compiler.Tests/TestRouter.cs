using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Maps;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A router in a network namespace of its own, with the programs of <c>RouteAndRedirect</c> loaded: the test sends frames into <c>in1</c>, they arrive on
/// <c>in0</c>, where a program is attached, and the test adds the interfaces and routes it needs beyond those.
/// </summary>
internal sealed class TestRouter : IDisposable
{
    /// <summary>The MAC address of the frames' sender, <c>in1</c>, and of where they arrive, <c>in0</c>.</summary>
    public static readonly byte[] SenderMac = Mac(1), InMac = Mac(2);

    private static readonly Lazy<byte[]> Compiled = new(() => ObjectWriterTests.WriteObject("RouteAndRedirect"));

    private readonly TestPacketSocket _sender;
    private readonly List<IDisposable> _attachments = [];

    /// <param name="linkLocal">Without, no interface has an IPv6 address until the test gives one: loopback is down, and veths make no link-local one.</param>
    public TestRouter(bool linkLocal = true)
    {
        Namespace = new TestNetworkNamespace();
        if (!linkLocal)
            Namespace.Sysctl("net/ipv6/conf/default/addr_gen_mode", "1");
        _sender = Namespace.Run(() =>
        {
            TestNetlink.AddVeth("in0", InMac, "in1", SenderMac);
            TestNetlink.WaitRunning("in0", "in1");
            return new TestPacketSocket(TestNetlink.Index("in1"));
        });
        Object = BpfObject.Load(Compiled.Value);
        Request = Object.Maps["request"].AsTyped<uint, RouteRequest>();
        Report = Object.Maps["report"].AsTyped<uint, RouteReport>();
    }

    public static byte[] Mac(byte last) => [0x02, 0, 0, 0, 0, last];

    public TestNetworkNamespace Namespace { get; }

    public BpfObject Object { get; }

    public BpfMap<uint, RouteRequest> Request { get; }

    public BpfMap<uint, RouteReport> Report { get; }

    /// <summary>How many of the test's packets the <c>Leaving</c> program saw go out.</summary>
    public ulong Left => Object.Maps["left"].AsTyped<uint, ulong>()[0u];

    public uint Index(string name) => Namespace.Run(() => (uint)TestNetlink.Index(name));

    /// <summary>Adds a veth pair that carries traffic, its second end in <paramref name="peerNamespace"/> if one is given.</summary>
    public void AddVeth(string name, byte[] mac, string peer, byte[] peerMac, TestNetworkNamespace? peerNamespace = null)
    {
        Namespace.Run(() =>
        {
            TestNetlink.AddVeth(name, mac, peer, peerMac, peerNamespace);
            TestNetlink.WaitRunning(name);
        });
        (peerNamespace ?? Namespace).Run(() => TestNetlink.WaitRunning(peer));
    }

    /// <summary>Attaches a tc program; disposing detaches it.</summary>
    public IDisposable Attach(string program, string device, TcAttachType direction = TcAttachType.Ingress) =>
        Keep(Namespace.Run(() => Object.Programs[program].AttachTc(TestNetlink.Index(device), direction)));

    public IDisposable AttachXdp(string program, string device) =>
        Keep(Namespace.Run(() => Object.Programs[program].AttachXdp(TestNetlink.Index(device))));

    /// <summary>Attaches a lightweight tunnel program to a route of its own.</summary>
    public IDisposable AttachLwtRoute(BpfProgram program, string destination, string device, string gateway) =>
        Keep(Namespace.Run(() => program.AttachLwtRoute(IPNetwork.Parse(destination), device, IPAddress.Parse(gateway))));

    public void Send(byte[] frame) => _sender.Send(frame);

    /// <summary>
    /// Asks the attached program for <paramref name="request"/> with <paramref name="frame"/>, and gives what it reported. The frame is sent again only while
    /// the program has seen nothing.
    /// </summary>
    public RouteReport Ask(RouteRequest request, byte[] frame)
    {
        Request[0u] = request;
        Report[0u] = default;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            Send(frame);
            for (var waited = Stopwatch.StartNew(); waited.Elapsed < TimeSpan.FromMilliseconds(500); Thread.Sleep(5))
            {
                var report = Report[0u];
                if (report.Seen != 0)
                    return report;
            }
        }

        throw new TimeoutException("The program saw none of the frames sent to it.");
    }

    public void Dispose()
    {
        // Each detaches in the namespace, where netlink finds its interface. The interfaces and routes go with the namespace.
        _attachments.ForEach(a => a.Dispose());
        _sender.Dispose();
        Object.Dispose();
        Namespace.Dispose();
    }

    private IDisposable Keep(IDisposable attachment)
    {
        var kept = new Attachment(this, attachment);
        _attachments.Add(kept);
        return kept;
    }

    private sealed class Attachment(TestRouter router, IDisposable inner) : IDisposable
    {
        private IDisposable? _inner = inner;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _inner, null) is { } attached)
                router.Namespace.Run(attached.Dispose);
        }
    }
}

/// <summary>The frames the programs of <c>RouteAndRedirect</c> take for the test's: UDP to their port, IPv4 or IPv6 by the addresses.</summary>
internal static class TestFrame
{
    private const int Ethernet = 14;

    /// <summary>A frame whose payload carries <paramref name="tag"/>, so that one is told from another.</summary>
    /// <param name="length">The length of the IP packet; 0 for as short as it gets.</param>
    public static byte[] Udp(byte[] destinationMac, string source, string destination, byte tag = 0, int length = 0)
    {
        var (from, to) = (IPAddress.Parse(source), IPAddress.Parse(destination));
        var v4 = from.AddressFamily == AddressFamily.InterNetwork;
        var header = v4 ? 20 : 40;
        var payload = length == 0 ? 8 : length - header - 8;
        var frame = new byte[Ethernet + header + 8 + payload];
        destinationMac.CopyTo(frame, 0);
        TestRouter.SenderMac.CopyTo(frame, 6);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), (ushort)(v4 ? 0x0800 : 0x86DD));

        var ip = frame.AsSpan(Ethernet, header);
        var udp = frame.AsSpan(Ethernet + header);
        if (v4)
        {
            ip[0] = 0x45;
            BinaryPrimitives.WriteUInt16BigEndian(ip[2..], (ushort)(header + udp.Length));
            ip[8] = 64;
            ip[9] = 17;
            from.GetAddressBytes().CopyTo(ip[12..]);
            to.GetAddressBytes().CopyTo(ip[16..]);
            BinaryPrimitives.WriteUInt16BigEndian(ip[10..], Checksum(ip, 0));
        }
        else
        {
            ip[0] = 0x60;
            BinaryPrimitives.WriteUInt16BigEndian(ip[4..], (ushort)udp.Length);
            ip[6] = 17;
            ip[7] = 64;
            from.GetAddressBytes().CopyTo(ip[8..]);
            to.GetAddressBytes().CopyTo(ip[24..]);
        }

        BinaryPrimitives.WriteUInt16BigEndian(udp, 40000);
        BinaryPrimitives.WriteUInt16BigEndian(udp[2..], RouteAndRedirect.Port);
        BinaryPrimitives.WriteUInt16BigEndian(udp[4..], (ushort)udp.Length);
        "nbpf"u8.CopyTo(udp[8..]);
        udp[12] = tag;

        // The pseudo header: the addresses, the protocol and the length.
        var sum = Sum(from.GetAddressBytes(), Sum(to.GetAddressBytes(), (uint)(17 + udp.Length)));
        var checksum = Checksum(udp, sum);
        BinaryPrimitives.WriteUInt16BigEndian(udp[6..], checksum == 0 ? (ushort)0xFFFF : checksum);
        return frame;
    }

    /// <summary>The first of the frames queued on <paramref name="socket"/> that carries <paramref name="tag"/>, waiting for it.</summary>
    public static byte[]? Receive(TestPacketSocket socket, byte tag, TimeSpan? timeout = null)
    {
        var waited = Stopwatch.StartNew();
        do
        {
            if (socket.Drain().FirstOrDefault(f => Tagged(f, tag)) is { } frame)
                return frame;
            Thread.Sleep(5);
        }
        while (waited.Elapsed < (timeout ?? TimeSpan.FromSeconds(10)));
        return null;
    }

    /// <summary>Nothing with <paramref name="tag"/> arrives: what the kernel was going to do with a frame it has done by now.</summary>
    public static void AssertNone(TestPacketSocket socket, byte tag) => Assert.Null(Receive(socket, tag, TimeSpan.FromMilliseconds(300)));

    private static bool Tagged(byte[] frame, byte tag)
    {
        if (frame.Length < Ethernet)
            return false;
        var type = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12));
        var udp = type == 0x0800 ? Ethernet + 20 : type == 0x86DD ? Ethernet + 40 : int.MaxValue;
        return udp <= frame.Length - 13
            && frame[type == 0x0800 ? Ethernet + 9 : Ethernet + 6] == 17
            && BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(udp + 2)) == RouteAndRedirect.Port
            && frame.AsSpan(udp + 8, 4).SequenceEqual("nbpf"u8)
            && frame[udp + 12] == tag;
    }

    private static uint Sum(ReadOnlySpan<byte> data, uint sum)
    {
        for (var i = 0; i < data.Length; i += 2)
            sum += i + 1 < data.Length ? BinaryPrimitives.ReadUInt16BigEndian(data[i..]) : (uint)(data[i] << 8);
        return sum;
    }

    private static ushort Checksum(ReadOnlySpan<byte> data, uint sum)
    {
        sum = Sum(data, sum);
        while (sum > 0xFFFF)
            sum = (sum & 0xFFFF) + (sum >> 16);
        return (ushort)~sum;
    }
}
