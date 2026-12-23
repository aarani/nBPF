using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// A lightweight tunnel program on a route: <see cref="Attach"/> adds a route to the destination through the interface that runs the program, and
/// <see cref="Dispose"/> removes it. The route belongs to the network namespace, so it outlives a process that does not dispose it.
/// </summary>
public sealed class LwtAttachment : BpfAttachment
{
    private const ushort RTM_NEWROUTE = 24, RTM_DELROUTE = 25, NLM_F_EXCL = 0x200, NLM_F_CREATE = 0x400;
    private const ushort RTA_DST = 1, RTA_OIF = 4, RTA_GATEWAY = 5, RTA_TABLE = 15, RTA_ENCAP_TYPE = 21, RTA_ENCAP = 22;
    private const ushort LWTUNNEL_ENCAP_BPF = 6, LWTUNNEL_ENCAP_SEG6_LOCAL = 7;
    private const ushort LWT_BPF_IN = 1, LWT_BPF_OUT = 2, LWT_BPF_XMIT = 3, LWT_BPF_XMIT_HEADROOM = 4, LWT_BPF_PROG_FD = 1, LWT_BPF_PROG_NAME = 2;
    private const ushort SEG6_LOCAL_ACTION = 1, SEG6_LOCAL_BPF = 8, SEG6_LOCAL_BPF_PROG = 1, SEG6_LOCAL_BPF_PROG_NAME = 2;
    private const uint SEG6_LOCAL_ACTION_END_BPF = 15;
    private const byte RT_TABLE_UNSPEC = 0, RT_TABLE_MAIN = 254, RTPROT_BOOT = 3, RT_SCOPE_UNIVERSE = 0, RT_SCOPE_LINK = 253, RTN_UNICAST = 1;
    private const int RtMsgLength = 12;
    private const int EPERM = 1, ESRCH = 3, ENODEV = 19, EEXIST = 17, EOPNOTSUPP = 95;

    private readonly int _interfaceIndex;
    private bool _detached;

    /// <summary>The addresses the route is for.</summary>
    public IPNetwork Destination { get; }

    public string InterfaceName { get; }

    /// <summary>The next hop, or null for a route to the link.</summary>
    public IPAddress? Gateway { get; }

    /// <summary>The routing table the route is in.</summary>
    public uint Table { get; }

    internal override BpfLinkHandle? LinkHandle => null;

    private protected override string WhyNotPinnable =>
        "A lightweight tunnel program is held by its route, which is no bpf_link and has nothing to pin: it stays until the route is removed.";

    public override bool DetachesOnProcessExit => false;

    private LwtAttachment(IPNetwork destination, string interfaceName, int interfaceIndex, IPAddress? gateway, uint table)
    {
        Destination = destination;
        InterfaceName = interfaceName;
        _interfaceIndex = interfaceIndex;
        Gateway = gateway;
        Table = table;
    }

