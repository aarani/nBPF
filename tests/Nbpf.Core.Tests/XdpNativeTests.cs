using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The phase 3 exit criterion on a real device: the xdp-drop fixture attached in native
/// (driver) mode to one end of a veth pair (<see cref="TestVethPair"/>), counting and
/// dropping UDP frames injected at the other end with a packet socket
/// (<see cref="TestPacketSocket"/>). Unlike the loopback tests in
/// <see cref="XdpAttachTests"/>, which use generic mode, the program runs inside the veth
/// driver before any socket buffer exists. Each test runs once per mechanism: on 5.9+
/// <c>Auto</c> is a bpf_link and the forced netlink run covers the fallback.
/// </summary>
public class XdpNativeTests
{
    private const int Frames = 10;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void Veth_create_request_is_encoded_exactly()
    {
        var message = TestVethPair.EncodeCreate(7, "va", "vb");

        byte[] expected =
        [
            // nlmsghdr: length 88, RTM_NEWLINK (16), REQUEST | ACK | CREATE | EXCL, seq 7
            0x58, 0x00, 0x00, 0x00, 0x10, 0x00, 0x05, 0x06, 0x07, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // ifinfomsg: a new link, all zero
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // IFLA_IFNAME "va\0", padded
            0x07, 0x00, 0x03, 0x00, 0x76, 0x61, 0x00, 0x00,
            // IFLA_LINKINFO | NLA_F_NESTED, 48 bytes
            0x30, 0x00, 0x12, 0x80,
            //   IFLA_INFO_KIND "veth\0", padded
            0x09, 0x00, 0x01, 0x00, 0x76, 0x65, 0x74, 0x68, 0x00, 0x00, 0x00, 0x00,
            //   IFLA_INFO_DATA | NLA_F_NESTED, 32 bytes
            0x20, 0x00, 0x02, 0x80,
            //     VETH_INFO_PEER | NLA_F_NESTED, 28 bytes: the peer's own ifinfomsg, then its name
            0x1C, 0x00, 0x01, 0x80,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x07, 0x00, 0x03, 0x00, 0x76, 0x62, 0x00, 0x00,
        ];
        Assert.Equal(expected, message);
    }

    [KernelFeatureTheory(ProgType = BpfProgType.Xdp)]
    [InlineData(XdpAttachMechanism.Auto)]
    [InlineData(XdpAttachMechanism.Netlink)]
    public void Native_xdp_on_a_veth_drops_and_counts_until_detached(XdpAttachMechanism mechanism)
    {
        using var veth = TestVethPair.Create();
        using var obj = BpfObject.Load(XdpTestRunTests.XdpObject);
        using var receiver = new TestPacketSocket(veth.Index);
        using var sender = new TestPacketSocket(veth.PeerIndex);

        byte[] blocked = XdpTestRunTests.Packet();
        byte[] other = XdpTestRunTests.Packet(destPort: XdpTestRunTests.OtherPort);

        // Native mode: the kernel refuses it outright on a driver without XDP support,
        // rather than quietly falling back to generic mode.
        using (var attachment = obj.Programs["xdp_bad_udp"].AttachXdp(veth.Name, XdpAttachMode.Native, mechanism))
        {
            Assert.Equal(XdpAttachMode.Native, attachment.Mode);
            Assert.Equal(veth.Name, attachment.InterfaceName);
            if (mechanism == XdpAttachMechanism.Netlink)
                Assert.Equal(XdpAttachMechanism.Netlink, attachment.Mechanism);

            for (int i = 0; i < Frames; i++)
                sender.Send(blocked);

            // veth runs XDP from its NAPI poll, in a softirq, so the counter may trail.
            Assert.True(WaitFor(() => XdpTestRunTests.Drops(obj) >= Frames),
                $"Expected {Frames} drops, counted {XdpTestRunTests.Drops(obj)}.");
            Assert.Equal((ulong)Frames, XdpTestRunTests.Drops(obj));

            // Every blocked frame has been through XDP by now; none reached the packet socket.
            Assert.DoesNotContain(receiver.Drain(), frame => frame.AsSpan().SequenceEqual(blocked));

            // Other traffic passes the program and is delivered.
            sender.Send(other);
            Assert.True(receiver.WaitFor(other, Timeout), "A frame to another port should pass.");
        }

        // Detached: the blocked frame now arrives, and nothing more is counted. Closing a link is not synchronous in the
        // kernel (the program is let go by deferred work), so a frame sent at once can still meet it and be dropped: send
        // until one gets through. (This failed once on 5.15 with a single frame; the netlink path detaches at once.)
        var arrived = false;
        for (var deadline = DateTime.UtcNow + Timeout; !arrived && DateTime.UtcNow < deadline;)
        {
            sender.Send(blocked);
            arrived = receiver.WaitFor(blocked, TimeSpan.FromMilliseconds(250));
        }

        Assert.True(arrived, "With XDP detached, the frame should arrive.");

        // From here the program is gone: whatever it dropped while it lingered is counted, and the count stops growing.
        var counted = XdpTestRunTests.Drops(obj);
        Assert.True(counted >= (ulong)Frames);
        sender.Send(blocked);
        Assert.True(receiver.WaitFor(blocked, Timeout), "With XDP detached, every frame should arrive.");
        Assert.Equal(counted, XdpTestRunTests.Drops(obj));
    }

    private static bool WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) return false;
            Thread.Sleep(10);
        }
        return true;
    }
}
