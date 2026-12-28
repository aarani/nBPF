using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What <see cref="ChecksumRewrite"/> rewrites in a packet.</summary>
[Flags]
public enum NatFields : uint
{
    SourceAddress = 1,
    DestAddress = 2,
    SourcePort = 4,
    DestPort = 8,
    /// <summary>The identifier of an ICMP or ICMPv6 echo.</summary>
    EchoId = 16,
    /// <summary>One less hop: the IPv4 TTL, which shares a 16-bit word with the protocol.</summary>
    Ttl = 32,
}

/// <summary>The sixteen bytes of an IPv6 address, as they are in the packet.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Ipv6Words
{
    public uint Word0;
    public uint Word1;
    public uint Word2;
    public uint Word3;
}

/// <summary>What to write into a packet. Addresses, ports and the identifier are in network order, as they are in the packet.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct NatRule
{
    /// <summary>Flags added when a UDP checksum is replaced, as <see cref="L4CsumReplaceFlags"/>.</summary>
    public ulong UdpFlags;

    /// <summary>Flags added when <c>NatByDiff</c> takes the change of an IPv6 address to a checksum, as <see cref="L4CsumReplaceFlags"/>.</summary>
    public ulong Ipv6Flags;

    /// <summary>The flags an IPv6 address is stored with, as <see cref="SkbStoreBytesFlags"/>.</summary>
    public ulong Ipv6StoreFlags;

    public NatFields Fields;
    public uint Source4;
    public uint Dest4;
    public Ipv6Words Source6;
    public Ipv6Words Dest6;
    public ushort SourcePort;
    public ushort DestPort;
    public ushort EchoId;
    public ushort Pad;
}

/// <summary>
/// What the helpers returned for the last packet rewritten. A field no call was made for keeps <see cref="NotCalled"/>, which the host writes before the run; one
/// that several calls share holds 0 when all of them did, and otherwise an error.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct NatResult
{
    public const long NotCalled = 1;

    /// <summary><c>bpf_l3_csum_replace</c>, the IPv4 header checksum.</summary>
    public long L3;

    /// <summary><c>bpf_l4_csum_replace</c> for the addresses.</summary>
    public long L4Address;

    /// <summary><c>bpf_l4_csum_replace</c> for the ports or the identifier.</summary>
    public long L4Port;

    /// <summary><c>bpf_skb_store_bytes</c>.</summary>
    public long Store;

    /// <summary>The first error of <c>bpf_csum_diff</c>, or 0: only <c>NatByDiff</c> calls it.</summary>
    public long Diff;
}

/// <summary>
/// What a NAT does to a packet, from a traffic control program: rewrites the addresses, the ports, an echo's identifier and the TTL of an IPv4 or IPv6 packet as
/// <c>rule</c> says, and fixes the IPv4 header checksum and the TCP, UDP, ICMP or ICMPv6 one with <c>bpf_l3_csum_replace</c> and <c>bpf_l4_csum_replace</c>.
/// <c>Nat</c> gives the helpers the old and the new value (2 or 4 bytes at a time); <c>NatByDiff</c> sums the difference with <c>bpf_csum_diff</c> and gives
/// them that (<c>from</c> 0, size 0). The address replacements say <see cref="L4CsumReplaceFlags.PseudoHdr"/>, since the address is part of the pseudo-header;
/// those of ports and identifiers do not. Packets it has nothing to rewrite in pass as they are.
/// <para>
/// On a packet the device has summed (CHECKSUM_COMPLETE) the helpers also keep that sum, and <c>PseudoHdr</c> makes them take the change to it, which is
/// right for IPv4, whose header checksum changes too and stays out of it, and wrong for IPv6, which has none. Two things put it right for an IPv6 address:
/// storing the address with <see cref="SkbStoreBytesFlags.RecomputeCsum"/>, on any kernel, or <see cref="L4CsumReplaceFlags.Ipv6"/> (Linux 6.16), which the
/// kernel heeds for a difference only (size 0), so <c>Nat</c> has no use for it.
/// </para>
/// <c>Errors</c> calls both helpers with arguments the kernel
/// refuses, and writes what each call returned to its slot of <c>errors</c>.
/// </summary>
[BpfObject]
public static partial class ChecksumRewrite
{
    [MaxEntries(1)] static ArrayMap<uint, NatRule> rule;
    [MaxEntries(1)] static ArrayMap<uint, NatResult> results;
    [MaxEntries(16)] static ArrayMap<uint, long> errors;

