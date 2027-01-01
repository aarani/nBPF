using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Nbpf.Core.Native;
using static Nbpf.Core.Native.NetUapi;

namespace Nbpf.Core;

/// <summary>
/// The lightweight tunnel programs of a route: <see cref="BpfProgram.AttachLwtRoute"/> adds a route to the destination through the interface that runs
/// them, and <see cref="Dispose"/> removes it. The route belongs to the network namespace, so it outlives a process that does not dispose it.
/// </summary>
/// <remarks>
/// Each attachment gives its programs names of its own in the route (the section, then a random part), and <see cref="Dispose"/> removes only a route that
/// still has them: one that has been replaced since, or made anew by another, stays.
/// </remarks>
public sealed class LwtAttachment : BpfAttachment
{
    private const int RtMsgLength = 12;
    private const byte AddressFamilyInet = 2, AddressFamilyInet6 = 10; // AF_INET, AF_INET6
    private const int EPERM = 1, ESRCH = 3, ENODEV = 19, EEXIST = 17, EOPNOTSUPP = 95;

    private readonly int _interfaceIndex;
    private readonly int _headroom;
    // What the route runs. Removing it names the programs again, so their handles are held open until then.
    private readonly (BpfProgType Type, BpfProgHandle Handle, string Name)[] _programs;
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

    private LwtAttachment(
        IPNetwork destination, string interfaceName, int interfaceIndex, IPAddress? gateway, uint table, int headroom, (BpfProgType, BpfProgHandle, string)[] programs)
    {
        Destination = destination;
        InterfaceName = interfaceName;
        _interfaceIndex = interfaceIndex;
        Gateway = gateway;
        Table = table;
        _headroom = headroom;
        _programs = programs;
    }

    /// <summary>Adds the route that runs <paramref name="programs"/>: one lwt_seg6local program, or one program for each of some of lwt_in, lwt_out and lwt_xmit.</summary>
    internal static LwtAttachment Attach(IReadOnlyList<BpfProgram> programs, IPNetwork destination, string interfaceName, IPAddress? gateway, uint table, int headroom)
    {
        ArgumentException.ThrowIfNullOrEmpty(interfaceName);
        ArgumentOutOfRangeException.ThrowIfNegative(headroom);
        var family = destination.BaseAddress.AddressFamily;
        if (gateway is not null && gateway.AddressFamily != family)
            throw new ArgumentException("The gateway must be of the destination's address family.", nameof(gateway));
        var seg6 = programs.Any(p => p.Type == BpfProgType.LwtSeg6Local);
        if (seg6 && programs.Count > 1)
            throw new ArgumentException("An SRv6 End.BPF program is on a route of its own.", nameof(programs));
        if (programs.Select(p => p.Type).Distinct().Count() != programs.Count)
            throw new ArgumentException("A route runs one program of each kind: one lwt_in, one lwt_out, one lwt_xmit.", nameof(programs));
        if (seg6 && family != AddressFamily.InterNetworkV6)
            throw new ArgumentException("An SRv6 End.BPF program is on an IPv6 route.", nameof(destination));
        if (headroom != 0 && programs.All(p => p.Type != BpfProgType.LwtXmit))
            throw new ArgumentException("Only an lwt_xmit program reserves headroom.", nameof(headroom));

        int interfaceIndex = NetworkInterfaces.IndexOf(interfaceName);
        var held = new List<(BpfProgType, BpfProgHandle, string)>(programs.Count);
        bool attached = false;
        try
        {
            foreach (var program in programs)
            {
                bool added = false;
                program.Handle.DangerousAddRef(ref added);
                // The kernel tells two routes' programs apart by their names alone (bpf_encap_cmp), so this one's must be no other's.
                held.Add((program.Type, program.Handle, $"{program.SectionName ?? "nbpf"}:{Convert.ToHexString(RandomNumberGenerator.GetBytes(8))}"));
            }

            var attachment = new LwtAttachment(
                destination, interfaceName, interfaceIndex, gateway, table == 0 ? RT_TABLE_MAIN : table, headroom, [.. held]);
            uint sequence = RtNetlink.NextSequence();
            var request = attachment.Route(RTM_NEWROUTE, NLM_F_REQUEST | NLM_F_ACK | NLM_F_CREATE | NLM_F_EXCL, sequence);
            attachment.AddPrograms(request);

            var ack = RtNetlink.Request(request.Build(), sequence, "RTM_NEWROUTE").Ack;
            if (ack.Errno == 0)
            {
                attached = true;
                return attachment;
            }

            var said = ack.Message is null ? "" : $" The kernel says: {ack.Message}.";
            throw ack.Errno switch
            {
                EPERM => new BpfPermissionException("RTM_NEWROUTE", ack.Errno, "Adding a route that runs a BPF program needs CAP_NET_ADMIN." + said),
                EEXIST => new BpfException(
                    $"There is a route to {destination} already; programs are added with a route of their own (more than one of them in one call), and no other route is replaced.",
                    ack.Errno),
                EOPNOTSUPP => new BpfException($"The kernel does not take a BPF program on a route (CONFIG_LWTUNNEL_BPF, or CONFIG_IPV6_SEG6_BPF for SRv6).{said}", ack.Errno),
                _ => new BpfException($"Adding the route to {destination} through {interfaceName} failed with errno {ack.Errno}.{said}", ack.Errno),
            };
        }
        finally
        {
            if (!attached)
                held.ForEach(p => p.Item2.DangerousRelease());
        }
    }

