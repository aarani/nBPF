using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;
using Xunit;
using Xunit.Sdk;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A fact about a flag of <c>bpf_fib_lookup</c> that not every kernel has. The kernel's BTF says whether it has it: the flags after the first two are
/// in stable series older than the releases that added them, so a release number would skip tests that can run.
/// </summary>
[TraitDiscoverer(KernelTraitDiscoverer.TypeName, KernelTraitDiscoverer.AssemblyName)]
public sealed class FibFlagFactAttribute(string flag) : FactAttribute, ITraitAttribute
{
    private static readonly Lazy<HashSet<string>> Values = new(() =>
        KernelBtf.TryLoadVmlinux(out var btf)
            ? btf.Types.OfType<IBtfEnum>().SelectMany(e => e.Values).Select(v => v.Name).Where(n => n.StartsWith("BPF_FIB_", StringComparison.Ordinal)).ToHashSet()
            : []);

    public override string? Skip
    {
        get => base.Skip
            ?? KernelRequirement.SkipReason(BpfProgType.SchedCls)
            ?? (OperatingSystem.IsLinux() && Environment.OSVersion.Version < new Version(5, 10) ? "needs Linux 5.10" : null)
            ?? (OperatingSystem.IsLinux() && !Values.Value.Contains(flag) ? $"The running kernel has no {flag}." : null);
        set => base.Skip = value;
    }
}

/// <summary>
/// <c>bpf_fib_lookup</c> in a real kernel, against routes, rules and neighbours the test installs: what a tc and an XDP program get for a packet that
/// arrives on a veth. Each test has a network namespace to itself (<see cref="TestRouter"/>).
/// </summary>
/// <remarks>The programs are loaded together with those that redirect, whose helpers arrived in Linux 5.10.</remarks>
public class KernelFibLookupTests
{
    private const int NoSuchDevice = -19, InvalidArgument = -22; // ENODEV, EINVAL

    // out0 and alt0 are two ways out. Their next hops have MAC addresses no interface has: nothing is sent to them.
    private static readonly byte[] OutMac = TestRouter.Mac(3), OutPeerMac = TestRouter.Mac(4), AltMac = TestRouter.Mac(5), AltPeerMac = TestRouter.Mac(6);
    private static readonly byte[] GatewayMac = TestRouter.Mac(7), AltGatewayMac = TestRouter.Mac(8), HostMac = TestRouter.Mac(9);
    private static readonly byte[] NoMac = new byte[6];

    /// <summary>One address family's addresses and prefixes in the router's two ways out.</summary>
    private sealed record Family(
        byte Number, string Source, string Router, int PrefixLength, string OutAddress, string AltAddress, string Gateway, string Silent, string AltGateway,
        string OnLink, string Routed, string RoutedHost, string Unresolved, string UnresolvedHost, string Blackhole, string Unreachable, string Prohibit,
        string Small, string Unlocked, string Nowhere, uint Metric);

    private static readonly Family V4 = new(
        2, "10.0.0.2", "10.0.0.1", 24, "10.1.0.1", "10.2.0.1", "10.1.0.2", "10.1.0.3", "10.2.0.2", "10.1.0.50",
        "192.0.2.0/24", "192.0.2.5", "198.51.100.0/24", "198.51.100.5", "100.64.1", "100.64.2", "100.64.3", "100.64.4", "100.64.6", "203.0.113.5", 0);

    private static readonly Family V6 = new(
        10, "fd00::2", "fd00::1", 64, "fd00:1::1", "fd00:2::1", "fd00:1::2", "fd00:1::3", "fd00:2::2", "fd00:1::50",
        "2001:db8:1::/64", "2001:db8:1::5", "2001:db8:2::/64", "2001:db8:2::5", "2001:db8:b", "2001:db8:c", "2001:db8:d", "2001:db8:e", "2001:db8:6", "2001:db8:f::5",
        1024); // IPv6 gives a route added with no metric this one

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void A_tc_program_looks_up_IPv4_routes() => Routes(V4, xdp: false);

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void A_tc_program_looks_up_IPv6_routes() => Routes(V6, xdp: false);

