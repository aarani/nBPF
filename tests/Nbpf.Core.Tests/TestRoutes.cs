using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;
using static Nbpf.Core.Native.NetUapi;

namespace Nbpf.Core.Tests;

/// <summary>Routes and addresses over rtnetlink, for the lightweight tunnel tests: what `ip route` and `ip address` send.</summary>
internal static class TestRoutes
{
    private const byte AddressFamilyInet = 2, AddressFamilyInet6 = 10, IFA_F_NODAD = 0x02;
    private const ushort IFA_ADDRESS = 1, IFA_LOCAL = 2; // linux/if_addr.h
    private const uint RTM_F_CLONED = 0x200;
    private const int RtMsgLength = 12, IfAddrMsgLength = 8;

    /// <summary>A route: its table, metric and next hop, and whether it runs anything (RTA_ENCAP_TYPE).</summary>
    internal readonly record struct Route(uint Table, uint Metric, IPAddress? Gateway, bool Encap);

    /// <summary>The routes to exactly <paramref name="destination"/>, in every table.</summary>
    internal static List<Route> To(IPNetwork destination)
    {
        uint sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_GETROUTE, NLM_F_REQUEST | NLM_F_DUMP, sequence);
        request.Reserve(RtMsgLength)[0] = Family(destination.BaseAddress);
        var routes = new List<Route>();
        foreach (var message in RtNetlink.Dump(request.Build(), sequence, "RTM_GETROUTE"))
        {
            var body = message.AsSpan(RtNetlink.NlMsgHdrLength);
            if (body[0] != Family(destination.BaseAddress) || body[1] != destination.PrefixLength
                || (BinaryPrimitives.ReadUInt32LittleEndian(body[8..]) & RTM_F_CLONED) != 0)
                continue;

            uint table = body[4], metric = 0;
            IPAddress? gateway = null;
            var encap = false;
            var found = false;
            for (var attributes = body[RtMsgLength..]; attributes.Length >= RtNetlink.NlAttrHdrLength;)
            {
                int length = BinaryPrimitives.ReadUInt16LittleEndian(attributes);
                if (length < RtNetlink.NlAttrHdrLength || length > attributes.Length)
                    break;
                var value = attributes[RtNetlink.NlAttrHdrLength..length];
                switch (BinaryPrimitives.ReadUInt16LittleEndian(attributes[2..]) & RtNetlink.NLA_TYPE_MASK)
                {
                    case RTA_DST: found = value.SequenceEqual(destination.BaseAddress.GetAddressBytes()); break;
                    case RTA_TABLE: table = BinaryPrimitives.ReadUInt32LittleEndian(value); break;
                    case RTA_PRIORITY: metric = BinaryPrimitives.ReadUInt32LittleEndian(value); break;
                    case RTA_GATEWAY: gateway = new IPAddress(value); break;
                    case RTA_ENCAP_TYPE: encap = true; break;
                }

                attributes = attributes[Math.Min(RtNetlink.Align4(length), attributes.Length)..];
            }

            if (found)
                routes.Add(new Route(table, metric, gateway, encap));
        }

        return routes;
    }

    /// <summary>A route to the link with nothing on it, as `ip route add`: refused where there is one of this metric already.</summary>
    internal static void Add(IPNetwork destination, int interfaceIndex, uint metric = 0) =>
        Send(RTM_NEWROUTE, NLM_F_CREATE | NLM_F_EXCL, destination, interfaceIndex, metric);

    /// <summary>The same as `ip route replace`: it takes the place of the route of this metric.</summary>
    internal static void Replace(IPNetwork destination, int interfaceIndex, uint metric = 0) =>
        Send(RTM_NEWROUTE, NLM_F_CREATE | NLM_F_REPLACE, destination, interfaceIndex, metric);

    internal static void Delete(IPNetwork destination, int interfaceIndex) => Send(RTM_DELROUTE, 0, destination, interfaceIndex, metric: 0);

    /// <summary>Gives an interface an address, usable at once (no duplicate address detection).</summary>
    internal static void AddAddress(int interfaceIndex, IPAddress address, int prefixLength)
    {
        uint sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_NEWADDR, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        var message = request.Reserve(IfAddrMsgLength);
        message[0] = Family(address);
        message[1] = (byte)prefixLength;
        message[2] = address.AddressFamily == AddressFamily.InterNetworkV6 ? IFA_F_NODAD : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(message[4..], interfaceIndex);
        request.AddAttribute(IFA_LOCAL, address.GetAddressBytes());
        request.AddAttribute(IFA_ADDRESS, address.GetAddressBytes());
        Check(RtNetlink.Request(request.Build(), sequence, "RTM_NEWADDR").Ack, $"adding {address}");
    }

    /// <summary>Turns IPv6 on for an interface, which a container may have off for new ones.</summary>
    internal static void EnableIpv6(string interfaceName) => File.WriteAllText($"/proc/sys/net/ipv6/conf/{interfaceName}/disable_ipv6", "0");

    private static byte Family(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork ? AddressFamilyInet : AddressFamilyInet6;

    private static void Send(ushort type, int flags, IPNetwork destination, int interfaceIndex, uint metric)
    {
        uint sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(type, (ushort)(NLM_F_REQUEST | NLM_F_ACK | flags), sequence);
        var message = request.Reserve(RtMsgLength);
        message[0] = Family(destination.BaseAddress);
        message[1] = (byte)destination.PrefixLength;
        message[4] = RT_TABLE_MAIN;
        message[5] = RTPROT_BOOT;
        message[6] = destination.BaseAddress.AddressFamily == AddressFamily.InterNetwork ? RT_SCOPE_LINK : RT_SCOPE_UNIVERSE;
        message[7] = RTN_UNICAST;
        request.AddAttribute(RTA_DST, destination.BaseAddress.GetAddressBytes());
        request.AddUInt32(RTA_OIF, (uint)interfaceIndex);
        if (metric != 0)
            request.AddUInt32(RTA_PRIORITY, metric);
        Check(RtNetlink.Request(request.Build(), sequence, "route").Ack, $"changing the route to {destination}");
    }

    private static void Check(RtNetlink.Ack ack, string what)
    {
        if (ack.Errno != 0)
            throw new BpfException($"{what} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}."), ack.Errno);
    }
}