    private void AddPrograms(NetlinkMessageBuilder request)
    {
        var seg6 = _programs[0].Type == BpfProgType.LwtSeg6Local;
        Span<byte> kind = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(kind, seg6 ? LWTUNNEL_ENCAP_SEG6_LOCAL : LWTUNNEL_ENCAP_BPF);
        request.AddAttribute(RTA_ENCAP_TYPE, kind);

        var encap = request.BeginNested(RTA_ENCAP);
        if (seg6)
        {
            var (_, handle, name) = _programs[0];
            request.AddUInt32(SEG6_LOCAL_ACTION, SEG6_LOCAL_ACTION_END_BPF);
            var bpf = request.BeginNested(SEG6_LOCAL_BPF);
            request.AddUInt32(SEG6_LOCAL_BPF_PROG, (uint)handle.Fd);
            request.AddString(SEG6_LOCAL_BPF_PROG_NAME, name);
            request.EndNested(bpf);
        }
        else
        {
            foreach (var (type, handle, name) in _programs)
            {
                var hook = request.BeginNested(type == BpfProgType.LwtIn ? LWT_BPF_IN : type == BpfProgType.LwtOut ? LWT_BPF_OUT : LWT_BPF_XMIT);
                request.AddUInt32(LWT_BPF_PROG_FD, (uint)handle.Fd);
                request.AddString(LWT_BPF_PROG_NAME, name);
                request.EndNested(hook);
            }

            if (_headroom != 0)
                request.AddUInt32(LWT_BPF_XMIT_HEADROOM, (uint)_headroom);
        }

        request.EndNested(encap);
    }

    /// <summary>A route message without what it runs: nlmsghdr, rtmsg, the destination, the interface and the gateway.</summary>
    private NetlinkMessageBuilder Route(ushort type, int flags, uint sequence)
    {
        var request = new NetlinkMessageBuilder(type, (ushort)flags, sequence);
        var family = Destination.BaseAddress.AddressFamily;
        var message = request.Reserve(RtMsgLength);
        message[0] = family == AddressFamily.InterNetwork ? AddressFamilyInet : AddressFamilyInet6;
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

    /// <summary>Whether a route of the destination's family still runs this attachment's program.</summary>
    public override BpfAttachmentState QueryState() =>
        _detached ? BpfAttachmentState.Detached
        : FindOwnRoute(Destination.BaseAddress.AddressFamily == AddressFamily.InterNetwork ? AddressFamilyInet : AddressFamilyInet6) is not null
            ? BpfAttachmentState.Attached
            : BpfAttachmentState.Detached;

    /// <summary>
    /// The priority (metric) of the route of <paramref name="family"/> that has this attachment's program, or null when no route has it. The kernel does not
    /// compare what a route runs when it removes an IPv6 one (ip6_route_del), so it is read back first. The name is this attachment's alone, which is what
    /// finds the route.
    /// </summary>
    private uint? FindOwnRoute(byte family)
    {
        uint sequence = RtNetlink.NextSequence();
        var request = new NetlinkMessageBuilder(RTM_GETROUTE, NLM_F_REQUEST | NLM_F_DUMP, sequence);
        request.Reserve(RtMsgLength)[0] = family;
        var name = Encoding.UTF8.GetBytes(_programs[0].Name + "\0");
        foreach (var message in RtNetlink.Dump(request.Build(), sequence, "RTM_GETROUTE"))
        {
            if (message.AsSpan().IndexOf(name) < 0)
                continue;
            for (var attributes = message.AsSpan(RtNetlink.NlMsgHdrLength + RtMsgLength); attributes.Length >= RtNetlink.NlAttrHdrLength;)
            {
                int length = BinaryPrimitives.ReadUInt16LittleEndian(attributes);
                if (length < RtNetlink.NlAttrHdrLength || length > attributes.Length)
                    break;
                if ((BinaryPrimitives.ReadUInt16LittleEndian(attributes[2..]) & RtNetlink.NLA_TYPE_MASK) == RTA_PRIORITY)
                    return BinaryPrimitives.ReadUInt32LittleEndian(attributes[RtNetlink.NlAttrHdrLength..]);
                attributes = attributes[Math.Min(RtNetlink.Align4(length), attributes.Length)..];
            }

            return 0;
        }

        return null;
    }

    /// <summary>
    /// Removes the route, if it is still the one this attachment made. One that is gone already (its interface removed, removed by hand, or replaced by
    /// another route) is not an error, and what replaced it stays. For IPv4 the kernel makes that comparison as it removes; for IPv6 the route is read and
    /// then removed, so one that replaces it between the two is removed in its place.
    /// </summary>
    public override void Dispose()
    {
        if (_detached)
            return;

        uint? priority = null;
        if (Destination.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6)
        {
            priority = FindOwnRoute(AddressFamilyInet6);
            if (priority is null)
            {
                Release();
                return;
            }
        }

        uint sequence = RtNetlink.NextSequence();
        var request = Route(RTM_DELROUTE, NLM_F_REQUEST | NLM_F_ACK, sequence);
        if (priority is > 0)
            request.AddUInt32(RTA_PRIORITY, priority.Value); // another route to the destination, of a lower metric, would be removed without it
        AddPrograms(request);
        var ack = RtNetlink.Request(request.Build(), sequence, "RTM_DELROUTE").Ack;
        if (ack.Errno is not (0 or ESRCH or ENODEV))
            throw new BpfException(
                $"Removing the route to {Destination} through {InterfaceName} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}.") + " The programs are still on it.",
                ack.Errno);
        Release();
    }

    private void Release()
    {
        _detached = true;
        foreach (var program in _programs)
            program.Handle.DangerousRelease();
    }
}
