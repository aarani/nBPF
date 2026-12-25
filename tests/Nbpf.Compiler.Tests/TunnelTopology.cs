using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.Tests;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A network namespace of a test's own. Namespaces are per thread, so what is run in it runs on a thread that enters it and then ends: interfaces are
/// looked up, netlink requests are made, programs are attached and sockets are opened in the namespace (a socket stays in the one it was opened in).
/// It goes, with every device in it, when disposed.
/// </summary>
internal sealed class TunnelNamespace : IDisposable
{
    private const int CLONE_NEWNET = 0x40000000; // linux/sched.h

    private TunnelNamespace(int handle) => Handle = handle;

    /// <summary>A descriptor of the namespace, which netlink takes as IFLA_NET_NS_FD.</summary>
    public int Handle { get; }

    public static TunnelNamespace Create() => new(OnThread(() =>
    {
        Check(unshare(CLONE_NEWNET), "unshare(CLONE_NEWNET)");
        var handle = open("/proc/thread-self/ns/net", 0x80000); // O_RDONLY | O_CLOEXEC
        Check(handle, "opening the new network namespace");
        return handle;
    }));

    public T Run<T>(Func<T> action) => OnThread(() =>
    {
        Check(setns(Handle, CLONE_NEWNET), "setns");
        return action();
    });

    public void Run(Action action) => Run(() =>
    {
        action();
        return 0;
    });

    public void Dispose() => close(Handle);

