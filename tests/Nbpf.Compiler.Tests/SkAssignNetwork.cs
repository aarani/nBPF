using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.Tests;
using static Nbpf.Core.Native.NetUapi;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A network namespace of its own. A thread enters it for each piece of work and ends with it, so that no thread of the test run, nor one the work
/// might start later, is left inside. What has to be done there is what takes the caller's namespace: making a socket, netlink, <c>/proc/sys/net</c>,
/// attaching to an interface. A socket made there stays there, whichever thread uses it.
/// </summary>
internal sealed class SkAssignNamespace : IDisposable
{
    private const int CLONE_NEWNET = 0x40000000, O_CLOEXEC = 0x80000; // linux/sched.h, asm-generic/fcntl.h

    private SkAssignNamespace(int fd) => Fd = fd;

    /// <summary>What holds the namespace open, and names it to netlink.</summary>
    public int Fd { get; }

    public static SkAssignNamespace Create() => new(OnOwnThread(() =>
    {
        Check(unshare(CLONE_NEWNET), "unshare(CLONE_NEWNET)");
        var fd = open("/proc/thread-self/ns/net", O_CLOEXEC); // O_RDONLY
        Check(fd, "opening the new namespace");
        return fd;
    }));

    public T Run<T>(Func<T> action) => OnOwnThread(() =>
    {
        Check(setns(Fd, CLONE_NEWNET), "setns");
        return action();
    });

    public void Run(Action action) => Run(() =>
    {
        action();
        return true;
    });

    /// <summary>The namespace goes with its last socket, and its interfaces with it.</summary>
    public void Dispose() => _ = close(Fd);

    private static T OnOwnThread<T>(Func<T> action)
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
            throw new InvalidOperationException($"{what} failed with errno {Marshal.GetLastPInvokeError()}.");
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

/// <summary>
/// Two namespaces and a veth pair between them: a client's, and a node's, on whose end of the pair a proxy's tc program runs. The client routes a test
/// network (<c>192.0.2.0/24</c>, <c>2001:db8:1::/64</c>) through the node; the node has no such address on any interface, and takes the network as local
/// with a route on loopback, as <c>ip route add local … dev lo</c> does, which a packet needs to be delivered to the socket it was assigned.
/// </summary>
internal sealed class SkAssignNetwork : IDisposable
{
    /// <summary>The id the node's namespace knows the client's by, which a socket lookup takes.</summary>
    public const int ClientNetnsId = 7;

    public const string NodeDevice = "node0";
    private const string ClientDevice = "client0";
    private const ushort IFLA_NET_NS_FD = 28; // linux/if_link.h
    private const ushort NETNSA_NSID = 1, NETNSA_FD = 3; // linux/net_namespace.h
    private const byte AF_INET = 2, AF_INET6 = 10;
    private const int RtMsgLength = 12;

    private static readonly IPAddress ClientAddress4 = IPAddress.Parse("10.83.0.1"), NodeAddress4 = IPAddress.Parse("10.83.0.2");
    private static readonly IPAddress ClientAddress6 = IPAddress.Parse("fd00:83::1"), NodeAddress6 = IPAddress.Parse("fd00:83::2");
    private static readonly IPNetwork Network4 = IPNetwork.Parse("192.0.2.0/24"), Network6 = IPNetwork.Parse("2001:db8:1::/64");

    private SkAssignNetwork(SkAssignNamespace client, SkAssignNamespace node) => (Client, Node) = (client, node);

    public SkAssignNamespace Client { get; }
    public SkAssignNamespace Node { get; }

    /// <summary>An address of the test network, which nothing has.</summary>
    public static IPAddress Unowned(AddressFamily family) => IPAddress.Parse(family == AddressFamily.InterNetwork ? "192.0.2.1" : "2001:db8:1::1");

