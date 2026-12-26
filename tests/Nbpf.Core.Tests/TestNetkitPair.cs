using System.Buffers.Binary;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// A throwaway netkit pair (Linux 6.7, CONFIG_NETKIT) made over rtnetlink, what <c>ip link add A type netkit mode l2 peer name B</c> sends, in L2
/// mode so that whole Ethernet frames go from one end to the other. A frame sent out of one end arrives on the other, unless the program on the
/// sending end drops it. Disposing deletes the pair.
/// </summary>
internal sealed class TestNetkitPair : IDisposable
{
    public string Name { get; }
    public string PeerName { get; }
    public int Index { get; }
    public int PeerIndex { get; }

    private TestNetkitPair(string name, string peerName)
    {
        Name = name;
        PeerName = peerName;
        Index = NetworkInterfaces.IndexOf(name);
        PeerIndex = NetworkInterfaces.IndexOf(peerName);
    }

    /// <summary>Why this machine cannot run a netkit test (no netkit, or no right to make a device), or null if it can.</summary>
    internal static string? Unavailable => Reason.Value;

    private static readonly Lazy<string?> Reason = new(() =>
    {
        if (!OperatingSystem.IsLinux())
            return "netkit is Linux's.";
        try
        {
            if (!KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.Netkit))
                return "The running kernel has no netkit (6.7, CONFIG_NETKIT).";
            using var pair = Create();
            return null;
        }
        catch (BpfException e)
        {
            // A kernel with netkit as a module it cannot load, or a container without CAP_NET_ADMIN.
            return $"No netkit pair can be made here: {e.Message}";
        }
    });

    /// <summary>Creates the pair and brings both ends up.</summary>
    public static TestNetkitPair Create()
    {
        string tag = Convert.ToHexString(BitConverter.GetBytes(Random.Shared.Next()))[..6].ToLowerInvariant();
        string name = $"nbnk{tag}a", peer = $"nbnk{tag}b";

        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(
            NetUapi.RTM_NEWLINK, (ushort)(NetUapi.NLM_F_REQUEST | NetUapi.NLM_F_ACK | NetUapi.NLM_F_CREATE | NetUapi.NLM_F_EXCL), sequence);
        message.Reserve(RtNetlink.IfInfoMsgLength);
        message.AddString(NetUapi.IFLA_IFNAME, name);
        int linkInfo = message.BeginNested(NetUapi.IFLA_LINKINFO);
        message.AddString(NetUapi.IFLA_INFO_KIND, "netkit");
        int data = message.BeginNested(NetUapi.IFLA_INFO_DATA);
        int peerInfo = message.BeginNested(NetUapi.IFLA_NETKIT_PEER_INFO);
        message.Reserve(RtNetlink.IfInfoMsgLength); // the peer's ifinfomsg
        message.AddString(NetUapi.IFLA_IFNAME, peer);
        message.EndNested(peerInfo);
        message.AddUInt32(NetUapi.IFLA_NETKIT_MODE, NetUapi.NETKIT_L2);
        message.EndNested(data);
        message.EndNested(linkInfo);
        Check(RtNetlink.Request(message.Build(), sequence, "RTM_NEWLINK (netkit)").Ack, $"creating netkit pair {name}/{peer}");

        var pair = new TestNetkitPair(name, peer);
        try
        {
            SetUp(pair.Index);
            SetUp(pair.PeerIndex);
            return pair;
        }
        catch
        {
            pair.Dispose();
            throw;
        }
    }

    private static void SetUp(int index)
    {
        const uint IFF_UP = 1;
        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(NetUapi.RTM_SETLINK, (ushort)(NetUapi.NLM_F_REQUEST | NetUapi.NLM_F_ACK), sequence);
        var ifinfo = message.Reserve(RtNetlink.IfInfoMsgLength);
        BinaryPrimitives.WriteInt32LittleEndian(ifinfo[4..], index);
        BinaryPrimitives.WriteUInt32LittleEndian(ifinfo[8..], IFF_UP);
        BinaryPrimitives.WriteUInt32LittleEndian(ifinfo[12..], IFF_UP);
        Check(RtNetlink.Request(message.Build(), sequence, "RTM_SETLINK (up)").Ack, $"bringing interface {index} up");
    }

    /// <summary>Deletes the pair: deleting the primary takes the peer with it. Best effort.</summary>
    public void Dispose()
    {
        uint sequence = RtNetlink.NextSequence();
        var message = new NetlinkMessageBuilder(NetUapi.RTM_DELLINK, (ushort)(NetUapi.NLM_F_REQUEST | NetUapi.NLM_F_ACK), sequence);
        BinaryPrimitives.WriteInt32LittleEndian(message.Reserve(RtNetlink.IfInfoMsgLength)[4..], Index);
        RtNetlink.Request(message.Build(), sequence, "RTM_DELLINK");
    }

    private static void Check(RtNetlink.Ack ack, string what)
    {
        if (ack.Errno != 0)
            throw new BpfException($"{what} failed with errno {ack.Errno}" + (ack.Message is null ? "." : $": {ack.Message}."), ack.Errno);
    }
}

/// <summary>A fact that needs a netkit pair; skipped (not failed) where none can be made.</summary>
public sealed class NetkitFactAttribute : FactAttribute
{
    public override string? Skip
    {
        get => base.Skip ?? TestNetkitPair.Unavailable;
        set => base.Skip = value;
    }
}