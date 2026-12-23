using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;

namespace Nbpf.Core;

// The typed wrappers of the programs on sockets, sockmaps, network namespaces, routes, netfilter hooks and infrared devices (see TypedPrograms.cs).

/// <summary>A socket filter (section <c>socket</c>): attached to a socket.</summary>
public sealed class SocketFilterProgram
{
    public BpfProgram Program { get; }

    public SocketFilterProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a socket filter", BpfProgType.SocketFilter);

    public SocketAttachment Attach(Socket socket) => Program.AttachSocket(socket);

    /// <summary>Attaches it as the program that chooses among the sockets of <paramref name="socket"/>'s <c>SO_REUSEPORT</c> group: see <see cref="BpfProgram.AttachReuseport"/>.</summary>
    public SocketAttachment AttachReuseport(Socket socket) => Program.AttachReuseport(socket);

    public static implicit operator BpfProgram(SocketFilterProgram program) => program.Program;
}

/// <summary>A reuseport program (section <c>sk_reuseport</c>): attached to a socket of the group it chooses in.</summary>
public sealed class SkReuseportProgram
{
    public BpfProgram Program { get; }

    public SkReuseportProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a sk_reuseport", BpfProgType.SkReuseport);

    public SocketAttachment Attach(Socket socket) => Program.AttachSocket(socket);

    public static implicit operator BpfProgram(SkReuseportProgram program) => program.Program;
}

/// <summary>A sk_msg or sk_skb program (sections <c>sk_msg</c>, <c>sk_skb/...</c>): attached to a sockmap or sockhash.</summary>
public sealed class SockMapProgram
{
    public BpfProgram Program { get; }

    public SockMapProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a sk_msg or sk_skb", BpfProgType.SkMsg, BpfProgType.SkSkb);

    public TargetAttachment Attach(BpfMapHandle map, TargetAttachMechanism mechanism = TargetAttachMechanism.Auto) => Program.AttachSockMap(map, mechanism);

    /// <summary>Attaches an sk_skb program as the part <paramref name="attachType"/> says: what a program in a bare <c>sk_skb</c> section needs.</summary>
    public TargetAttachment Attach(BpfMapHandle map, SockMapAttachType attachType, TargetAttachMechanism mechanism = TargetAttachMechanism.Auto) =>
        Program.AttachSockMap(map, attachType, mechanism);

    public static implicit operator BpfProgram(SockMapProgram program) => program.Program;
}

/// <summary>A flow dissector (section <c>flow_dissector</c>): attached to a network namespace.</summary>
public sealed class FlowDissectorProgram
{
    public BpfProgram Program { get; }

    public FlowDissectorProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a flow dissector", BpfProgType.FlowDissector);

    public TargetAttachment Attach(string? networkNamespacePath = null, TargetAttachMechanism mechanism = TargetAttachMechanism.Auto) =>
        Program.AttachFlowDissector(networkNamespacePath, mechanism);

    public static implicit operator BpfProgram(FlowDissectorProgram program) => program.Program;
}

/// <summary>A sk_lookup program (section <c>sk_lookup</c>): attached to a network namespace.</summary>
public sealed class SkLookupProgram
{
    public BpfProgram Program { get; }

    public SkLookupProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a sk_lookup", BpfProgType.SkLookup);

    public TargetAttachment Attach(string? networkNamespacePath = null) => Program.AttachSkLookup(networkNamespacePath);

    public static implicit operator BpfProgram(SkLookupProgram program) => program.Program;
}

/// <summary>A netfilter program (section <c>netfilter</c>): attached to a hook.</summary>
public sealed class NetfilterProgram
{
    public BpfProgram Program { get; }

    public NetfilterProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a netfilter", BpfProgType.Netfilter);

    public NetfilterAttachment Attach(NetfilterFamily family, NetfilterHook hook, int priority = 0, bool defragment = false) =>
        Program.AttachNetfilter(family, hook, priority, defragment);

    public static implicit operator BpfProgram(NetfilterProgram program) => program.Program;
}

/// <summary>A lightweight tunnel program (sections <c>lwt_in</c>, <c>lwt_out</c>, <c>lwt_xmit</c>, <c>lwt_seg6local</c>): attached to a route.</summary>
public sealed class LwtProgram
{
    public BpfProgram Program { get; }

    public LwtProgram(BpfProgram program) =>
        Program = TypedProgram.Expect(program, "a lightweight tunnel", BpfProgType.LwtIn, BpfProgType.LwtOut, BpfProgType.LwtXmit, BpfProgType.LwtSeg6Local);

    /// <summary>Adds the route: see <see cref="BpfProgram.AttachLwtRoute"/>.</summary>
    public LwtAttachment Attach(
        IPNetwork destination, string interfaceName, IPAddress? gateway = null, uint table = 0, int headroom = 0, IReadOnlyList<BpfProgram>? alongside = null) =>
        Program.AttachLwtRoute(destination, interfaceName, gateway, table, headroom, alongside);

    public static implicit operator BpfProgram(LwtProgram program) => program.Program;
}

/// <summary>An infrared decoder (section <c>lirc_mode2</c>): attached to a lirc device.</summary>
public sealed class LircProgram
{
    public BpfProgram Program { get; }

    public LircProgram(BpfProgram program) => Program = TypedProgram.Expect(program, "a lirc_mode2", BpfProgType.LircMode2);

    public TargetAttachment Attach(string devicePath) => Program.AttachLirc(devicePath);

    public static implicit operator BpfProgram(LircProgram program) => program.Program;
}