    public static SkAssignNetwork Create()
    {
        var client = SkAssignNamespace.Create();
        SkAssignNamespace? node = null;
        try
        {
            node = SkAssignNamespace.Create();
            client.Run(EnableLoopback);
            node.Run(() =>
            {
                EnableLoopback();
                NameNamespace(client.Fd, ClientNetnsId);
                CreatePair(client.Fd);
                Configure(NodeDevice, NodeAddress4, NodeAddress6);
                LocalRoute(Network4);
                LocalRoute(Network6);
            });
            client.Run(() =>
            {
                var index = Configure(ClientDevice, ClientAddress4, ClientAddress6);
                GatewayRoute(Network4, NodeAddress4, index);
                GatewayRoute(Network6, NodeAddress6, index);
            });
            return new SkAssignNetwork(client, node);
        }
        catch
        {
            node?.Dispose();
            client.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Node.Dispose();
        Client.Dispose();
    }

    private static void EnableLoopback()
    {
        foreach (var name in new[] { "all", "default", "lo" })
            TestRoutes.EnableIpv6(name);
        SetUp(NetworkInterfaces.IndexOf("lo"));
    }

    private static int Configure(string device, IPAddress address4, IPAddress address6)
    {
        var index = NetworkInterfaces.IndexOf(device);
        TestRoutes.EnableIpv6(device);
        SetUp(index);
        TestRoutes.AddAddress(index, address4, 24);
        TestRoutes.AddAddress(index, address6, 64);
        return index;
    }

    /// <summary>RTM_NEWNSID: the id this namespace gives the one of <paramref name="fd"/>.</summary>
    private static void NameNamespace(int fd, int id)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_NEWNSID, NLM_F_REQUEST | NLM_F_ACK, sequence);
        request.Reserve(1); // struct rtgenmsg: the family, unspecified
        request.AddUInt32(NETNSA_NSID, (uint)id);
        request.AddUInt32(NETNSA_FD, (uint)fd);
        Send(request, sequence, "RTM_NEWNSID");
    }

    /// <summary>A veth pair with one end here and the other in the namespace of <paramref name="peerNetns"/>.</summary>
    private static void CreatePair(int peerNetns)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_NEWLINK, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        request.Reserve(RtNetlink.IfInfoMsgLength);
        request.AddString(TestVethPair.IFLA_IFNAME, NodeDevice);
        var linkInfo = request.BeginNested(TestVethPair.IFLA_LINKINFO);
        request.AddString(TestVethPair.IFLA_INFO_KIND, "veth");
        var data = request.BeginNested(TestVethPair.IFLA_INFO_DATA);
        var peer = request.BeginNested(TestVethPair.VETH_INFO_PEER);
        request.Reserve(RtNetlink.IfInfoMsgLength); // the peer's ifinfomsg
        request.AddString(TestVethPair.IFLA_IFNAME, ClientDevice);
        request.AddUInt32(IFLA_NET_NS_FD, (uint)peerNetns);
        request.EndNested(peer);
        request.EndNested(data);
        request.EndNested(linkInfo);
        Send(request, sequence, "RTM_NEWLINK (veth)");
    }

    private static void SetUp(int index)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_SETLINK, NLM_F_REQUEST | NLM_F_ACK, sequence);
        var ifinfo = request.Reserve(RtNetlink.IfInfoMsgLength);
        BinaryPrimitives.WriteInt32LittleEndian(ifinfo[4..], index);
        BinaryPrimitives.WriteUInt32LittleEndian(ifinfo[8..], TestVethPair.IFF_UP);
        BinaryPrimitives.WriteUInt32LittleEndian(ifinfo[12..], TestVethPair.IFF_UP); // the flags that change
        Send(request, sequence, $"bringing interface {index} up");
    }

    private static void LocalRoute(IPNetwork destination) =>
        Route(destination, RT_TABLE_LOCAL, RT_SCOPE_HOST, RTN_LOCAL, NetworkInterfaces.IndexOf("lo"), gateway: null);

    private static void GatewayRoute(IPNetwork destination, IPAddress gateway, int index) =>
        Route(destination, RT_TABLE_MAIN, RT_SCOPE_UNIVERSE, RTN_UNICAST, index, gateway);

    private static void Route(IPNetwork destination, byte table, byte scope, byte type, int index, IPAddress? gateway)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_NEWROUTE, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        var message = request.Reserve(RtMsgLength); // struct rtmsg
        message[0] = destination.BaseAddress.AddressFamily == AddressFamily.InterNetwork ? AF_INET : AF_INET6;
        message[1] = (byte)destination.PrefixLength;
        message[4] = table;
        message[5] = RTPROT_BOOT;
        message[6] = scope;
        message[7] = type;
        request.AddAttribute(RTA_DST, destination.BaseAddress.GetAddressBytes());
        request.AddUInt32(RTA_OIF, (uint)index);
        if (gateway is not null)
            request.AddAttribute(RTA_GATEWAY, gateway.GetAddressBytes());
        Send(request, sequence, $"a route to {destination}");
    }

    private static void Send(NetlinkMessageBuilder request, uint sequence, string what)
    {
        var (ack, _) = RtNetlink.Request(request.Build(), sequence, what);
        if (ack.Errno != 0)
            throw new BpfException($"{what} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}."), ack.Errno);
    }
}
