using System.Buffers.Binary;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>A <c>cls_bpf</c> filter on an interface's <c>clsact</c> (or <c>ingress</c>) qdisc, as <c>tc filter show</c> lists it.</summary>
/// <param name="Priority">The filter's preference: lower runs first.</param>
/// <param name="Handle">The handle it has at that priority.</param>
/// <param name="Protocol">The EtherType it sees; 3 (ETH_P_ALL) for every one.</param>
/// <param name="Chain">The chain it is in; 0 is where packets start.</param>
/// <param name="ProgramId">The id of the eBPF program, or null for a classic BPF filter.</param>
/// <param name="Name">The name the filter was added with ("nbpf" for nBPF's), or empty.</param>
/// <param name="DirectAction">True when the program's return value is the verdict itself.</param>
/// <param name="ClassId">The class it sends matches to, or null.</param>
public sealed record TcFilter(
    ushort Priority, uint Handle, ushort Protocol, uint Chain, uint? ProgramId, string Name, bool DirectAction, uint? ClassId);

/// <summary>What is on one of an interface's tc hooks, ingress or egress.</summary>
/// <param name="Tcx">The TCX programs, which run before the filters; null where the kernel has no TCX (before 6.6).</param>
/// <param name="Filters">The netlink <c>cls_bpf</c> filters, in the order the kernel lists them.</param>
public sealed record TcHookAttachments(BpfProgramQueryResult? Tcx, IReadOnlyList<TcFilter> Filters);

/// <summary>An XDP program on an interface.</summary>
/// <param name="Mode">Where it runs: <see cref="XdpAttachMode.Native"/>, <see cref="XdpAttachMode.Generic"/> or <see cref="XdpAttachMode.Offload"/>.</param>
/// <param name="ProgramId">The program's id.</param>
public sealed record XdpInterfaceProgram(XdpAttachMode Mode, uint ProgramId);

/// <summary>The netkit side of an interface that is a netkit device.</summary>
/// <param name="IsPrimary">True for the primary device of the pair, through which the kernel is asked and attached to.</param>
/// <param name="Primary">
/// The programs of the primary end; null when this is the peer and the primary is in another network namespace, from where alone it can be asked.
/// </param>
/// <param name="Peer">The programs of the peer end; null as <paramref name="Primary"/> is.</param>
public sealed record NetkitAttachments(bool IsPrimary, BpfProgramQueryResult? Primary, BpfProgramQueryResult? Peer);

/// <summary>
/// Everything BPF that is attached to a network interface, as the kernel has it now, whoever attached it: TCX and netlink tc filters on ingress and
/// egress, XDP, and netkit. Asking needs CAP_NET_ADMIN. The programs are named by id: <see cref="BpfProgram.List"/> says what they are
/// (CAP_SYS_ADMIN).
/// </summary>
public sealed record InterfaceAttachments
{
    public required int InterfaceIndex { get; init; }

    public required string InterfaceName { get; init; }

    public required TcHookAttachments Ingress { get; init; }

    public required TcHookAttachments Egress { get; init; }

    /// <summary>The XDP programs, one for each mode that has one.</summary>
    public required IReadOnlyList<XdpInterfaceProgram> Xdp { get; init; }

    /// <summary>For a netkit device, its programs; null for any other interface.</summary>
    public NetkitAttachments? Netkit { get; init; }

    /// <summary>True when something BPF is attached anywhere on the interface.</summary>
    public bool Any =>
        Xdp.Count > 0 || Has(Ingress) || Has(Egress) || Netkit is { Primary.Programs.Count: > 0 } || Netkit is { Peer.Programs.Count: > 0 };

    private static bool Has(TcHookAttachments hook) => hook.Filters.Count > 0 || hook.Tcx is { Programs.Count: > 0 };