    [KernelFact(ProgType = BpfProgType.Xdp, MinKernel = "5.10")]
    public void An_XDP_program_looks_up_IPv4_routes() => Routes(V4, xdp: true);

    [KernelFact(ProgType = BpfProgType.Xdp, MinKernel = "5.10")]
    public void An_XDP_program_looks_up_IPv6_routes() => Routes(V6, xdp: true);

    [KernelFact(ProgType = BpfProgType.LwtXmit, MinKernel = "5.10")]
    public void A_route_that_encapsulates_is_not_forwarded()
    {
        using var router = Router();
        using var tunnel = BpfObject.Load(ObjectWriterTests.WriteObject("RouteEncapsulation"));
        using var route = router.AttachLwtRoute(tunnel.Programs["Through"], "100.64.5.0/24", "out0", V4.Gateway);
        using var route6 = router.AttachLwtRoute(tunnel.Programs["Through"], "2001:db8:a::/64", "out0", V6.Gateway);
        router.Attach("Lookup", "in0");

        Assert.Equal(FibLookupResult.UnsuppLwt, Result(Look(router, V4, "100.64.5.5")));
        Assert.Equal(FibLookupResult.UnsuppLwt, Result(Look(router, V6, "2001:db8:a::5")));
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void The_next_hop_of_an_IPv4_route_can_be_an_IPv6_address()
    {
        using var router = Router();
        router.Namespace.Run(() => TestNetlink.AddRoute("192.0.2.128/25", "out0", V6.Gateway));
        router.Attach("Lookup", "in0");

        var report = Look(router, V4, "192.0.2.130");

        Assert.Equal(FibLookupResult.Success, Result(report));
        Assert.Equal(V6.Number, report.Family);
        Assert.Equal(IPAddress.Parse(V6.Gateway), new IPAddress(Bytes(report.Destination)));
        Assert.Equal(router.Index("out0"), report.Ifindex);
        Assert.Equal(GatewayMac, Mac(report.DestinationMac));
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void The_direct_flag_skips_the_rules_and_reads_the_main_table()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Namespace.Run(() =>
            {
                TestNetlink.AddRoute(family.Routed, "alt0", family.AltGateway, table: 100);
                TestNetlink.AddRule(family == V4 ? 4 : 6, 100, destination: family.Routed);
            });
            router.Attach("Lookup", "in0");

            AssertVia(router, family, Look(router, family, family.RoutedHost), alt: true);
            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Direct), alt: false);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void The_output_flag_looks_up_as_a_packet_leaving_by_the_interface_given()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Namespace.Run(() =>
            {
                TestNetlink.AddRoute(family.Routed, "alt0", family.AltGateway, table: 100);
                TestNetlink.AddRule(family == V4 ? 4 : 6, 100, outputInterface: "alt0");
            });
            router.Attach("Lookup", "in0");

