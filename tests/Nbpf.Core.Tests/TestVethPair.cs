using System.Buffers.Binary;
using Nbpf.Core.Native;

namespace Nbpf.Core.Tests;

/// <summary>
/// A throwaway veth pair for the native-XDP tests, made over rtnetlink with nBPF's own
/// message builder (what `ip link add A type veth peer name B` sends). A frame sent out of
/// one end arrives on the other, and veth runs XDP programs in native (driver) mode, so
/// this is a real device for the drop counter without any hardware or second namespace.
/// Disposing deletes the pair: deleting one end takes the other with it.
/// </summary>
internal sealed class TestVethPair : IDisposable
{
    // linux/rtnetlink.h, linux/if_link.h, linux/veth.h, linux/if.h
    internal const ushort RTM_NEWLINK = 16, RTM_DELLINK = 17;
    internal const ushort IFLA_IFNAME = 3, IFLA_LINKINFO = 18;
    internal const ushort IFLA_INFO_KIND = 1, IFLA_INFO_DATA = 2, VETH_INFO_PEER = 1;
    internal const uint IFF_UP = 1;

    public string Name { get; }
    public string PeerName { get; }
    public int Index { get; }
    public int PeerIndex { get; }

    private TestVethPair(string name, string peerName)
    {
        Name = name;
        PeerName = peerName;
        Index = NetworkInterfaces.IndexOf(name);
        PeerIndex = NetworkInterfaces.IndexOf(peerName);
    }

    /// <summary>Creates the pair and brings both ends up.</summary>
    public static TestVethPair Create()
    {
        // Interface names are at most 15 bytes; a random tag keeps parallel runs apart.
        string tag = Convert.ToHexString(BitConverter.GetBytes(Random.Shared.Next()))[..6].ToLowerInvariant();
        string name = $"nbpf{tag}a", peer = $"nbpf{tag}b";

        uint sequence = RtNetlink.NextSequence();
        Check(RtNetlink.Request(EncodeCreate(sequence, name, peer), sequence, "RTM_NEWLINK (veth)").Ack,
            $"creating veth pair {name}/{peer}");
        var pair = new TestVethPair(name, peer);
        try
        {
            pair.SetUp(pair.Index);
            pair.SetUp(pair.PeerIndex);
            return pair;
        }
        catch
        {
            pair.Dispose();
            throw;
        }
    }

    /// <summary>
    /// RTM_NEWLINK creating veth <paramref name="name"/> with peer <paramref name="peer"/>:
    /// IFLA_IFNAME, then IFLA_LINKINFO { IFLA_INFO_KIND "veth", IFLA_INFO_DATA {
    /// VETH_INFO_PEER { ifinfomsg, IFLA_IFNAME peer } } }. The peer's block starts with an
    /// ifinfomsg of its own, as a link request does.
    /// </summary>
    internal static byte[] EncodeCreate(uint sequence, string name, string peer)
    {
        var message = new NetlinkMessageBuilder(
            RTM_NEWLINK,
            RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK | TcNetlink.NLM_F_CREATE | TcNetlink.NLM_F_EXCL,
            sequence);
        message.Reserve(RtNetlink.IfInfoMsgLength); // ifinfomsg: all zero, a new link
        message.AddString(IFLA_IFNAME, name);
        int linkInfo = message.BeginNested(IFLA_LINKINFO);
        message.AddString(IFLA_INFO_KIND, "veth");
        int data = message.BeginNested(IFLA_INFO_DATA);
        int peerInfo = message.BeginNested(VETH_INFO_PEER);
        message.Reserve(RtNetlink.IfInfoMsgLength); // the peer's ifinfomsg
        message.AddString(IFLA_IFNAME, peer);
        message.EndNested(peerInfo);
        message.EndNested(data);
        message.EndNested(linkInfo);
        return message.Build();
    }

    /// <summary>Deletes the pair. Best effort: a leftover pair is visible and harmless.</summary>
    public void Dispose()
    {
        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RTM_DELLINK, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK, sequence);
        WriteIfInfo(message.Reserve(RtNetlink.IfInfoMsgLength), Index, flags: 0, change: 0);
        RtNetlink.Request(message.Build(), sequence, "RTM_DELLINK");
    }

    /// <summary>Sets an end's MTU (IFLA_MTU).</summary>
    public void SetMtu(int index, int mtu)
    {
        const ushort IFLA_MTU = 4;
        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RtNetlink.RTM_SETLINK, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK, sequence);
        WriteIfInfo(message.Reserve(RtNetlink.IfInfoMsgLength), index, flags: 0, change: 0);
        message.AddUInt32(IFLA_MTU, (uint)mtu);
        Check(RtNetlink.Request(message.Build(), sequence, "RTM_SETLINK (mtu)").Ack, $"setting the MTU of interface {index}");
    }

    private void SetUp(int index)
    {
        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(RtNetlink.RTM_SETLINK, RtNetlink.NLM_F_REQUEST | RtNetlink.NLM_F_ACK, sequence);
        WriteIfInfo(message.Reserve(RtNetlink.IfInfoMsgLength), index, flags: IFF_UP, change: IFF_UP);
        Check(RtNetlink.Request(message.Build(), sequence, "RTM_SETLINK (up)").Ack, $"bringing interface {index} up");
    }

    /// <summary>struct ifinfomsg { u8 family; u8 pad; u16 type; s32 index; u32 flags; u32 change; }.</summary>
    private static void WriteIfInfo(Span<byte> ifinfo, int index, uint flags, uint change)
    {
        BinaryPrimitives.WriteInt32LittleEndian(ifinfo[4..], index);
        BinaryPrimitives.WriteUInt32LittleEndian(ifinfo[8..], flags);
        BinaryPrimitives.WriteUInt32LittleEndian(ifinfo[12..], change);
    }

    private static void Check(RtNetlink.Ack ack, string what)
    {
        if (ack.Errno != 0)
            throw new BpfException($"{what} failed with errno {ack.Errno}" +
                (ack.Message is null ? "." : $": {ack.Message}."), ack.Errno);
    }
}