    /// <summary>What is attached to the interface with index <paramref name="interfaceIndex"/> in this process's network namespace.</summary>
    /// <exception cref="ArgumentException">There is no such interface.</exception>
    public static InterfaceAttachments Query(int interfaceIndex)
    {
        string name = NetworkInterfaces.NameOf(interfaceIndex);
        var link = RtNetlink.GetLink(interfaceIndex)
            ?? throw new ArgumentException($"There is no network interface with index {interfaceIndex}.", nameof(interfaceIndex));
        var qdisc = TcQdiscs.OfHandle(interfaceIndex);
        return new InterfaceAttachments
        {
            InterfaceIndex = interfaceIndex,
            InterfaceName = name,
            Ingress = Hook(interfaceIndex, TcAttachType.Ingress, qdisc),
            Egress = Hook(interfaceIndex, TcAttachType.Egress, qdisc),
            Xdp = XdpPrograms(link),
            Netkit = NetkitOf(interfaceIndex, link),
        };
    }

    /// <summary>What is attached to the named interface; see <see cref="Query(int)"/>.</summary>
    public static InterfaceAttachments Query(string interfaceName) => Query(NetworkInterfaces.IndexOf(interfaceName));

    private static TcHookAttachments Hook(int interfaceIndex, TcAttachType direction, string? qdisc)
    {
        BpfProgramQueryResult? tcx = KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.Tcx) ? BpfQuery.Tcx(interfaceIndex, direction) : null;
        // An ingress qdisc has one hook only, and answers a question about the egress with its ingress filters.
        var filters = qdisc == "clsact" || (qdisc == "ingress" && direction == TcAttachType.Ingress)
            ? TcFilterDump.Read(interfaceIndex, direction)
            : [];
        return new TcHookAttachments(tcx, filters);
    }

    private static IReadOnlyList<XdpInterfaceProgram> XdpPrograms(byte[] link)
    {
        var ids = RtNetlink.ParseXdpProgramIds(link);
        var programs = new List<XdpInterfaceProgram>(3);
        if (ids.Driver != 0)
            programs.Add(new XdpInterfaceProgram(XdpAttachMode.Native, ids.Driver));
        if (ids.Generic != 0)
            programs.Add(new XdpInterfaceProgram(XdpAttachMode.Generic, ids.Generic));
        if (ids.Offload != 0)
            programs.Add(new XdpInterfaceProgram(XdpAttachMode.Offload, ids.Offload));
        return programs;
    }

    private static NetkitAttachments? NetkitOf(int interfaceIndex, byte[] link)
    {
        var attributes = link.AsSpan(RtNetlink.NlMsgHdrLength + RtNetlink.IfInfoMsgLength);
        var info = RtNetlink.FindAttr(attributes, NetUapi.IFLA_LINKINFO);
        if (ObjectInfo.Name(RtNetlink.FindAttr(info, NetUapi.IFLA_INFO_KIND)) != "netkit")
            return null;
        var primary = RtNetlink.FindAttr(RtNetlink.FindAttr(info, NetUapi.IFLA_INFO_DATA), NetUapi.IFLA_NETKIT_PRIMARY);
        bool isPrimary = !primary.IsEmpty && primary[0] != 0;

        int primaryIndex = interfaceIndex;
        if (!isPrimary)
        {
            // A netkit device's IFLA_LINK is its peer's index, and IFLA_LINK_NETNSID says that the peer is elsewhere.
            var other = RtNetlink.FindAttr(attributes, NetUapi.IFLA_LINK);
            if (other.Length < sizeof(int) || !RtNetlink.FindAttr(attributes, NetUapi.IFLA_LINK_NETNSID).IsEmpty)
                return new NetkitAttachments(false, null, null);
            primaryIndex = BinaryPrimitives.ReadInt32LittleEndian(other);
        }

        return new NetkitAttachments(
            isPrimary,
            BpfQuery.Netkit(primaryIndex, NetkitAttachType.Primary),
            BpfQuery.Netkit(primaryIndex, NetkitAttachType.Peer));
    }
}
