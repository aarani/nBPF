using Nbpf.Kernel;
using BpfSockTuple = Nbpf.Kernel.Structs.BpfSockTuple;

namespace Nbpf.Compiler.Fixtures;

/// <summary>Sockets kept in the fields of a struct.</summary>
public ref struct HeldSocket
{
    public BpfSocket Socket;
    public BpfTcpSocket Tcp;
}

/// <summary>
/// A socket kept in a field of a <c>ref struct</c>: the field holds the pointer, so it is tested, read through, passed on and released as one in a local is.
/// <c>Find</c> records in <c>seen</c>: slot 0 whether the fields were null before anything was put in them, 1 the found socket's port and 2 its state (read by a
/// function given the field), 3 whether its TCP state had a congestion window.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class HeldSockets
{
    static readonly ushort ListenPort = 0;

    [MaxEntries(4)] static ArrayMap<uint, ulong> seen;

    [Tc]
    public static TcAction Find(SkBuffContext skb)
    {
        HeldSocket held = default;
        Store(0, held.Socket.IsNull && held.Tcp.IsNull ? 1UL : 0);

        BpfSockTuple tuple = default;
        tuple.Ipv4.Daddr = 0x7F000001; // 127.0.0.1: the tuple is big-endian in memory, which the members see to
        tuple.Ipv4.Dport = ListenPort;
        held.Socket = Bpf.SkLookupTcp(skb, in tuple.Ipv4, ulong.MaxValue /* BPF_F_CURRENT_NETNS */, 0);
        if (held.Socket.IsNull)
            return TcAction.Ok;

        Store(1, held.Socket.SrcPort);
        StoreState(in held.Socket);
        held.Tcp = Bpf.TcpSock(held.Socket);
        if (!held.Tcp.IsNull)
            Store(3, held.Tcp.SndCwnd > 0 ? 1UL : 0);
        Bpf.SkRelease(held.Socket);
        return TcAction.Ok;
    }

    /// <summary>XDP_PASS while the fields hold nothing.</summary>
    [Xdp]
    public static XdpAction Nothing(XdpContext ctx)
    {
        HeldSocket held = default;
        return held.Socket.IsNull && held.Tcp.IsNull ? XdpAction.Pass : XdpAction.Drop;
    }

    /// <summary>XDP_PASS when no socket was found, XDP_DROP when the field holds one.</summary>
    [Xdp]
    public static XdpAction Lookup(XdpContext ctx)
    {
        HeldSocket held = default;
        BpfSockTuple tuple = default;
        held.Socket = Bpf.SkLookupTcp(ctx, in tuple.Ipv4, ulong.MaxValue, 0);
        if (held.Socket.IsNull)
            return XdpAction.Pass;

        Bpf.SkRelease(held.Socket);
        return XdpAction.Drop;
    }

    private static void StoreState(in BpfSocket socket) => Store(2, socket.State);

    private static void Store(uint slot, ulong value)
    {
        var entry = seen.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }
}