    // A new thread each time, which ends with the action: no thread that goes on to other work is left in another namespace.
    private static T OnThread<T>(Func<T> action)
    {
        T result = default!;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        });
        thread.Start();
        thread.Join();
        failure?.Throw();
        return result;
    }

    private static void Check(int result, string what)
    {
        if (result < 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            throw new BpfException($"{what} failed with errno {errno}.", errno);
        }
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int unshare(int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int setns(int fd, int type);

    [DllImport("libc", SetLastError = true)]
    private static extern int open(string path, int flags);

    [DllImport("libc")]
    private static extern int close(int fd);
}

/// <summary>One side of a <see cref="TunnelTopology"/>: a namespace, its end of the veth pair and its tunnel device.</summary>
internal sealed record TunnelEnd(TunnelNamespace Namespace, byte Number)
{
    public int Underlay { get; set; }
    public int Tunnel { get; set; }

    public IPAddress Address4 => IPAddress.Parse($"10.9.0.{Number}");
    public IPAddress Address6 => IPAddress.Parse($"fd00:9::{Number}");
    public IPAddress Address(bool ipv6) => ipv6 ? Address6 : Address4;

    /// <summary>Another address of the underlay interface, which a route's lookup does not choose by itself (side 1 has one).</summary>
    public IPAddress SecondAddress(bool ipv6) => IPAddress.Parse(ipv6 ? $"fd00:9::{Number}:2" : $"10.9.0.{Number + 100}");

    /// <summary>The address on the tunnel device: the network the tunnel makes.</summary>
    public IPAddress Overlay => IPAddress.Parse($"10.10.0.{Number}");

    public byte[] UnderlayMac => [0x02, 0, 0, 0, 0x0A, Number];
    public byte[] TunnelMac => [0x02, 0, 0, 0, 0x0B, Number];

    public TestPacketSocket Socket(int interfaceIndex) => Namespace.Run(() => new TestPacketSocket(interfaceIndex));

    /// <summary>Attaches to an interface of this side; disposing detaches, from within the namespace.</summary>
    public IDisposable Attach(BpfProgram program, int interfaceIndex, TcAttachType type)
    {
        var attachment = Namespace.Run(() => program.AttachTc(interfaceIndex, type));
        return new Detach(() => Namespace.Run(attachment.Dispose));
    }

    private sealed class Detach(Action detach) : IDisposable
    {
        public void Dispose() => detach();
    }
}

/// <summary>
/// Two network namespaces joined by a veth pair (the underlay, with IPv4 and IPv6 addresses), and in each a tunnel device in external ("collect
/// metadata") mode, VXLAN or gretap, made over rtnetlink. Nothing of it is in the test process's own namespace.
/// </summary>
internal sealed class TunnelTopology : IDisposable
{
    public const ushort VxlanPort = 4789;

    // linux/if_link.h, linux/if_tunnel.h
    private const ushort IFLA_ADDRESS = 1, IFLA_NET_NS_FD = 28;
    private const ushort IFLA_VXLAN_LEARNING = 7, IFLA_VXLAN_PORT = 15, IFLA_VXLAN_UDP_ZERO_CSUM6_RX = 20, IFLA_VXLAN_COLLECT_METADATA = 25;
    private const ushort IFLA_GRE_COLLECT_METADATA = 18;

    private static readonly ConcurrentDictionary<string, string?> Missing = new();

    private TunnelTopology(TunnelEnd a, TunnelEnd b) => (A, B) = (a, b);

    public TunnelEnd A { get; }
    public TunnelEnd B { get; }

    /// <summary>Why the running kernel cannot make a device of this kind, or null where it can.</summary>
    public static string? SkipReason(string kind) => Missing.GetOrAdd(kind, static kind =>
    {
        const int EPERM = 1, EOPNOTSUPP = 95;
        try
        {
            using var probe = TunnelNamespace.Create();
            probe.Run(() => CreateTunnel(kind, [0x02, 0, 0, 0, 0x0B, 0]));
            return null;
        }
        catch (BpfException e) when (e.Errno is EPERM or EOPNOTSUPP)
        {
            return $"A {kind} device cannot be made here: {e.Message}";
        }
    });

    public static TunnelTopology Create(string kind)
    {
        var first = TunnelNamespace.Create();
        TunnelNamespace? second = null;
        try
        {
            second = TunnelNamespace.Create();
            var topology = new TunnelTopology(new TunnelEnd(first, 1), new TunnelEnd(second, 2));
            first.Run(() => CreateVeth(topology.A, topology.B));
            foreach (var end in new[] { topology.A, topology.B })
                end.Namespace.Run(() => Configure(end, kind));
            return topology;
        }
        catch
        {
            first.Dispose();
            second?.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        A.Namespace.Dispose();
        B.Namespace.Dispose();
    }

    private static void Configure(TunnelEnd end, string kind)
    {
        end.Underlay = NetworkInterfaces.IndexOf("underlay");
        SetUp(end.Underlay);
        TestRoutes.EnableIpv6("underlay");
        TestRoutes.AddAddress(end.Underlay, end.Address4, 24);
        TestRoutes.AddAddress(end.Underlay, end.Address6, 64);
        if (end.Number == 1)
        {
            TestRoutes.AddAddress(end.Underlay, end.SecondAddress(ipv6: false), 24);
            TestRoutes.AddAddress(end.Underlay, end.SecondAddress(ipv6: true), 64);
        }

        CreateTunnel(kind, end.TunnelMac);
        end.Tunnel = NetworkInterfaces.IndexOf("tunnel");
        // The overlay is IPv4: without this the device sends IPv6 discovery of its own through the programs.
        File.WriteAllText("/proc/sys/net/ipv6/conf/tunnel/disable_ipv6", "1");
        SetUp(end.Tunnel);
        TestRoutes.AddAddress(end.Tunnel, end.Overlay, 24);
    }

    /// <summary>A veth pair with one end here, named underlay, and the other, of the same name, in the second namespace.</summary>
    private static void CreateVeth(TunnelEnd here, TunnelEnd there) => NewLink("underlay", here.UnderlayMac, "veth", message =>
    {
        var peer = message.BeginNested(TestVethPair.VETH_INFO_PEER);
        message.Reserve(RtNetlink.IfInfoMsgLength); // the peer's ifinfomsg
        message.AddString(TestVethPair.IFLA_IFNAME, "underlay");
        message.AddAttribute(IFLA_ADDRESS, there.UnderlayMac);
        message.AddUInt32(IFLA_NET_NS_FD, (uint)there.Namespace.Handle);
        message.EndNested(peer);
    });

    private static void CreateTunnel(string kind, byte[] mac) => NewLink("tunnel", mac, kind, message =>
    {
        if (kind == "vxlan")
        {
            Span<byte> port = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(port, VxlanPort);
            message.AddAttribute(IFLA_VXLAN_PORT, port);
            message.AddAttribute(IFLA_VXLAN_COLLECT_METADATA, [1]);
            message.AddAttribute(IFLA_VXLAN_LEARNING, [0]);
            message.AddAttribute(IFLA_VXLAN_UDP_ZERO_CSUM6_RX, [1]); // or a datagram without a checksum is dropped over IPv6
        }
        else
        {
            message.AddAttribute(IFLA_GRE_COLLECT_METADATA, []);
        }
    });

    private static void NewLink(string name, byte[] mac, string kind, Action<NetlinkMessageBuilder> data)
    {
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(
            TestVethPair.RTM_NEWLINK, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | TcNetlink.NLM_F_CREATE | TcNetlink.NLM_F_EXCL, sequence);
        message.Reserve(RtNetlink.IfInfoMsgLength);
        message.AddString(TestVethPair.IFLA_IFNAME, name);
        message.AddAttribute(IFLA_ADDRESS, mac);
        var info = message.BeginNested(TestVethPair.IFLA_LINKINFO);
        message.AddString(TestVethPair.IFLA_INFO_KIND, kind);
        var nested = message.BeginNested(TestVethPair.IFLA_INFO_DATA);
        data(message);
        message.EndNested(nested);
        message.EndNested(info);
        Send(message, sequence, $"creating the {kind} device {name}");
    }

    private static void SetUp(int index)
    {
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RtNetlink.RTM_SETLINK, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK, sequence);
        var info = message.Reserve(RtNetlink.IfInfoMsgLength);
        BinaryPrimitives.WriteInt32LittleEndian(info[4..], index);
        BinaryPrimitives.WriteUInt32LittleEndian(info[8..], TestVethPair.IFF_UP); // flags
        BinaryPrimitives.WriteUInt32LittleEndian(info[12..], TestVethPair.IFF_UP); // which of them change
        Send(message, sequence, $"bringing interface {index} up");
    }

    private static void Send(NetlinkMessageBuilder message, uint sequence, string what)
    {
        var (ack, _) = RtNetlink.Request(message.Build(), sequence, what);
        if (ack.Errno != 0)
            throw new BpfException($"{what} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}."), ack.Errno);
    }
}
