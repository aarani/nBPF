using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core;
using Nbpf.Core.Native;
using static Nbpf.Core.Native.NetUapi;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What `ip link`, `ip route`, `ip rule` and `ip neigh` send, for the tests of routing and redirection. Everything here acts on the calling thread's network
/// namespace, so it runs inside <see cref="TestNetworkNamespace.Run(Action)"/>. Nothing is removed by hand: it goes with the namespace.
/// </summary>
internal static class TestNetlink
{
    // linux/if_link.h, linux/veth.h, linux/if.h, linux/neighbour.h, linux/rtnetlink.h, linux/fib_rules.h
    private const ushort IFLA_ADDRESS = 1, IFLA_IFNAME = 3, IFLA_LINKINFO = 18, IFLA_NET_NS_FD = 28, IFLA_INFO_KIND = 1, IFLA_INFO_DATA = 2, VETH_INFO_PEER = 1;
    private const uint IFF_UP = 1, IFF_RUNNING = 0x40;
    private const ushort NDA_DST = 1, NDA_LLADDR = 2, NUD_PERMANENT = 0x80, RTAX_LOCK = 1, RTAX_MTU = 2;
    private const ushort FRA_DST = 1, FRA_PRIORITY = 6, FRA_FWMARK = 10, FRA_TABLE = 15, FRA_OIFNAME = 17;
    private const byte FR_ACT_TO_TBL = 1, AF_INET = 2, AF_INET6 = 10;

    public static byte Family(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork ? AF_INET : AF_INET6;

    /// <summary>A veth pair with these addresses, the second end in <paramref name="peerNamespace"/> if one is given; this namespace's end is brought up.</summary>
    public static void AddVeth(string name, byte[] mac, string peer, byte[] peerMac, TestNetworkNamespace? peerNamespace = null)
    {
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RTM_NEWLINK, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        message.Reserve(RtNetlink.IfInfoMsgLength);
        message.AddString(IFLA_IFNAME, name);
        message.AddAttribute(IFLA_ADDRESS, mac);
        var linkInfo = message.BeginNested(IFLA_LINKINFO);
        message.AddString(IFLA_INFO_KIND, "veth");
        var data = message.BeginNested(IFLA_INFO_DATA);
        var peerInfo = message.BeginNested(VETH_INFO_PEER);
        message.Reserve(RtNetlink.IfInfoMsgLength);
        message.AddString(IFLA_IFNAME, peer);
        message.AddAttribute(IFLA_ADDRESS, peerMac);
        if (peerNamespace is not null)
            message.AddUInt32(IFLA_NET_NS_FD, (uint)peerNamespace.Descriptor);
        message.EndNested(peerInfo);
        message.EndNested(data);
        message.EndNested(linkInfo);
        Send(message, sequence, $"adding the veth pair {name}/{peer}");

        Up(name);
        if (peerNamespace is null)
            Up(peer);
        else
            peerNamespace.Run(() => Up(peer));
    }

    public static void Up(string name)
    {
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RTM_SETLINK, NLM_F_REQUEST | NLM_F_ACK, sequence);
        var info = message.Reserve(RtNetlink.IfInfoMsgLength);
        BinaryPrimitives.WriteInt32LittleEndian(info[4..], Index(name));
        BinaryPrimitives.WriteUInt32LittleEndian(info[8..], IFF_UP);
        BinaryPrimitives.WriteUInt32LittleEndian(info[12..], IFF_UP);
        Send(message, sequence, $"bringing {name} up");
    }

    public static int Index(string name) => NetworkInterfaces.IndexOf(name);

    /// <summary>
    /// Waits until the interfaces carry traffic. The kernel activates a veth's queue some time after both ends are up, and until then drops what is sent.
    /// </summary>
    public static void WaitRunning(params string[] names)
    {
        foreach (var name in names)
        {
            var waited = Stopwatch.StartNew();
            while (!Running(Index(name)))
            {
                if (waited.Elapsed > TimeSpan.FromSeconds(10))
                    throw new TimeoutException($"{name} is not running.");
                Thread.Sleep(10);
            }
        }
    }