    /// <summary>Where the fields are in an IPv4 or IPv6 packet, from the start of an Ethernet frame, and what protocol follows.</summary>
    private struct Layout
    {
        public uint L4;
        public uint Check;
        public byte Protocol;
        public bool Ipv6;
        public bool Echo;
    }

    [Tc]
    public static TcAction Nat(SkBuffContext ctx)
    {
        var ruleSlot = rule.Lookup(0);
        var resultSlot = results.Lookup(0);
        if (ruleSlot.IsNull || resultSlot.IsNull)
            return TcAction.Ok;

        Layout at = default;
        if (!Parse(ctx, ref at))
            return TcAction.Ok;

        ref var r = ref resultSlot.Value;
        var fields = ruleSlot.Value.Fields;
        var udpFlags = at.Protocol == IpProto.Udp ? (L4CsumReplaceFlags)ruleSlot.Value.UdpFlags : 0;
        var addressFlags = L4CsumReplaceFlags.PseudoHdr | udpFlags;
        var pseudoHeader = at.Ipv6 || at.Protocol != IpProto.Icmp;

        if (at.Ipv6)
        {
            if ((fields & NatFields.SourceAddress) != 0)
            {
                Ipv6Words was = default;
                ref var now = ref ruleSlot.Value.Source6;
                if (Bpf.SkbLoadBytes(ctx, 22, ref was) != 0)
                    return TcAction.Ok;
                Keep(ref r.L4Address, Words(ctx, at.Check, in was, in now, addressFlags));
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 22, in now, (SkbStoreBytesFlags)ruleSlot.Value.Ipv6StoreFlags));
            }

