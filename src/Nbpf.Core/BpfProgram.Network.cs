using System.Net;
using System.Net.Sockets;
using Microsoft.Win32.SafeHandles;
using Nbpf.Core.Native;

namespace Nbpf.Core;

// Attaching the programs on sockets, sockmaps, network namespaces, routes, netfilter hooks and infrared devices.
public sealed partial class BpfProgram
{
    private BpfProgram Expect(string method, params BpfProgType[] types) =>
        Array.IndexOf(types, Type) >= 0
            ? this
            : throw new ArgumentException($"{method} takes a {string.Join(" or ", types)} program; this one is {Type}.");

    /// <summary>
    /// Attaches a socket filter, which then decides what <paramref name="socket"/> receives, or a reuseport program, which chooses among the sockets of the
    /// <c>SO_REUSEPORT</c> group <paramref name="socket"/> is in (4.19). Dispose the result to detach (a reuseport program, 5.3).
    /// </summary>
    public SocketAttachment AttachSocket(Socket socket) =>
        SocketAttachment.Attach(Expect(nameof(AttachSocket), BpfProgType.SocketFilter, BpfProgType.SkReuseport), socket);

    /// <summary>
    /// Attaches a sk_msg or sk_skb program to a sockmap or sockhash (<paramref name="map"/>): it then handles what the map's sockets send or receive. The
    /// program's section says which part it is (<c>sk_skb/stream_parser</c>, <c>sk_skb/stream_verdict</c> or <c>sk_skb/verdict</c>). A bpf_link from Linux 6.10.
    /// </summary>
    public TargetAttachment AttachSockMap(BpfMapHandle map, TargetAttachMechanism mechanism = TargetAttachMechanism.Auto)
    {
        Expect(nameof(AttachSockMap), BpfProgType.SkMsg, BpfProgType.SkSkb);
        ArgumentNullException.ThrowIfNull(map);
        var attachType = Type == BpfProgType.SkMsg
            ? BpfAttachType.SkMsgVerdict
            : SectionName switch
            {
                "sk_skb/stream_parser" => BpfAttachType.SkSkbStreamParser,
                "sk_skb/stream_verdict" => BpfAttachType.SkSkbStreamVerdict,
                "sk_skb/verdict" => BpfAttachType.SkSkbVerdict,
                _ => throw new InvalidOperationException(
                    $"The section of this sk_skb program, '{SectionName}', does not say which part of the sockmap it is: sk_skb/stream_parser, sk_skb/stream_verdict or sk_skb/verdict."),
            };

        bool added = false;
        map.DangerousAddRef(ref added);
        return TargetAttachment.Attach(this, map.Fd, new HeldHandle(map), "the sockmap", attachType, mechanism, "6.10", progAttach: true);
    }

    /// <summary>
    /// Attaches a flow dissector to a network namespace, which then dissects its packets (4.20; a bpf_link from 5.8). Without
    /// <paramref name="networkNamespacePath"/> it is this process's namespace.
    /// </summary>
    public TargetAttachment AttachFlowDissector(string? networkNamespacePath = null, TargetAttachMechanism mechanism = TargetAttachMechanism.Auto)
    {
        Expect(nameof(AttachFlowDissector), BpfProgType.FlowDissector);
        if (networkNamespacePath is not null && mechanism == TargetAttachMechanism.ProgAttach)
            throw new ArgumentException("BPF_PROG_ATTACH attaches a flow dissector to this process's network namespace only.", nameof(mechanism));
        return AttachNetworkNamespace(
            networkNamespacePath, BpfAttachType.FlowDissector,
            networkNamespacePath is null ? mechanism : TargetAttachMechanism.Link, "5.8", progAttach: networkNamespacePath is null);
    }

    /// <summary>Attaches a sk_lookup program to a network namespace (a bpf_link, Linux 5.9): this process's unless <paramref name="networkNamespacePath"/> names another.</summary>
    public TargetAttachment AttachSkLookup(string? networkNamespacePath = null) =>
        Expect(nameof(AttachSkLookup), BpfProgType.SkLookup).AttachNetworkNamespace(networkNamespacePath, BpfAttachType.SkLookup, TargetAttachMechanism.Auto, "5.9", progAttach: false);

    private TargetAttachment AttachNetworkNamespace(string? path, BpfAttachType attachType, TargetAttachMechanism mechanism, string linkSince, bool progAttach)
    {
        var target = path ?? "/proc/self/ns/net";
        var handle = File.OpenHandle(target);
        // BPF_PROG_ATTACH takes no namespace: it is the caller's, and the target descriptor is 0.
        return TargetAttachment.Attach(
            this, (int)handle.DangerousGetHandle(), handle, $"the network namespace {target}", attachType, mechanism, linkSince, progAttach, progAttachTargetFd: 0);
    }

    /// <summary>Attaches a decoder of infrared samples to a lirc device (<c>/dev/lirc0</c>, Linux 4.18). It stays on the device until it is disposed.</summary>
    public TargetAttachment AttachLirc(string devicePath)
    {
        Expect(nameof(AttachLirc), BpfProgType.LircMode2);
        ArgumentException.ThrowIfNullOrEmpty(devicePath);
        SafeFileHandle handle = File.OpenHandle(devicePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        return TargetAttachment.Attach(
            this, (int)handle.DangerousGetHandle(), handle, devicePath, BpfAttachType.LircMode2, TargetAttachMechanism.ProgAttach, linkSince: null, progAttach: true);
    }

    /// <summary>
    /// Attaches a netfilter program to a hook of this process's network namespace (Linux 6.4). <paramref name="defragment"/> has the kernel reassemble IP
    /// fragments before the program sees them (6.6).
    /// </summary>
    public NetfilterAttachment AttachNetfilter(NetfilterFamily family, NetfilterHook hook, int priority = 0, bool defragment = false) =>
        NetfilterAttachment.Attach(Expect(nameof(AttachNetfilter), BpfProgType.Netfilter), family, hook, priority, defragment);

    /// <summary>
    /// Adds a route to <paramref name="destination"/> through <paramref name="interfaceName"/> that runs this lightweight tunnel program: <c>lwt_in</c>,
    /// <c>lwt_out</c>, <c>lwt_xmit</c> (which may reserve <paramref name="headroom"/> bytes for headers it pushes) or <c>lwt_seg6local</c>, an SRv6 End.BPF
    /// action on the IPv6 address of the destination. Disposing the result removes the route.
    /// </summary>
    public LwtAttachment AttachLwtRoute(IPNetwork destination, string interfaceName, IPAddress? gateway = null, uint table = 0, int headroom = 0) =>
        LwtAttachment.Attach(
            Expect(nameof(AttachLwtRoute), BpfProgType.LwtIn, BpfProgType.LwtOut, BpfProgType.LwtXmit, BpfProgType.LwtSeg6Local),
            destination, interfaceName, gateway, table, headroom);

    /// <summary>A reference on a handle, given back when disposed.</summary>
    private sealed class HeldHandle(System.Runtime.InteropServices.SafeHandle handle) : IDisposable
    {
        public void Dispose() => handle.DangerousRelease();
    }
}
