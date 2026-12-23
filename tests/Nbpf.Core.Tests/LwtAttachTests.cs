using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The lightweight tunnel programs on routes: each hook on IPv4 and IPv6, SRv6 End.BPF, what a route is added with, and that removing an attachment
/// removes its own route and no other. In the collection that runs alone: these add routes, addresses and interfaces.
/// </summary>
[Collection(TestCgroup.Collection)]
public class LwtAttachTests
{
    private const int SolIp = 0, IpMtu = 14;

    private static BpfObject Load(string name = "lwt") => BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".bpf.o")));

    private static ulong Seen(BpfObject obj, uint slot) => obj.Maps["seen"].AsTyped<uint, ulong>()[slot];

    private static int Loopback => NetworkInterfaces.IndexOf("lo");

    /// <summary>Sends until <paramref name="done"/> says so: a packet is handled after the call that sent it, late on a slow machine.</summary>
    private static void Until(Action send, Func<bool> done, string what)
    {
        for (var attempt = 0; attempt < 250; attempt++)
        {
            send();
            if (done())
                return;
            Thread.Sleep(20);
        }

        Assert.Fail(what);
    }

    private static void SendTo(Socket socket, IPAddress destination)
    {
        try
        {
            socket.SendTo([1, 2, 3, 4], new IPEndPoint(destination, 9));
        }
        catch (SocketException)
        {
            // Nothing answers for the destination; the program has run by then.
        }
    }

    /// <summary>A veth pair with an IPv4 address on its first end and, for the IPv6 tests, IPv6 on with an address too.</summary>
    private static TestVethPair Pair(bool ipv6 = true)
    {
        var pair = TestVethPair.Create();
        TestRoutes.AddAddress(pair.Index, IPAddress.Parse("10.219.1.1"), 24);
        if (ipv6)
        {
            TestRoutes.EnableIpv6(pair.Name);
            TestRoutes.AddAddress(pair.Index, IPAddress.Parse("2001:db8:219::1"), 64);
        }

        return pair;
    }

    /// <summary>
    /// An Ethernet frame holding an IPv6 packet from a neighbour to <paramref name="destination"/>, with <paramref name="segments"/> in a segment
    /// routing header when there are any (the last one is the active one, the destination).
    /// </summary>
    private static byte[] Frame(IPAddress destination, params IPAddress[] segments)
    {
        const int ethernet = 14, ipv6 = 40, udp = 8;
        var routing = segments.Length == 0 ? 0 : 8 + 16 * segments.Length;
        var frame = new byte[ethernet + ipv6 + routing + udp];
        frame.AsSpan(0, 6).Fill(0xFF);
        frame[6] = 0x02;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(12), 0x86DD);

        var header = frame.AsSpan(ethernet);
        header[0] = 0x60;
        BinaryPrimitives.WriteUInt16BigEndian(header[4..], (ushort)(routing + udp));
        header[6] = (byte)(routing == 0 ? 17 : 43);
        header[7] = 64;
        IPAddress.Parse("2001:db8:219::2").GetAddressBytes().CopyTo(header[8..]);
        destination.GetAddressBytes().CopyTo(header[24..]);
        if (routing != 0)
        {
            var srh = header[ipv6..];
            srh[0] = 17;
            srh[1] = (byte)(routing / 8 - 1);
            srh[2] = 4; // the segment routing type
            srh[3] = (byte)(segments.Length - 1); // segments left
            srh[4] = (byte)(segments.Length - 1); // the last entry
            for (var i = 0; i < segments.Length; i++)
                segments[i].GetAddressBytes().CopyTo(srh[(8 + 16 * i)..]);
        }

        var datagram = header[(ipv6 + routing)..];
        BinaryPrimitives.WriteUInt16BigEndian(datagram, 4000);
        BinaryPrimitives.WriteUInt16BigEndian(datagram[2..], 9);
        BinaryPrimitives.WriteUInt16BigEndian(datagram[4..], udp);
        return frame;
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit)]
    public void A_route_runs_one_program_at_each_hook()
    {
        using var obj = Load();
        var destination = IPNetwork.Parse("10.219.0.1/32");
        using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        // A datagram over loopback goes out through its route (lwt_out, lwt_xmit) and comes in with it (lwt_in).
        using (obj.Programs["route_in"].AttachLwtRoute(destination, "lo", alongside: [obj.Programs["route_out"], obj.Programs["route_xmit"]]))
            Until(() => SendTo(sender, destination.BaseAddress), () => Seen(obj, 0) > 0 && Seen(obj, 1) > 0 && Seen(obj, 2) > 0, "not every hook ran");

        Assert.Empty(TestRoutes.To(destination));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit, Ipv6Loopback = true)]
    public void The_programs_of_an_IPv6_route_run_on_what_it_sends_and_what_it_receives()
    {
        using var obj = Load();
        using var pair = Pair();
        var destination = IPNetwork.Parse("2001:db8:219:1::1/128");
        using var sender = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp);
        sender.Bind(new IPEndPoint(IPAddress.Parse("2001:db8:219::1"), 0));
        using var neighbour = new TestPacketSocket(pair.PeerIndex);

        using (obj.Programs["route_xmit"].AttachLwtRoute(destination, pair.Name, alongside: [obj.Programs["route_in"], obj.Programs["route_out"]]))
        {
            Until(() => SendTo(sender, destination.BaseAddress), () => Seen(obj, 1) > 0 && Seen(obj, 2) > 0, "lwt_out or lwt_xmit did not run");
            var frame = Frame(destination.BaseAddress);
            Until(() => neighbour.Send(frame), () => Seen(obj, 0) > 0, "lwt_in did not run");
        }

        Assert.Empty(TestRoutes.To(destination));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtSeg6Local, Ipv6Loopback = true)]
    public void An_SRv6_End_BPF_program_runs_on_the_packets_for_its_segment()
    {
        using var obj = Load("lwt-seg6local");
        using var pair = Pair();
        var segment = IPNetwork.Parse("2001:db8:219:2::1/128");
        using var neighbour = new TestPacketSocket(pair.PeerIndex);
        var frame = Frame(segment.BaseAddress, IPAddress.Parse("2001:db8:219:3::1"), segment.BaseAddress);

        using (obj.Programs["end_bpf"].AttachLwtRoute(segment, pair.Name))
            Until(() => neighbour.Send(frame), () => Seen(obj, 0) > 0, "the End.BPF program did not run");

        Assert.Empty(TestRoutes.To(segment));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit)]
    public void A_route_may_have_a_gateway()
    {
        using var obj = Load();
        using var pair = Pair(ipv6: false);
        var destination = IPNetwork.Parse("10.219.2.1/32");
        var gateway = IPAddress.Parse("10.219.1.2");
        using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        using (obj.Programs["route_xmit"].AttachLwtRoute(destination, pair.Name, gateway))
        {
            Assert.Equal(gateway, Assert.Single(TestRoutes.To(destination)).Gateway);
            Until(() => SendTo(sender, destination.BaseAddress), () => Seen(obj, 2) > 0, "lwt_xmit did not run");
        }

        Assert.Empty(TestRoutes.To(destination));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit)]
    public void A_route_may_be_in_another_table()
    {
        using var obj = Load();
        var program = obj.Programs["route_xmit"];
        var destination = IPNetwork.Parse("10.219.0.2/32");

        using (var other = program.AttachLwtRoute(destination, "lo", table: 1000))
        {
            Assert.Equal(1000u, Assert.Single(TestRoutes.To(destination)).Table);
            Assert.Throws<BpfException>(() => program.AttachLwtRoute(destination, "lo", table: 1000).Dispose());
            using (program.AttachLwtRoute(destination, "lo"))
                Assert.Equal(2, TestRoutes.To(destination).Count);
            Assert.Equal(1000u, Assert.Single(TestRoutes.To(destination)).Table);
        }

        Assert.Empty(TestRoutes.To(destination));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit)]
    public void Headroom_comes_off_the_routes_MTU()
    {
        using var obj = Load();
        var program = obj.Programs["route_xmit"];
        var plain = IPNetwork.Parse("10.219.0.3/32");
        var roomy = IPNetwork.Parse("10.219.0.4/32");

        static int Mtu(IPNetwork destination)
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(destination.BaseAddress, 9);
            var mtu = new byte[4];
            socket.GetRawSocketOption(SolIp, IpMtu, mtu);
            return BinaryPrimitives.ReadInt32LittleEndian(mtu);
        }

        using (program.AttachLwtRoute(plain, "lo"))
        using (program.AttachLwtRoute(roomy, "lo", headroom: 64))
            Assert.Equal(Mtu(plain) - 64, Mtu(roomy));
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit)]
    public void Disposing_leaves_a_route_that_has_taken_the_attachments_place()
    {
        var destination = IPNetwork.Parse("10.219.0.5/32");
        var obj = Load();
        try
        {
            var program = obj.Programs["route_xmit"];
            var first = program.AttachLwtRoute(destination, "lo");

            // Replaced by a route that runs nothing: it stays.
            TestRoutes.Replace(destination, Loopback);
            first.Dispose();
            Assert.False(Assert.Single(TestRoutes.To(destination)).Encap);
            TestRoutes.Delete(destination, Loopback);

            // Removed by hand and made again with the same program: the first attachment's Dispose is not the second route's end.
            var older = program.AttachLwtRoute(destination, "lo");
            TestRoutes.Delete(destination, Loopback);
            var newer = program.AttachLwtRoute(destination, "lo");
            older.Dispose();
            Assert.True(Assert.Single(TestRoutes.To(destination)).Encap);

            // The program's handle may go first: the attachment keeps what it needs to name the program.
            obj.Dispose();
            newer.Dispose();
            Assert.Empty(TestRoutes.To(destination));
        }
        finally
        {
            obj.Dispose();
            if (TestRoutes.To(destination).Count != 0)
                TestRoutes.Delete(destination, Loopback);
        }
    }

    [KernelFeatureFact(ProgType = BpfProgType.LwtXmit, Ipv6Loopback = true)]
    public void Disposing_an_IPv6_route_leaves_the_others_to_its_destination()
    {
        using var obj = Load();
        using var pair = Pair(); // its removal takes the routes left here with it
        var program = obj.Programs["route_xmit"];
        var destination = IPNetwork.Parse("2001:db8:219:4::1/128");

        var replaced = program.AttachLwtRoute(destination, pair.Name);
        TestRoutes.Replace(destination, pair.Index);
        replaced.Dispose();
        Assert.False(Assert.Single(TestRoutes.To(destination)).Encap);
        TestRoutes.Delete(destination, pair.Index);

        // A route of a lower metric beside the attachment's: the kernel would remove that one first, were the metric not named.
        var attachment = program.AttachLwtRoute(destination, pair.Name);
        TestRoutes.Add(destination, pair.Index, metric: 512);
        attachment.Dispose();
        var left = Assert.Single(TestRoutes.To(destination));
        Assert.Equal(512u, left.Metric);
        Assert.False(left.Encap);
    }
}