            if ((fields & NatFields.DestAddress) != 0)
            {
                Ipv6Words was = default;
                ref var now = ref ruleSlot.Value.Dest6;
                if (Bpf.SkbLoadBytes(ctx, 38, ref was) != 0)
                    return TcAction.Ok;
                Keep(ref r.L4Address, Words(ctx, at.Check, in was, in now, addressFlags));
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 38, in now, (SkbStoreBytesFlags)ruleSlot.Value.Ipv6StoreFlags));
            }
        }
        else
        {
            if ((fields & NatFields.SourceAddress) != 0)
            {
                uint was = 0;
                var now = ruleSlot.Value.Source4;
                if (Bpf.SkbLoadBytes(ctx, 26, ref was) != 0)
                    return TcAction.Ok;
                if (pseudoHeader)
                    Keep(ref r.L4Address, Bpf.L4CsumReplace(ctx, at.Check, was, now, addressFlags | (L4CsumReplaceFlags)sizeof(uint)));
                Keep(ref r.L3, Bpf.L3CsumReplace(ctx, 24, was, now, sizeof(uint)));
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 26, in now, 0));
            }

            if ((fields & NatFields.DestAddress) != 0)
            {
                uint was = 0;
                var now = ruleSlot.Value.Dest4;
                if (Bpf.SkbLoadBytes(ctx, 30, ref was) != 0)
                    return TcAction.Ok;
                if (pseudoHeader)
                    Keep(ref r.L4Address, Bpf.L4CsumReplace(ctx, at.Check, was, now, addressFlags | (L4CsumReplaceFlags)sizeof(uint)));
                Keep(ref r.L3, Bpf.L3CsumReplace(ctx, 24, was, now, sizeof(uint)));
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 30, in now, 0));
            }

            if ((fields & NatFields.Ttl) != 0)
            {
                ushort was = 0;
                if (Bpf.SkbLoadBytes(ctx, 22, ref was) != 0)
                    return TcAction.Ok;
                // The TTL is the first byte of the word, so the low one of the value read.
                var now = (ushort)(was - 1);
                Keep(ref r.L3, Bpf.L3CsumReplace(ctx, 24, was, now, sizeof(ushort)));
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 22, in now, 0));
            }
        }

        if ((at.Protocol == IpProto.Tcp || at.Protocol == IpProto.Udp) && (fields & NatFields.SourcePort) != 0)
        {
            ushort was = 0;
            var now = ruleSlot.Value.SourcePort;
            if (Bpf.SkbLoadBytes(ctx, at.L4, ref was) != 0)
                return TcAction.Ok;
            Keep(ref r.L4Port, Bpf.L4CsumReplace(ctx, at.Check, was, now, udpFlags | (L4CsumReplaceFlags)sizeof(ushort)));
            Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, at.L4, in now, 0));
        }

        if ((at.Protocol == IpProto.Tcp || at.Protocol == IpProto.Udp) && (fields & NatFields.DestPort) != 0)
        {
            ushort was = 0;
            var now = ruleSlot.Value.DestPort;
            if (Bpf.SkbLoadBytes(ctx, at.L4 + 2, ref was) != 0)
                return TcAction.Ok;
            Keep(ref r.L4Port, Bpf.L4CsumReplace(ctx, at.Check, was, now, udpFlags | (L4CsumReplaceFlags)sizeof(ushort)));
            Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, at.L4 + 2, in now, 0));
        }

        if (at.Echo && (fields & NatFields.EchoId) != 0)
        {
            ushort was = 0;
            var now = ruleSlot.Value.EchoId;
            if (Bpf.SkbLoadBytes(ctx, at.L4 + 4, ref was) != 0)
                return TcAction.Ok;
            Keep(ref r.L4Port, Bpf.L4CsumReplace(ctx, at.Check, was, now, (L4CsumReplaceFlags)sizeof(ushort)));
            Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, at.L4 + 4, in now, 0));
        }

        return TcAction.Ok;
    }

    [Tc]
    public static TcAction NatByDiff(SkBuffContext ctx)
    {
        var ruleSlot = rule.Lookup(0);
        var resultSlot = results.Lookup(0);
        if (ruleSlot.IsNull || resultSlot.IsNull)
            return TcAction.Ok;

        Layout at = default;
        if (!Parse(ctx, ref at))
            return TcAction.Ok;

        ref var r = ref resultSlot.Value;
        var fields = ruleSlot.Value.Fields;
        var udpFlags = at.Protocol == IpProto.Udp ? (L4CsumReplaceFlags)ruleSlot.Value.UdpFlags : 0;
        var addressFlags = L4CsumReplaceFlags.PseudoHdr | udpFlags | (at.Ipv6 ? (L4CsumReplaceFlags)ruleSlot.Value.Ipv6Flags : 0);

        // The difference the new addresses make, summed over one or both of them: the seed carries it from the first to the second.
        long addresses = 0;
        var changed = false;
        if (at.Ipv6)
        {
            if ((fields & NatFields.SourceAddress) != 0)
            {
                Ipv6Words was = default;
                ref var now = ref ruleSlot.Value.Source6;
                if (Bpf.SkbLoadBytes(ctx, 22, ref was) != 0)
                    return TcAction.Ok;
                addresses = Bpf.CsumDiff(in was, in now, (uint)addresses);
                if (addresses < 0)
                    r.Diff = addresses;
                changed = true;
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 22, in now, (SkbStoreBytesFlags)ruleSlot.Value.Ipv6StoreFlags));
            }

            if ((fields & NatFields.DestAddress) != 0)
            {
                Ipv6Words was = default;
                ref var now = ref ruleSlot.Value.Dest6;
                if (Bpf.SkbLoadBytes(ctx, 38, ref was) != 0)
                    return TcAction.Ok;
                addresses = Bpf.CsumDiff(in was, in now, (uint)addresses);
                if (addresses < 0)
                    r.Diff = addresses;
                changed = true;
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 38, in now, (SkbStoreBytesFlags)ruleSlot.Value.Ipv6StoreFlags));
            }

            if (changed)
                Keep(ref r.L4Address, Bpf.L4CsumReplace(ctx, at.Check, 0, (ulong)addresses, addressFlags));
        }
        else
        {
            if ((fields & NatFields.SourceAddress) != 0)
            {
                uint was = 0;
                var now = ruleSlot.Value.Source4;
                if (Bpf.SkbLoadBytes(ctx, 26, ref was) != 0)
                    return TcAction.Ok;
                addresses = Bpf.CsumDiff(in was, in now, (uint)addresses);
                if (addresses < 0)
                    r.Diff = addresses;
                changed = true;
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 26, in now, 0));
            }

            if ((fields & NatFields.DestAddress) != 0)
            {
                uint was = 0;
                var now = ruleSlot.Value.Dest4;
                if (Bpf.SkbLoadBytes(ctx, 30, ref was) != 0)
                    return TcAction.Ok;
                addresses = Bpf.CsumDiff(in was, in now, (uint)addresses);
                if (addresses < 0)
                    r.Diff = addresses;
                changed = true;
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 30, in now, 0));
            }

            if (changed)
            {
                if (at.Protocol != IpProto.Icmp)
                    Keep(ref r.L4Address, Bpf.L4CsumReplace(ctx, at.Check, 0, (ulong)addresses, addressFlags));
                Keep(ref r.L3, Bpf.L3CsumReplace(ctx, 24, 0, (ulong)addresses, 0));
            }

            if ((fields & NatFields.Ttl) != 0)
            {
                // bpf_csum_diff sums 32-bit words: the one that holds the TTL, with the fragment offset before it and the protocol after.
                uint was = 0;
                if (Bpf.SkbLoadBytes(ctx, 20, ref was) != 0)
                    return TcAction.Ok;
                var now = was - 0x1_0000;
                var diff = Bpf.CsumDiff(in was, in now, 0);
                if (diff < 0)
                    r.Diff = diff;
                Keep(ref r.L3, Bpf.L3CsumReplace(ctx, 24, 0, (ulong)diff, 0));
                Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, 20, in now, 0));
            }
        }

        // Both ports as one 32-bit word, or the echo's identifier with the sequence number after it.
        var ports = (at.Protocol == IpProto.Tcp || at.Protocol == IpProto.Udp) && (fields & (NatFields.SourcePort | NatFields.DestPort)) != 0;
        var echo = at.Echo && (fields & NatFields.EchoId) != 0;
        if (ports || echo)
        {
            var offset = echo ? at.L4 + 4 : at.L4;
            uint was = 0;
            if (Bpf.SkbLoadBytes(ctx, offset, ref was) != 0)
                return TcAction.Ok;

            var now = was;
            if (echo)
                now = (now & 0xFFFF_0000) | ruleSlot.Value.EchoId;
            if (ports && (fields & NatFields.SourcePort) != 0)
                now = (now & 0xFFFF_0000) | ruleSlot.Value.SourcePort;
            if (ports && (fields & NatFields.DestPort) != 0)
                now = (now & 0x0000_FFFF) | ((uint)ruleSlot.Value.DestPort << 16);

            var diff = Bpf.CsumDiff(in was, in now, 0);
            if (diff < 0)
                r.Diff = diff;
            Keep(ref r.L4Port, Bpf.L4CsumReplace(ctx, at.Check, 0, (ulong)diff, udpFlags));
            Keep(ref r.Store, Bpf.SkbStoreBytes(ctx, offset, in now, 0));
        }

        return TcAction.Ok;
    }

    /// <summary>Calls the helpers with what the kernel refuses, on a frame of at least 54 bytes. Slot <c>n</c> of <c>errors</c> is the return of call <c>n</c>.</summary>
    [Tc]
    public static TcAction Errors(SkBuffContext ctx)
    {
        Note(0, Bpf.L3CsumReplace(ctx, 24, 1, 2, 3));                          // a size that is not 0, 2 or 4
        Note(1, Bpf.L3CsumReplace(ctx, 24, 1, 2, 0));                          // size 0 takes a difference, so "from" is 0
        Note(2, Bpf.L3CsumReplace(ctx, 25, 1, 2, 2));                          // an odd offset
        Note(3, Bpf.L3CsumReplace(ctx, 2000, 1, 2, 2));                        // past the end of the packet
        Note(4, Bpf.L3CsumReplace(ctx, 0x1_0000, 1, 2, 2));                    // past what an offset may be
        Note(5, Bpf.L3CsumReplace(ctx, 24, 1, 2, 0x12));                       // a bit outside the size
        Note(6, Bpf.L4CsumReplace(ctx, 50, 1, 2, (L4CsumReplaceFlags)3));
        Note(7, Bpf.L4CsumReplace(ctx, 50, 1, 2, 0));
        Note(8, Bpf.L4CsumReplace(ctx, 51, 1, 2, (L4CsumReplaceFlags)2));
        Note(9, Bpf.L4CsumReplace(ctx, 2000, 1, 2, (L4CsumReplaceFlags)2));
        Note(10, Bpf.L4CsumReplace(ctx, 0x1_0000, 1, 2, (L4CsumReplaceFlags)2));
        Note(11, Bpf.L4CsumReplace(ctx, 50, 1, 2, (L4CsumReplaceFlags)0x102)); // a flag no kernel has
        return TcAction.Ok;
    }

    private static void Note(uint index, long returned)
    {
        var slot = errors.Lookup(index);
        if (!slot.IsNull)
            slot.Value = returned;
    }

    private static void Keep(ref long slot, long returned)
    {
        if (slot == NatResult.NotCalled || returned != 0)
            slot = returned;
    }

    /// <summary>The sixteen bytes of an address, four at a time, which is the most <c>bpf_l4_csum_replace</c> takes.</summary>
    private static long Words(SkBuffContext ctx, uint check, in Ipv6Words was, in Ipv6Words now, L4CsumReplaceFlags flags)
    {
        flags |= (L4CsumReplaceFlags)sizeof(uint);
        return Bpf.L4CsumReplace(ctx, check, was.Word0, now.Word0, flags)
            | Bpf.L4CsumReplace(ctx, check, was.Word1, now.Word1, flags)
            | Bpf.L4CsumReplace(ctx, check, was.Word2, now.Word2, flags)
            | Bpf.L4CsumReplace(ctx, check, was.Word3, now.Word3, flags);
    }

    /// <summary>True for TCP, UDP and echo messages of ICMP or ICMPv6, over IPv4 (with or without options) or IPv6 without extension headers.</summary>
    private static bool Parse(SkBuffContext ctx, ref Layout at)
    {
        ushort etherType = 0;
        if (Bpf.SkbLoadBytes(ctx, 12, ref etherType) != 0)
            return false;

        if (etherType == NetworkOrder.ToNetwork(EtherType.Ip))
        {
            byte versionIhl = 0, protocol = 0;
            if (Bpf.SkbLoadBytes(ctx, 14, ref versionIhl) != 0 || Bpf.SkbLoadBytes(ctx, 23, ref protocol) != 0)
                return false;
            at.L4 = 14 + (uint)(versionIhl & 0x0F) * 4;
            at.Protocol = protocol;
        }
        else if (etherType == NetworkOrder.ToNetwork(EtherType.Ipv6))
        {
            byte next = 0;
            if (Bpf.SkbLoadBytes(ctx, 20, ref next) != 0)
                return false;
            at.L4 = 54;
            at.Protocol = next;
            at.Ipv6 = true;
        }
        else
        {
            return false;
        }

        if (at.Protocol == IpProto.Tcp)
        {
            at.Check = at.L4 + 16;
            return true;
        }

        if (at.Protocol == IpProto.Udp)
        {
            at.Check = at.L4 + 6;
            return true;
        }

        byte type = 0;
        if (Bpf.SkbLoadBytes(ctx, at.L4, ref type) != 0)
            return false;
        at.Check = at.L4 + 2;
        at.Echo = at.Ipv6
            ? at.Protocol == IpProto.Icmpv6 && (type == 128 || type == 129)
            : at.Protocol == IpProto.Icmp && (type == 8 || type == 0);
        return at.Echo;
    }
}