            // Only a lookup for the way out has an output interface for the rule to match.
            AssertVia(router, family, Look(router, family, family.RoutedHost), alt: false);
            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Output, ifindex: router.Index("out0")), alt: false);
            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Output, ifindex: router.Index("alt0")), alt: true);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.10")]
    public void The_output_flag_picks_among_routes_of_different_metrics_for_IPv4_only()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Namespace.Run(() => TestNetlink.AddRoute(family.Routed, "alt0", family.AltGateway, metric: 2000));
            router.Attach("Lookup", "in0");

            // The route of out0 has the lower metric. IPv4 takes the interface as the one the route must leave by; IPv6 only prefers it among routes of one
            // metric, so the better route stays.
            var fromAlt = Look(router, family, family.RoutedHost, FibLookupFlags.Output, ifindex: router.Index("alt0"));

            AssertVia(router, family, fromAlt, alt: family == V4);
            Assert.Equal(family == V4 ? 2000u : family.Metric, fromAlt.Metric);
        }
    }

    [FibFlagFact("BPF_FIB_LOOKUP_SKIP_NEIGH")]
    public void The_skip_neigh_flag_gives_the_route_without_the_neighbour()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Attach("Lookup", "in0");

            foreach (var (destination, gateway) in new[] { (family.RoutedHost, family.Gateway), (family.UnresolvedHost, family.Silent) })
            {
                var report = Look(router, family, destination, FibLookupFlags.SkipNeigh);

                Assert.Equal(FibLookupResult.Success, Result(report));
                Assert.Equal(router.Index("out0"), report.Ifindex);
                Assert.Equal(IPAddress.Parse(gateway), Address(report.Destination, family));
                Assert.Equal(NoMac, Mac(report.SourceMac));
                Assert.Equal(NoMac, Mac(report.DestinationMac));
            }
        }
    }

    [FibFlagFact("BPF_FIB_LOOKUP_TBID")]
    public void The_table_flag_reads_the_table_given()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Namespace.Run(() => TestNetlink.AddRoute(family.Routed, "alt0", family.AltGateway, table: 100));
            router.Attach("Lookup", "in0");

            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Direct | FibLookupFlags.Tbid, table: 100), alt: true);
            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Direct), alt: false);
            var empty = Look(router, family, family.RoutedHost, FibLookupFlags.Direct | FibLookupFlags.Tbid, table: 101);
            Assert.Equal(FibLookupResult.NotFwded, Result(empty));
        }
    }

    [FibFlagFact("BPF_FIB_LOOKUP_SRC")]
    public void The_source_flag_gives_the_address_of_the_way_out()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Attach("Lookup", "in0");

            var report = Look(router, family, family.RoutedHost, FibLookupFlags.Src);

            Assert.Equal(FibLookupResult.Success, Result(report));
            Assert.Equal(IPAddress.Parse(family.OutAddress), Address(report.Source, family));
        }
    }

    [FibFlagFact("BPF_FIB_LKUP_RET_NO_SRC_ADDR")]
    public void The_source_flag_says_so_when_there_is_no_address_to_give()
    {
        using var router = new TestRouter(linkLocal: false);
        router.AddVeth("out0", OutMac, "out1", OutPeerMac);
        router.Namespace.Run(() => TestNetlink.AddRoute(V6.Routed, "out0"));
        router.Attach("Lookup", "in0");

        Assert.Equal(FibLookupResult.NoSrcAddr, Result(Look(router, V6, V6.RoutedHost, FibLookupFlags.Src)));
    }

    [FibFlagFact("BPF_FIB_LOOKUP_MARK")]
    public void The_mark_flag_gives_the_mark_to_the_rules()
    {
        foreach (var family in new[] { V4, V6 })
        {
            using var router = Router();
            router.Namespace.Run(() =>
            {
                TestNetlink.AddRoute(family.Routed, "alt0", family.AltGateway, table: 100);
                TestNetlink.AddRule(family == V4 ? 4 : 6, 100, mark: 7);
            });
            router.Attach("Lookup", "in0");

            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Mark, mark: 7), alt: true);
            AssertVia(router, family, Look(router, family, family.RoutedHost, FibLookupFlags.Mark, mark: 8), alt: false);
            AssertVia(router, family, Look(router, family, family.RoutedHost, mark: 7), alt: false); // without the flag, the mark is not given
        }
    }

    private static void Routes(Family family, bool xdp)
    {
        using var router = Router();
        if (xdp)
            router.AttachXdp("LookupXdp", "in0");
        else
            router.Attach("Lookup", "in0");
        var (input, output) = (router.Index("in0"), router.Index("out0"));

        // A route through a neighbour the kernel knows: the interface to send from, the next hop and both MAC addresses.
        var hit = Look(router, family, family.RoutedHost);
        Assert.Equal(FibLookupResult.Success, Result(hit));
        AssertVia(router, family, hit, alt: false);
        Assert.Equal(family.Number, hit.Family);
        Assert.Equal(IPAddress.Parse(family.Source), Address(hit.Source, family)); // without the source flag, the packet's
        Assert.Equal(family.Metric, hit.Metric);
        Assert.Equal(1500u, hit.Mtu);
        Assert.Equal(0, hit.VlanProtocol);
        Assert.Equal(0, hit.VlanTci);

        // A destination on the link itself has no next hop but the destination.
        var onLink = Look(router, family, family.OnLink);
        Assert.Equal(FibLookupResult.Success, Result(onLink));
        Assert.Equal(output, onLink.Ifindex);
        Assert.Equal(IPAddress.Parse(family.OnLink), Address(onLink.Destination, family));
        Assert.Equal(HostMac, Mac(onLink.DestinationMac));

        // A next hop with no neighbour entry: where to send it is known, and no MAC address.
        var unresolved = Look(router, family, family.UnresolvedHost);
        Assert.Equal(FibLookupResult.NoNeigh, Result(unresolved));
        Assert.Equal(output, unresolved.Ifindex);
        Assert.Equal(IPAddress.Parse(family.Silent), Address(unresolved.Destination, family));
        Assert.Equal(NoMac, Mac(unresolved.SourceMac));
        Assert.Equal(NoMac, Mac(unresolved.DestinationMac));

        // What is not forwarded leaves the interface and the destination as they were given.
        foreach (var (destination, expected) in new[]
        {
            (Host(family.Blackhole), FibLookupResult.Blackhole),
            (Host(family.Unreachable), FibLookupResult.Unreachable),
            (Host(family.Prohibit), FibLookupResult.Prohibit),
            (family.Nowhere, FibLookupResult.NotFwded),
            (family.Router, FibLookupResult.NotFwded), // the router's own address is delivered, not forwarded
        })
        {
            var report = Look(router, family, destination);
            Assert.Equal((destination, expected), (destination, Result(report)));
            Assert.Equal(input, report.Ifindex);
            Assert.Equal(IPAddress.Parse(destination), Address(report.Destination, family));
        }

        // The route's MTU is locked at 1280: a longer packet needs fragmenting.
        var small = Host(family.Small);
        var fits = Look(router, family, small, length: 1280);
        Assert.Equal((FibLookupResult.Success, 1280u), (Result(fits), fits.Mtu));
        var tooLong = Look(router, family, small, length: 1400);
        Assert.Equal((FibLookupResult.FragNeeded, 1280u), (Result(tooLong), tooLong.Mtu));

        // Given no length, XDP checks none; a tc program has the kernel check the packet against the device's MTU, which is 1500.
        var unsaid = Look(router, family, small, length: 1400, noLength: true);
        Assert.Equal((FibLookupResult.Success, xdp ? 1280u : 1500u), (Result(unsaid), unsaid.Mtu));

        // A route's MTU that is not locked is one the lookup does not look at: it is the device's.
        var unlocked = Look(router, family, Host(family.Unlocked), length: 1400);
        Assert.Equal((FibLookupResult.Success, 1500u), (Result(unlocked), unlocked.Mtu));

        router.Namespace.Sysctl($"net/ipv{(family == V4 ? 4 : 6)}/conf/in0/forwarding", "0");
        Assert.Equal(FibLookupResult.FwdDisabled, Result(Look(router, family, family.RoutedHost)));
        router.Namespace.Sysctl($"net/ipv{(family == V4 ? 4 : 6)}/conf/in0/forwarding", "1");

        // What is no answer of the routing table is an error.
        Assert.Equal(NoSuchDevice, Look(router, family, family.RoutedHost, ifindex: 1000).Result);
        Assert.Equal(InvalidArgument, Look(router, family, family.RoutedHost, (FibLookupFlags)0x8000_0000).Result);
    }

    /// <summary>The router with its two ways out, their neighbours, and every route of both families.</summary>
    private static TestRouter Router()
    {
        var router = new TestRouter();
        router.AddVeth("out0", OutMac, "out1", OutPeerMac);
        router.AddVeth("alt0", AltMac, "alt1", AltPeerMac);
        router.Namespace.Run(() =>
        {
            TestNetlink.Up("lo");
            foreach (var family in new[] { V4, V6 })
            {
                TestNetlink.AddAddress("in0", $"{family.Router}/{family.PrefixLength}");
                TestNetlink.AddAddress("out0", $"{family.OutAddress}/{family.PrefixLength}");
                TestNetlink.AddAddress("alt0", $"{family.AltAddress}/{family.PrefixLength}");
                TestNetlink.AddNeighbour("out0", family.Gateway, GatewayMac);
                TestNetlink.AddNeighbour("out0", family.OnLink, HostMac);
                TestNetlink.AddNeighbour("alt0", family.AltGateway, AltGatewayMac);
                TestNetlink.AddRoute(family.Routed, "out0", family.Gateway);
                TestNetlink.AddRoute(family.Unresolved, "out0", family.Silent);
                TestNetlink.AddRoute(Prefix(family.Blackhole), type: NetUapi.RTN_BLACKHOLE);
                TestNetlink.AddRoute(Prefix(family.Unreachable), type: NetUapi.RTN_UNREACHABLE);
                TestNetlink.AddRoute(Prefix(family.Prohibit), type: NetUapi.RTN_PROHIBIT);
                TestNetlink.AddRoute(Prefix(family.Small), "out0", family.Gateway, mtu: 1280, lockMtu: true);
                TestNetlink.AddRoute(Prefix(family.Unlocked), "out0", family.Gateway, mtu: 1280);
            }
        });
        return router;
    }

    // The prefixes written without their last part.
    private static string Prefix(string start) => start.Contains(':') ? $"{start}::/64" : $"{start}.0/24";

    private static string Host(string start) => start.Contains(':') ? $"{start}::5" : $"{start}.5";

    private static RouteReport Look(TestRouter router, Family family, string destination, FibLookupFlags flags = default, uint ifindex = 0,
        uint table = 0, uint mark = 0, int length = 0, bool noLength = false) =>
        router.Ask(
            new RouteRequest { Flags = flags, Ifindex = ifindex, Table = table, Mark = mark, NoLength = noLength ? 1u : 0 },
            TestFrame.Udp(TestRouter.InMac, family.Source, destination, length: length));

    /// <summary>The lookup found the route by way of <c>alt0</c>'s gateway, or of <c>out0</c>'s.</summary>
    private static void AssertVia(TestRouter router, Family family, RouteReport report, bool alt)
    {
        Assert.Equal(FibLookupResult.Success, Result(report));
        Assert.Equal(router.Index(alt ? "alt0" : "out0"), report.Ifindex);
        Assert.Equal(IPAddress.Parse(alt ? family.AltGateway : family.Gateway), Address(report.Destination, family));
        Assert.Equal(alt ? AltMac : OutMac, Mac(report.SourceMac));
        Assert.Equal(alt ? AltGatewayMac : GatewayMac, Mac(report.DestinationMac));
    }

    private static FibLookupResult Result(RouteReport report) => (FibLookupResult)report.Result;

    private static byte[] Bytes(Array4<uint> words) => MemoryMarshal.AsBytes((ReadOnlySpan<uint>)words).ToArray();

    private static IPAddress Address(Array4<uint> words, Family family) => new(Bytes(words).AsSpan(0, family == V4 ? 4 : 16));

    private static byte[] Mac(Array6<byte> mac) => ((ReadOnlySpan<byte>)mac).ToArray();
}