    /// <summary>
    /// A usable address at once (<see cref="Nbpf.Core.Tests.TestRoutes.AddAddress"/> does without duplicate address detection), and one a route lookup
    /// finds to be the machine's own: the kernel adds an IPv6 address's host route from a work item after the request has returned, and until then a lookup
    /// of the address finds the route of its prefix, as for any other host on the link.
    /// </summary>
    public static void AddAddress(string name, string cidr)
    {
        var slash = cidr.IndexOf('/');
        var address = IPAddress.Parse(cidr[..slash]);
        Nbpf.Core.Tests.TestRoutes.AddAddress(Index(name), address, int.Parse(cidr[(slash + 1)..]));
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return;

        // /proc/net/ipv6_route has a line for each route: the destination as 32 hexadecimal digits, then its prefix length in hexadecimal.
        var hostRoute = Convert.ToHexString(address.GetAddressBytes()).ToLowerInvariant() + " 80 ";
        var waited = Stopwatch.StartNew();
        while (!File.ReadLines("/proc/thread-self/net/ipv6_route").Any(line => line.StartsWith(hostRoute, StringComparison.Ordinal)))
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"{address} on {name} has no host route.");
            Thread.Sleep(1);
        }
    }

    /// <summary>
    /// <c>ip route add</c>. A <paramref name="gateway"/> of the other family is <c>via inet6</c>. <paramref name="type"/> is unicast unless said otherwise,
    /// and a blackhole, unreachable or prohibit route has no interface. <paramref name="lockMtu"/> is <c>mtu lock</c>.
    /// </summary>
    public static void AddRoute(string destination, string? device = null, string? gateway = null, byte table = RT_TABLE_MAIN, uint metric = 0,
        byte type = RTN_UNICAST, uint mtu = 0, bool lockMtu = false)
    {
        var network = IPNetwork.Parse(destination);
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RTM_NEWROUTE, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        var route = message.Reserve(12); // struct rtmsg: family, dst_len, src_len, tos, table, protocol, scope, type, flags
        route[0] = Family(network.BaseAddress);
        route[1] = (byte)network.PrefixLength;
        route[4] = table;
        route[5] = RTPROT_BOOT;
        route[6] = type == RTN_UNICAST && gateway is null && route[0] == AF_INET ? RT_SCOPE_LINK : RT_SCOPE_UNIVERSE;
        route[7] = type;
        message.AddAttribute(RTA_DST, network.BaseAddress.GetAddressBytes());
        if (device is not null)
            message.AddUInt32(RTA_OIF, (uint)Index(device));
        if (gateway is not null)
        {
            var next = IPAddress.Parse(gateway);
            if (Family(next) == Family(network.BaseAddress))
                message.AddAttribute(RTA_GATEWAY, next.GetAddressBytes());
            else
            {
                var via = new byte[2 + next.GetAddressBytes().Length]; // struct rtvia: family, address
                BinaryPrimitives.WriteUInt16LittleEndian(via, Family(next));
                next.GetAddressBytes().CopyTo(via, 2);
                message.AddAttribute(RTA_VIA, via);
            }
        }

        if (metric != 0)
            message.AddUInt32(RTA_PRIORITY, metric);
        if (mtu != 0)
        {
            var metrics = message.BeginNested(RTA_METRICS);
            message.AddUInt32(RTAX_MTU, mtu);
            if (lockMtu)
                message.AddUInt32(RTAX_LOCK, 1u << RTAX_MTU);
            message.EndNested(metrics);
        }

        Send(message, sequence, $"adding the route to {destination}");
    }

    /// <summary><c>ip neigh add ... nud permanent</c>: nothing has to answer for the address, and it stays.</summary>
    public static void AddNeighbour(string device, string address, byte[] mac)
    {
        var ip = IPAddress.Parse(address);
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RTM_NEWNEIGH, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        var neighbour = message.Reserve(12); // struct ndmsg: family, pad1, pad2, ifindex, state, flags, type
        neighbour[0] = Family(ip);
        BinaryPrimitives.WriteInt32LittleEndian(neighbour[4..], Index(device));
        BinaryPrimitives.WriteUInt16LittleEndian(neighbour[8..], NUD_PERMANENT);
        message.AddAttribute(NDA_DST, ip.GetAddressBytes());
        message.AddAttribute(NDA_LLADDR, mac);
        Send(message, sequence, $"adding the neighbour {address}");
    }

    /// <summary><c>ip rule add</c> with a destination, a firewall mark or an output interface: what matches looks in <paramref name="table"/>.</summary>
    public static void AddRule(int family, byte table, string? destination = null, uint mark = 0, string? outputInterface = null)
    {
        var sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RTM_NEWRULE, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        var rule = message.Reserve(12); // struct fib_rule_hdr: family, dst_len, src_len, tos, table, res1, res2, action, flags
        rule[0] = (byte)(family == 4 ? AF_INET : AF_INET6);
        rule[4] = table;
        rule[7] = FR_ACT_TO_TBL;
        if (destination is not null)
        {
            var network = IPNetwork.Parse(destination);
            rule[1] = (byte)network.PrefixLength;
            message.AddAttribute(FRA_DST, network.BaseAddress.GetAddressBytes());
        }

        if (mark != 0)
            message.AddUInt32(FRA_FWMARK, mark);
        if (outputInterface is not null)
            message.AddString(FRA_OIFNAME, outputInterface);
        message.AddUInt32(FRA_TABLE, table);
        message.AddUInt32(FRA_PRIORITY, 100); // before the main table's rule
        Send(message, sequence, "adding a rule");
    }

    private static bool Running(int index)
    {
        var sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_GETLINK, NLM_F_REQUEST | NLM_F_ACK, sequence);
        BinaryPrimitives.WriteInt32LittleEndian(request.Reserve(RtNetlink.IfInfoMsgLength)[4..], index);
        var (ack, link) = RtNetlink.Request(request.Build(), sequence, "RTM_GETLINK", RTM_NEWLINK);
        Check(ack, $"reading interface {index}");
        return (BinaryPrimitives.ReadUInt32LittleEndian(link.AsSpan(RtNetlink.NlMsgHdrLength + 8)) & IFF_RUNNING) != 0;
    }

    private static void Send(NetlinkMessageBuilder message, uint sequence, string what) =>
        Check(RtNetlink.Request(message.Build(), sequence, what).Ack, what);

    private static void Check(RtNetlink.Ack ack, string what)
    {
        if (ack.Errno != 0)
            throw new BpfException($"{what} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}."), ack.Errno);
    }
}
