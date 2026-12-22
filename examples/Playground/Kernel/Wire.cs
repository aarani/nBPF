using System.Runtime.CompilerServices;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

namespace Playground.Kernel;

/// <summary>A UDP datagram as the host reads it from the ring buffer: 16 bytes, no padding between the fields.</summary>
public struct DatagramEvent
{
    public uint Source;
    public uint Dest;
    public ushort SourcePort;
    public ushort DestPort;
    public ushort Length;
    /// <summary>How many of the first 32 payload bytes are ASCII letters: a cheap "is this text?" signal.</summary>
    public ushort Letters;
}

/// <summary>
/// Two XDP programs for one interface. <see cref="Observe"/> counts and reports and always passes; <see cref="Guard"/> drops what it
/// does not like and says why. They share the object, so they could be attached to different interfaces from one load.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class Wire
{
    /// <summary>Set by the host before load (<c>.rodata</c>): the destination port <see cref="Observe"/> reports, 0 for every UDP datagram.</summary>
    static readonly ushort WatchPort = 0;

    /// <summary>Set by the host before load: the destination port <see cref="Guard"/> drops, 0 for none.</summary>
    static readonly ushort BlockedPort = 0;

    /// <summary>IPv4 packets <see cref="Observe"/> has seen, a global in <c>.bss</c>.</summary>
    static ulong seen;

    /// <summary>IPv4 packets by their protocol number (6 is TCP, 17 is UDP, 1 is ICMP).</summary>
    [MaxEntries(256)] static ArrayMap<uint, ulong> byProtocol;

    /// <summary>What <see cref="Guard"/> decided, by reason: index 0 is packets it passed, 1 a dead TTL, 2 a ping of death, 3 the blocked port.</summary>
    [MaxEntries(4)] static ArrayMap<uint, ulong> verdicts;

    /// <summary>The datagrams <see cref="Observe"/> reports. The ring buffer carries one kind of event, so the host reads it already typed.</summary>
    [MaxEntries(1 << 16)] static RingBuffer<DatagramEvent> events;

    [Xdp]
    public static XdpAction Observe(XdpContext ctx)
    {
        var p = ctx.Packet;
        if (!p.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip) return XdpAction.Pass;
        if (!p.TryRead(14, out Iphdr ip)) return XdpAction.Pass;
        seen += 1;

        var count = byProtocol.Lookup((uint)ip.Protocol);
        if (!count.IsNull) Atomic.Add(ref count.Value, 1);

        if (ip.Protocol != IpProto.Udp) return XdpAction.Pass;
        var l4 = 14 + ip.Ihl * 4;
        if (!p.TryRead(l4, out Udphdr udp)) return XdpAction.Pass;
        if (WatchPort != 0 && udp.Dest != WatchPort) return XdpAction.Pass;

        // A bounded loop over the payload: up to 32 bytes, fewer if the packet ends first.
        uint letters = 0;
        for (uint i = 0; i < 32; i++)
        {
            if (!p.TryRead(l4 + Unsafe.SizeOf<Udphdr>() + (int)i, out byte b)) break;
            if ((b | 0x20u) - 97u < 26u) letters++;
        }

        DatagramEvent e;
        e.Source = ip.Saddr;
        e.Dest = ip.Daddr;
        e.SourcePort = udp.Source;
        e.DestPort = udp.Dest;
        e.Length = udp.Len;
        e.Letters = (ushort)letters;
        events.Output(e);
        return XdpAction.Pass;
    }

    /// <summary>
    /// Drops, in this order: a packet whose TTL is 0, an ICMP packet that claims to be larger than any real ping, and a UDP datagram for
    /// <c>BlockedPort</c>. Index 1, 2 and 3 of <c>verdicts</c> count each; index 0 counts what it let through.
    /// </summary>
    [Xdp]
    public static XdpAction Guard(XdpContext ctx)
    {
        var p = ctx.Packet;
        var reason = 0u;
        if (p.TryRead(out Ethhdr eth) && eth.HProto == EtherType.Ip && p.TryRead(14, out Iphdr ip))
        {
            if (ip.Ttl == 0) reason = 1;
            else if (ip.Protocol == IpProto.Icmp && ip.TotLen > 1024) reason = 2;
            else if (BlockedPort != 0 && ip.Protocol == IpProto.Udp
                     && p.TryRead(14 + ip.Ihl * 4, out Udphdr udp) && udp.Dest == BlockedPort) reason = 3;
        }

        var slot = verdicts.Lookup(reason);
        if (!slot.IsNull) Atomic.Add(ref slot.Value, 1);
        return reason == 0 ? XdpAction.Pass : XdpAction.Drop;
    }
}