    internal static LwtAttachment Attach(BpfProgram program, IPNetwork destination, string interfaceName, IPAddress? gateway, uint table, int headroom)
    {
        ArgumentException.ThrowIfNullOrEmpty(interfaceName);
        ArgumentOutOfRangeException.ThrowIfNegative(headroom);
        var family = destination.BaseAddress.AddressFamily;
        if (gateway is not null && gateway.AddressFamily != family)
            throw new ArgumentException("The gateway must be of the destination's address family.", nameof(gateway));
        if (program.Type == BpfProgType.LwtSeg6Local && family != AddressFamily.InterNetworkV6)
            throw new ArgumentException("An SRv6 End.BPF program is on an IPv6 route.", nameof(destination));
        if (headroom != 0 && program.Type != BpfProgType.LwtXmit)
            throw new ArgumentException("Only an lwt_xmit program reserves headroom.", nameof(headroom));

        var attachment = new LwtAttachment(destination, interfaceName, NetworkInterfaces.IndexOf(interfaceName), gateway, table == 0 ? RT_TABLE_MAIN : table);
        uint sequence = RtNetlink.NextSequence();
        var request = attachment.Route(RTM_NEWROUTE, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
        AddProgram(request, program, headroom);

        var ack = RtNetlink.Request(request.Build(), sequence, "RTM_NEWROUTE").Ack;
        if (ack.Errno == 0)
            return attachment;

        var said = ack.Message is null ? "" : $" The kernel says: {ack.Message}.";
        throw ack.Errno switch
        {
            EPERM => new BpfPermissionException("RTM_NEWROUTE", ack.Errno, "Adding a route that runs a BPF program needs CAP_NET_ADMIN." + said),
            EEXIST => new BpfException($"There is a route to {destination} already; a program is added with a route of its own, and no other route is replaced.", ack.Errno),
            EOPNOTSUPP => new BpfException($"The kernel does not take a BPF program on a route (CONFIG_LWTUNNEL_BPF, or CONFIG_IPV6_SEG6_BPF for SRv6).{said}", ack.Errno),
            _ => new BpfException($"Adding the route to {destination} through {interfaceName} failed with errno {ack.Errno}.{said}", ack.Errno),
        };
    }

    private static void AddProgram(NetlinkMessageBuilder request, BpfProgram program, int headroom)
    {
        var seg6 = program.Type == BpfProgType.LwtSeg6Local;
        Span<byte> kind = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(kind, seg6 ? LWTUNNEL_ENCAP_SEG6_LOCAL : LWTUNNEL_ENCAP_BPF);
        request.AddAttribute(RTA_ENCAP_TYPE, kind);

        var encap = request.BeginNested(RTA_ENCAP);
        var name = program.SectionName ?? "nbpf";
        if (seg6)
        {
            request.AddUInt32(SEG6_LOCAL_ACTION, SEG6_LOCAL_ACTION_END_BPF);
            var bpf = request.BeginNested(SEG6_LOCAL_BPF);
            request.AddUInt32(SEG6_LOCAL_BPF_PROG, (uint)program.Handle.Fd);
            request.AddString(SEG6_LOCAL_BPF_PROG_NAME, name);
            request.EndNested(bpf);
        }
        else
        {
            var hook = request.BeginNested(program.Type == BpfProgType.LwtIn ? LWT_BPF_IN : program.Type == BpfProgType.LwtOut ? LWT_BPF_OUT : LWT_BPF_XMIT);
            request.AddUInt32(LWT_BPF_PROG_FD, (uint)program.Handle.Fd);
            request.AddString(LWT_BPF_PROG_NAME, name);
            request.EndNested(hook);
            if (headroom != 0)
                request.AddUInt32(LWT_BPF_XMIT_HEADROOM, (uint)headroom);
        }

        request.EndNested(encap);
    }

    /// <summary>A route message without what it runs: nlmsghdr, rtmsg, the destination, the interface and the gateway.</summary>
    private NetlinkMessageBuilder Route(ushort type, int flags, uint sequence)
    {
        var request = new NetlinkMessageBuilder(type, (ushort)flags, sequence);
        var family = Destination.BaseAddress.AddressFamily;
        var message = request.Reserve(RtMsgLength);
        message[0] = (byte)(family == AddressFamily.InterNetwork ? 2 : 10); // AF_INET, AF_INET6
        message[1] = (byte)Destination.PrefixLength;
        message[4] = Table <= byte.MaxValue ? (byte)Table : RT_TABLE_UNSPEC; // the whole number is in RTA_TABLE
        message[5] = RTPROT_BOOT;
        message[6] = Gateway is null && family == AddressFamily.InterNetwork ? RT_SCOPE_LINK : RT_SCOPE_UNIVERSE;
        message[7] = RTN_UNICAST;
        request.AddAttribute(RTA_DST, Destination.BaseAddress.GetAddressBytes());
        request.AddUInt32(RTA_OIF, (uint)_interfaceIndex);
        request.AddUInt32(RTA_TABLE, Table);
        if (Gateway is not null)
            request.AddAttribute(RTA_GATEWAY, Gateway.GetAddressBytes());
        return request;
    }

    /// <summary>Removes the route. One that is gone already (its interface removed, or removed by hand) is not an error.</summary>
    public override void Dispose()
    {
        if (_detached)
            return;

        uint sequence = RtNetlink.NextSequence();
        var request = Route(RTM_DELROUTE, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK, sequence);
        var ack = RtNetlink.Request(request.Build(), sequence, "RTM_DELROUTE").Ack;
        if (ack.Errno is not (0 or ESRCH or ENODEV))
            throw new BpfException(
                $"Removing the route to {Destination} through {InterfaceName} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}.") + " The program is still on it.",
                ack.Errno);
        _detached = true;
    }
}
