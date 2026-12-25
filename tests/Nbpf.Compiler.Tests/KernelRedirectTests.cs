using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.Tests;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// <c>bpf_redirect_neigh</c> and <c>bpf_redirect_peer</c> in a real kernel: a frame sent to a router's interface, redirected by a tc program on it, and
/// read where it comes out, in a second network namespace.
/// </summary>
public class KernelRedirectTests
{
    private const long Shot = (long)TcAction.Shot, Redirected = (long)TcAction.Redirect;

    private static readonly byte[] OutMac = TestRouter.Mac(3), FarMac = TestRouter.Mac(4);
    private static readonly byte[] OtherMac = TestRouter.Mac(9); // of a neighbour no interface has: what a passed next hop is told by

    // The router's way out to the far end, which has the next hop's address in both families.
    private const string Out4 = "10.1.0.1/24", Far4 = "10.1.0.2", Other4 = "10.1.0.9";
    private const string Out6 = "fd00:1::1/64", Far6 = "fd00:1::2", Other6 = "fd00:1::9";
    private const string Source4 = "10.0.0.2", Routed4 = "192.0.2.5", Unrouted4 = "203.0.113.5", ViaInet6 = "198.51.100.5";
    private const string Source6 = "fd00::2", Routed6 = "2001:db8:1::5", Unrouted6 = "2001:db8:f::5";

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_neigh_sends_to_the_routes_next_hop_when_it_is_given_none()
    {
        using var network = new TwoNamespaces(neighbours: true);
        network.Router.Attach("Neighbour", "in0");

        foreach (var (source, destination, tag) in new[] { (Source4, Routed4, (byte)1), (Source6, Routed6, (byte)2) })
        {
            var report = network.Redirect(source, destination, tag, hop: null);

            Assert.Equal(Redirected, report.Verdict);
            network.AssertArrived(tag, FarMac, source, destination);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_neigh_sends_to_the_next_hop_it_is_given()
    {
        using var network = new TwoNamespaces(neighbours: true);
        network.Router.Attach("Neighbour", "in0");

        // The route goes by the far end's address; the next hop given is the other one, and no route has to exist at all.
        foreach (var (source, destination, hop, tag) in new[]
        {
            (Source4, Routed4, Other4, (byte)1),
            (Source4, Unrouted4, Other4, (byte)2),
            (Source6, Routed6, Other6, (byte)3),
            (Source6, Unrouted6, Other6, (byte)4),
            (Source4, Routed4, Other6, (byte)5), // an IPv4 packet by way of an IPv6 next hop
        })
        {
            var report = network.Redirect(source, destination, tag, hop);

            Assert.Equal(Redirected, report.Verdict);
            network.AssertArrived(tag, OtherMac, source, destination);
        }

        // An IPv6 packet cannot go by way of an IPv4 one: the helper takes it, and the kernel drops the packet.
        Assert.Equal(Redirected, network.Redirect(Source6, Routed6, tag: 6, Other4).Verdict);
        TestFrame.AssertNone(network.Far, 6);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_neigh_has_the_kernel_resolve_a_next_hop_it_does_not_know()
    {
        foreach (var (source, destination, hop, tag) in new (string, string, string?, byte)[]
        {
            (Source4, Routed4, null, 1),
            (Source4, Unrouted4, Far4, 2),
            (Source6, Routed6, null, 3),
            (Source6, Unrouted6, Far6, 4),
        })
        {
            using var network = new TwoNamespaces(neighbours: false);
            network.Router.Attach("Neighbour", "in0");

            Assert.Equal(Redirected, network.Redirect(source, destination, tag, hop).Verdict);

            // The kernel held the packet while it asked the far end for its address.
            network.AssertArrived(tag, FarMac, source, destination);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_neigh_takes_no_flags()
    {
        using var network = new TwoNamespaces(neighbours: true);
        network.Router.Attach("Neighbour", "in0");

        Assert.Equal(Shot, network.Redirect(Source4, Routed4, tag: 1, hop: null, flags: 1).Verdict);
        Assert.Equal(Shot, network.Redirect(Source4, Routed4, tag: 2, Far4, flags: 1).Verdict);
        TestFrame.AssertNone(network.Far, 1);
        TestFrame.AssertNone(network.Far, 2);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void A_route_lookup_and_redirect_neigh_forward_a_packet()
    {
        using var network = new TwoNamespaces(neighbours: true);
        network.Router.Attach("Forward", "in0");

        foreach (var (source, destination, family, tag) in new[]
        {
            (Source4, Routed4, 2u, (byte)1),
            (Source6, Routed6, 10u, (byte)2),
            (Source4, ViaInet6, 10u, (byte)3), // the route's next hop is an IPv6 address
        })
        {
            var report = network.Forward(source, destination, tag);

            Assert.Equal((FibLookupResult.Success, Redirected), ((FibLookupResult)report.Result, report.Verdict));
            Assert.Equal(family, report.Family);
            network.AssertArrived(tag, FarMac, source, destination);
        }

        var nowhere = network.Forward(Source4, Unrouted4, tag: 4);
        Assert.Equal(FibLookupResult.NotFwded, (FibLookupResult)nowhere.Result);
        TestFrame.AssertNone(network.Far, 4);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void A_route_lookup_with_no_neighbour_entry_and_redirect_neigh_forward_a_packet()
    {
        foreach (var (source, destination, tag) in new[] { (Source4, Routed4, (byte)1), (Source6, Routed6, (byte)2), (Source4, ViaInet6, (byte)3) })
        {
            using var network = new TwoNamespaces(neighbours: false);
            network.Router.Attach("Forward", "in0");

            var report = network.Forward(source, destination, tag);

            Assert.Equal((FibLookupResult.NoNeigh, Redirected), ((FibLookupResult)report.Result, report.Verdict));
            network.AssertArrived(tag, FarMac, source, destination);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_peer_moves_a_packet_into_the_namespace_of_a_veths_peer()
    {
        using var network = new Pods();
        var router = network.Router;
        router.Attach("Leaving", "host0", TcAttachType.Egress);
        var request = new RouteRequest { Target = router.Index("host0") };

        using (router.Attach("Peer", "in0"))
        {
            foreach (var (source, destination, tag) in new[] { (Source4, Pods.Pod4, (byte)1), (Source6, Pods.Pod6, (byte)2) })
            {
                using var listener = network.Listen(destination);

                var report = router.Ask(request, TestFrame.Udp(TestRouter.InMac, source, destination, tag));

                Assert.Equal(Redirected, report.Verdict);
                var frame = TestFrame.Receive(network.Pod, tag);
                Assert.NotNull(frame);
                Assert.Equal(TestFrame.Udp(TestRouter.InMac, source, destination, tag), frame);

                // The pod's stack delivers it, as what came in on its interface.
                IPEndPoint? from = null;
                var payload = listener.Receive(ref from);
                Assert.Equal("nbpf"u8.ToArray(), payload[..4]);
                Assert.Equal(IPAddress.Parse(source), from!.Address);
            }
        }

        // It did not go out of host0: that is what a plain redirect does, which also ends up at the peer.
        Assert.Equal(0ul, router.Left);
        router.Attach("Out", "in0");
        router.Request[0u] = request;
        router.Send(TestFrame.Udp(TestRouter.InMac, Source4, Pods.Pod4, 3));
        Assert.NotNull(TestFrame.Receive(network.Pod, 3));
        Assert.Equal(1ul, router.Left);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_peer_to_what_is_not_a_veth_into_another_namespace_drops_the_packet()
    {
        using var network = new Pods();
        var router = network.Router;
        router.AddVeth("same0", TestRouter.Mac(5), "same1", TestRouter.Mac(6));
        router.Namespace.Run(() => TestNetlink.Up("lo"));
        using var loopback = router.Namespace.Run(() => new TestPacketSocket(TestNetlink.Index("lo")));
        using var same = router.Namespace.Run(() => new TestPacketSocket(TestNetlink.Index("same1")));
        router.Attach("Peer", "in0");

        // The helper takes any interface index and answers the redirect's action; what the target is, the kernel looks at after the program.
        foreach (var (target, tag) in new[]
        {
            (router.Index("lo"), (byte)1), // no peer
            (router.Index("same0"), (byte)2), // a veth whose peer is in the same namespace
            (1000u, (byte)3), // no interface
        })
        {
            var report = router.Ask(new RouteRequest { Target = target }, TestFrame.Udp(TestRouter.InMac, Source4, Pods.Pod4, tag));

            Assert.Equal(Redirected, report.Verdict);
            TestFrame.AssertNone(network.Pod, tag);
            TestFrame.AssertNone(same, tag);
            TestFrame.AssertNone(loopback, tag);
        }

        // Flags, of which it has none, make it answer a drop.
        var flagged = new RouteRequest { Target = router.Index("host0"), RedirectFlags = 1 };
        Assert.Equal(Shot, router.Ask(flagged, TestFrame.Udp(TestRouter.InMac, Source4, Pods.Pod4, 4)).Verdict);
        TestFrame.AssertNone(network.Pod, 4);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void Redirect_peer_from_egress_drops_the_packet()
    {
        using var network = new Pods();
        var router = network.Router;
        router.Attach("Peer", "in1", TcAttachType.Egress);

        var report = router.Ask(new RouteRequest { Target = router.Index("host0") }, TestFrame.Udp(TestRouter.InMac, Source4, Pods.Pod4, 1));

        Assert.Equal(Redirected, report.Verdict);
        TestFrame.AssertNone(network.Pod, 1);
    }

    /// <summary>A router whose way out, <c>out0</c>, ends in a namespace of its own, with the addresses of the next hop there.</summary>
    private sealed class TwoNamespaces : IDisposable
    {
        private readonly TestNetworkNamespace _far = new();

        /// <param name="neighbours">The router knows the MAC addresses of the next hops; without, it has to ask.</param>
        public TwoNamespaces(bool neighbours)
        {
            Router = new TestRouter();
            Router.AddVeth("out0", OutMac, "out1", FarMac, _far);
            _far.Run(() =>
            {
                TestNetlink.AddAddress("out1", $"{Far4}/24");
                TestNetlink.AddAddress("out1", $"{Far6}/64");
            });
            Far = _far.Run(() => new TestPacketSocket(TestNetlink.Index("out1")));
            Router.Namespace.Run(() =>
            {
                TestNetlink.AddAddress("in0", "10.0.0.1/24");
                TestNetlink.AddAddress("in0", "fd00::1/64");
                TestNetlink.AddAddress("out0", Out4);
                TestNetlink.AddAddress("out0", Out6);
                TestNetlink.AddRoute("192.0.2.0/24", "out0", Far4);
                TestNetlink.AddRoute("2001:db8:1::/64", "out0", Far6);
                TestNetlink.AddRoute("198.51.100.0/24", "out0", Far6);
                if (!neighbours)
                    return;
                TestNetlink.AddNeighbour("out0", Far4, FarMac);
                TestNetlink.AddNeighbour("out0", Far6, FarMac);
                TestNetlink.AddNeighbour("out0", Other4, OtherMac);
                TestNetlink.AddNeighbour("out0", Other6, OtherMac);
            });
        }

        public TestRouter Router { get; }

        /// <summary>Every frame the far end of <c>out0</c> receives.</summary>
        public TestPacketSocket Far { get; }

        /// <summary>Sends a packet to the <c>Neighbour</c> program, which redirects it out of <c>out0</c> with <paramref name="hop"/> as the next hop.</summary>
        public RouteReport Redirect(string source, string destination, byte tag, string? hop, uint flags = 0)
        {
            var request = new RouteRequest { Target = Router.Index("out0"), RedirectFlags = flags };
            if (hop is not null)
            {
                var address = IPAddress.Parse(hop);
                request.GiveHop = 1;
                if (address.AddressFamily == AddressFamily.InterNetwork)
                    request.Hop = new BpfRedirNeigh { NhFamily = 2, Ipv4Nh = BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes()) };
                else
                    request.Hop = new BpfRedirNeigh { NhFamily = 10, Ipv6Nh = MemoryMarshal.Read<Array4<uint>>(address.GetAddressBytes()) };
            }

            return Router.Ask(request, TestFrame.Udp(TestRouter.InMac, source, destination, tag));
        }

        /// <summary>Sends a packet to the <c>Forward</c> program, which looks its route up itself.</summary>
        public RouteReport Forward(string source, string destination, byte tag) =>
            Router.Ask(default, TestFrame.Udp(TestRouter.InMac, source, destination, tag));

        /// <summary>The packet came out at the far end as it was sent, with a new Ethernet header: from <c>out0</c> to <paramref name="nextHop"/>.</summary>
        public void AssertArrived(byte tag, byte[] nextHop, string source, string destination)
        {
            var expected = TestFrame.Udp(nextHop, source, destination, tag);
            OutMac.CopyTo(expected, 6);
            var frame = TestFrame.Receive(Far, tag);
            Assert.NotNull(frame);
            Assert.Equal(expected, frame);
        }

        public void Dispose()
        {
            Far.Dispose();
            Router.Dispose();
            _far.Dispose();
        }
    }

    /// <summary>A router with a veth into a namespace of its own, <c>pod0</c> there and <c>host0</c> here, as a container's is.</summary>
    private sealed class Pods : IDisposable
    {
        public const string Pod4 = "10.3.0.2", Pod6 = "fd00:3::2";

        private readonly TestNetworkNamespace _pod = new();

        public Pods()
        {
            Router = new TestRouter();
            Router.AddVeth("host0", TestRouter.Mac(10), "pod0", TestRouter.Mac(11), _pod);
            _pod.Run(() =>
            {
                TestNetlink.AddAddress("pod0", $"{Pod4}/24");
                TestNetlink.AddAddress("pod0", $"{Pod6}/64");
            });
            Pod = _pod.Run(() => new TestPacketSocket(TestNetlink.Index("pod0")));
        }

        public TestRouter Router { get; }

        /// <summary>Every frame <c>pod0</c> receives.</summary>
        public TestPacketSocket Pod { get; }

        /// <summary>A UDP socket in the pod on the test's port.</summary>
        public UdpClient Listen(string address)
        {
            var listener = _pod.Run(() => new UdpClient(new IPEndPoint(IPAddress.Parse(address), RouteAndRedirect.Port)));
            listener.Client.ReceiveTimeout = 10_000;
            return listener;
        }

        public void Dispose()
        {
            Pod.Dispose();
            Router.Dispose();
            _pod.Dispose();
        }
    }
}
