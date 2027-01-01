using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Nbpf.Core;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Shared;
using Nbpf.Testing;
using Xunit;

namespace Nbpf.Extensions.Hosting.Tests;

/// <summary>Starting and stopping a host, with what is there afterwards asked of the kernel.</summary>
[Collection(HostingKernelCollection.Name)]
public class HostingKernelTests
{
    private static readonly string[] ProgramNames = ["drop_udp", "count_egress", "on_getpgid"];

    /// <summary>The fixture with its three programs attached: to a veth pair's end, to a cgroup and to the tracepoint.</summary>
    private static (string, string?)[] Everything(TestVethPair veth, TestCgroup cgroup) =>
    [
        ("Programs:drop_udp:Interface", veth.Name),
        ("Programs:count_egress:Cgroup", cgroup.Path),
        ("Programs:on_getpgid:Attach", "true"),
    ];

    private static uint Id(HostingSkeleton skeleton, string program) => skeleton.Loaded.Programs[program].GetInfo().Id;

    private static IEnumerable<uint> XdpPrograms(TestVethPair veth) => InterfaceAttachments.Query(veth.Name).Xdp.Select(x => x.ProgramId);

    private static IEnumerable<uint> EgressPrograms(TestCgroup cgroup) =>
        BpfQuery.Cgroup(cgroup.Path, CgroupAttachType.InetEgress).Programs.Select(p => p.ProgramId);

    /// <summary>
    /// Until nothing is attached there. Closing a bpf_link's last descriptor does not detach it at once on every kernel (on 5.10 it is queued to be done),
    /// so that a program can still be there for a moment after the host has stopped.
    /// </summary>
    private static Task Gone(Func<IEnumerable<uint>> attached) => TestHost.Until(() => !attached().Any(), "the programs to be detached");

    /// <summary>Until the kernel has freed the programs, which it does some time after the last thing that held them has gone: nothing runs them then.</summary>
    private static Task Freed(IReadOnlyCollection<uint> programs) =>
        TestHost.Until(() => !BpfProgram.ListIds().Any(programs.Contains), "the programs to be freed");

    private static byte[] Datagram(ushort port) => new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(40000, port).Payload("hello").Build();

    [HostingKernelFact]
    public async Task Start_attaches_what_the_options_say_and_stop_leaves_nothing()
    {
        using var veth = TestVethPair.Create();
        using var cgroup = TestCgroup.Create();
        using var pins = new PinDirectory();
        var (host, log) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting",
        [
            .. Everything(veth, cgroup),
            ("Globals:BlockedPort", "4242"),
            ("Maps:calls:PinPath", pins["calls"]),
            ("Programs:on_getpgid:PinPath", pins["getpgid"]),
        ])));
        using var _ = host;

        await host.StartAsync();

        var skeleton = host.Services.GetRequiredService<HostingSkeleton>();
        var ids = ProgramNames.Select(name => Id(skeleton, name)).ToArray();
        Assert.Contains(Id(skeleton, "drop_udp"), XdpPrograms(veth));
        Assert.Contains(Id(skeleton, "count_egress"), EgressPrograms(cgroup));
        var magic = Getpgid.Magic();
        skeleton.Magic[0] = (ulong)magic;
        await TestHost.Until(
            () =>
            {
                Getpgid.Call(magic);
                return skeleton.Calls[0].Aggregate(0ul, (sum, cpu) => sum + cpu) > 0;
            },
            "the tracepoint program to count a call");
        // The global of the configuration is what the program was verified with.
        Assert.Equal(1u, skeleton.Loaded.Programs["drop_udp"].TestRun(Datagram(4242)));
        Assert.Equal(2u, skeleton.Loaded.Programs["drop_udp"].TestRun(Datagram(13135)));
        Assert.True(File.Exists(pins["calls"]));
        Assert.True(File.Exists(pins["getpgid"]));

        await host.StopAsync();

        await Gone(() => XdpPrograms(veth));
        await Gone(() => EgressPrograms(cgroup));
        Assert.False(File.Exists(pins["calls"]));
        Assert.False(File.Exists(pins["getpgid"]));
        await Freed(ids);
        if (Requirements.KernelVersion("5.8") is null)
            Assert.DoesNotContain(BpfLink.List(), link => ids.Contains(link.ProgramId));
        Assert.Equal(3, log.Bpf.Count(e => e.Id == 7)); // each detached, and said so
        Assert.Single(log.Bpf, e => e.Id == 10);
        Assert.DoesNotContain(log.Bpf, e => e.Id == 9);
    }

    [HostingKernelFact]
    public async Task A_start_that_fails_half_way_leaves_nothing()
    {
        using var cgroup = TestCgroup.Create();
        using var pins = new PinDirectory();
        // count_egress is attached before drop_udp is tried: configuration orders its keys.
        var (host, log) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting",
            ("Programs:count_egress:Cgroup", cgroup.Path),
            ("Programs:drop_udp:Interface", "nbpf-none0"),
            ("Programs:on_getpgid:PinPath", pins["getpgid"]),
            ("Maps:calls:PinPath", pins["calls"]),
            ("KeepPins", "true")))); // which keeps nothing of a start that fails
        using var _ = host;

        var error = await Assert.ThrowsAsync<BpfStartException>(() => host.StartAsync());

        Assert.Equal("Hosting:Programs:drop_udp:Interface", error.ConfigurationKey);
        Assert.Contains("nbpf-none0", error.Message);
        Assert.Contains(log.Bpf, e => e.Id == 4 && e.Message.Contains("count_egress"));
        Assert.Contains(log.Bpf, e => e.Id == 6 && e.Message.Contains("nbpf-none0"));
        await Gone(() => EgressPrograms(cgroup));
        Assert.False(File.Exists(pins["calls"]));
        Assert.False(File.Exists(pins["getpgid"]));
        await TestHost.Until(() => !BpfProgram.List().Any(p => ProgramNames.Contains(p.Name)), "the programs to be freed");
    }

    [HostingKernelFact(RingBuffer = true)]
    public async Task A_failure_in_a_second_object_takes_down_the_first()
    {
        using var veth = TestVethPair.Create();
        using var pins = new PinDirectory();
        var (host, _) = TestHost.Build(services =>
        {
            services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting",
                ("Programs:drop_udp:Interface", veth.Name), ("Maps:calls:PinPath", pins["calls"]), ("Programs:drop_udp:PinPath", pins["program"]),
                ("KeepPins", "true")));
            services.AddBpf<HostingRingSkeleton>(TestHost.Configuration("Ring", ("Programs:on_getpgid:Interface", veth.Name)));
        });
        using var __ = host;

        var error = await Assert.ThrowsAsync<BpfStartException>(() => host.StartAsync());

        Assert.Equal("Ring:Programs:on_getpgid:Interface", error.ConfigurationKey);
        await Gone(() => XdpPrograms(veth));
        // The first object started, but the host did not: what it pinned for this start goes, kept pins or not.
        Assert.False(File.Exists(pins["calls"]));
        Assert.False(File.Exists(pins["program"]));
        await TestHost.Until(() => !BpfProgram.List().Any(p => ProgramNames.Contains(p.Name)), "the programs to be freed");
    }

    // XDP bpf_links are from 5.9.
    [HostingKernelFact(MinKernel = "5.9")]
    public async Task A_start_that_fails_after_taking_over_a_link_leaves_the_earlier_runs_program_in_it()
    {
        using var veth = TestVethPair.Create();
        using var pins = new PinDirectory();
        (string, string?)[] configuration =
            [("Programs:drop_udp:Interface", veth.Name), ("Programs:drop_udp:LinkPinPath", pins["link"]), ("KeepPins", "true")];
        var (first, _) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", configuration)));
        await first.StartAsync();
        await first.StopAsync();
        first.Dispose();
        var earlier = Assert.Single(XdpPrograms(veth));

        // The new version takes the link over, and then fails: on_getpgid comes after drop_udp.
        var (second, log) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(
            TestHost.Configuration("Hosting", [.. configuration, ("Programs:on_getpgid:Interface", veth.Name)])));
        using var _ = second;
        await Assert.ThrowsAsync<BpfStartException>(() => second.StartAsync());

        Assert.Contains(log.Bpf, e => e.Id == 5);
        Assert.Equal([earlier], XdpPrograms(veth));
        Assert.True(File.Exists(pins["link"]));
        BpfFs.Unpin(pins["link"]);
    }

    [HostingKernelFact(MinKernel = "5.9")]
    public async Task A_start_that_fails_after_moving_a_pinned_link_leaves_what_the_earlier_run_left()
    {
        using var old = TestVethPair.Create();
        using var moved = TestVethPair.Create();
        using var pins = new PinDirectory();
        (string, string?)[] Configuration(TestVethPair veth) =>
        [
            ("Programs:drop_udp:Interface", veth.Name), ("Programs:drop_udp:LinkPinPath", pins["link"]), ("Programs:drop_udp:PinPath", pins["program"]),
            ("KeepPins", "true"),
        ];
        var (first, _) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", Configuration(old))));
        await first.StartAsync();
        await first.StopAsync();
        first.Dispose();
        var earlier = Assert.Single(XdpPrograms(old));

        // The new configuration moves the program to another interface, and the host then fails: at a second object, after the first has pinned.
        var (second, _) = TestHost.Build(services =>
        {
            services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", Configuration(moved)));
            services.AddBpf<HostingRingSkeleton>(TestHost.Configuration("Ring", ("Programs:on_getpgid:Interface", moved.Name)));
        });
        using var _ = second;
        await Assert.ThrowsAsync<BpfStartException>(() => second.StartAsync());

        await Gone(() => XdpPrograms(moved));
        Assert.Equal([earlier], XdpPrograms(old));
        Assert.True(File.Exists(pins["link"]));
        using (var program = BpfProgram.Open(pins["program"]))
            Assert.Equal(earlier, program.GetInfo().Id);
        using (var link = BpfLink.Open(pins["link"]))
            Assert.Equal(earlier, link.ProgramId);
        BpfFs.Unpin(pins["link"]);
        BpfFs.Unpin(pins["program"]);
    }

    [HostingKernelFact(MinKernel = "5.9")]
    public async Task A_pinned_link_moves_with_the_configuration()
    {
        using var old = TestVethPair.Create();
        using var moved = TestVethPair.Create();
        using var pins = new PinDirectory();
        (IHost, LogCapture) Build(TestVethPair veth, string keep) => TestHost.Build(services => services.AddBpf<HostingSkeleton>(
            TestHost.Configuration("Hosting", ("Programs:drop_udp:Interface", veth.Name), ("Programs:drop_udp:LinkPinPath", pins["link"]), ("KeepPins", keep))));
        var (first, _) = Build(old, "true");
        await first.StartAsync();
        await first.StopAsync();
        first.Dispose();

        var (second, _) = Build(moved, "false");
        using var __ = second;
        await second.StartAsync();

        await Gone(() => XdpPrograms(old));
        Assert.Equal([Id(second.Services.GetRequiredService<HostingSkeleton>(), "drop_udp")], XdpPrograms(moved));
        await second.StopAsync();
        await Gone(() => XdpPrograms(moved));
        Assert.False(File.Exists(pins["link"]));
    }

    /// <summary>A hosted service that takes the skeleton in its constructor, and looks at the interface as it starts.</summary>
    private sealed class Observer(HostingSkeleton skeleton, TestVethPair veth) : IHostedService
    {
        public bool AttachedAtStart { get; private set; }

        public bool ReadableAtStop { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            AttachedAtStart = XdpPrograms(veth).Contains(Id(skeleton, "drop_udp"));
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            ReadableAtStop = skeleton.Dropped == 0 && XdpPrograms(veth).Any();
            return Task.CompletedTask;
        }
    }

    [HostingKernelFact]
    public async Task The_application_has_the_skeleton_loaded_and_attached_from_its_start_to_its_stop()
    {
        using var veth = TestVethPair.Create();
        var (host, _) = TestHost.Build(services =>
        {
            // Added before the object is: it starts before anything the host adds for it, and stops after.
            services.AddSingleton<Observer>(s => new Observer(s.GetRequiredService<HostingSkeleton>(), veth));
            services.AddSingleton<IHostedService>(s => s.GetRequiredService<Observer>());
            services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", ("Programs:drop_udp:Interface", veth.Name)));
        });
        using var __ = host;

        await host.StartAsync();
        var observer = host.Services.GetRequiredService<Observer>();
        await host.StopAsync();

        Assert.True(observer.AttachedAtStart);
        Assert.True(observer.ReadableAtStop);
        await Gone(() => XdpPrograms(veth));
    }

    [HostingKernelFact]
    public async Task A_host_disposed_without_being_stopped_detaches()
    {
        using var veth = TestVethPair.Create();
        var (host, _) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(
            TestHost.Configuration("Hosting", ("Programs:drop_udp:Interface", veth.Name), ("Programs:drop_udp:Mechanism", "Netlink"))));

        await host.StartAsync();
        Assert.NotEmpty(XdpPrograms(veth));
        host.Dispose(); // a netlink attachment outlives the process unless something detaches it

        await Gone(() => XdpPrograms(veth));
    }

    [HostingKernelFact]
    public async Task What_is_attached_in_code_is_detached_and_named_by_its_program()
    {
        using var veth = TestVethPair.Create();
        var (host, log) = TestHost.Build(services => services.AddBpf<HostingSkeleton>()
            .Attach(skeleton => skeleton.Loaded.Programs["drop_udp"].AttachXdp(veth.Name)));
        using var _ = host;

        await host.StartAsync();
        Assert.NotEmpty(XdpPrograms(veth));
        await host.StopAsync();

        await Gone(() => XdpPrograms(veth));
        Assert.Contains(log.Bpf, e => e.Id == 7 && e.Message.Contains("drop_udp") && e.Message.Contains(veth.Name));
    }

    [HostingKernelFact]
    public async Task A_name_the_object_does_not_have_is_refused_with_its_key()
    {
        var (host, _) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(
            TestHost.Configuration("Hosting", ("Programs:drop_tcp:Attach", "true"))));
        using var __ = host;

        var error = await Assert.ThrowsAsync<BpfStartException>(() => host.StartAsync());

        Assert.Equal("Hosting:Programs:drop_tcp", error.ConfigurationKey);
        Assert.Contains("drop_udp", error.Message);
    }

    [HostingKernelFact]
    public async Task A_pin_the_loader_will_not_take_names_its_key()
    {
        using var pins = new PinDirectory();
        using var other = BpfMap<uint, uint>.Create(BpfMapType.Array, maxEntries: 3);
        other.Pin(pins["calls"]);
        var (host, _) = TestHost.Build(services => services.AddBpf<HostingSkeleton>(
            TestHost.Configuration("Hosting", ("Maps:calls:PinPath", pins["calls"]))));
        using var __ = host;

        var error = await Assert.ThrowsAsync<BpfStartException>(() => host.StartAsync());

        Assert.Equal("Hosting:Maps:calls:PinPath", error.ConfigurationKey);
        Assert.Equal(new BpfPinFailure(pins["calls"], "calls", null), BpfPinFailure.Of(error.InnerException!));
        Assert.True(File.Exists(pins["calls"])); // which this run did not make
    }

    // XDP bpf_links are from 5.9.
    [HostingKernelFact(MinKernel = "5.9")]
    public async Task A_pinned_link_and_map_stay_through_a_restart_when_that_is_asked_for()
    {
        using var veth = TestVethPair.Create();
        using var pins = new PinDirectory();
        (string, string?)[] configuration =
        [
            ("Programs:drop_udp:Interface", veth.Name),
            ("Programs:drop_udp:LinkPinPath", pins["link"]),
            ("Programs:drop_udp:PinPath", pins["program"]),
            ("Maps:magic:PinPath", pins["magic"]),
        ];
        (IHost, LogCapture) Build(string keep) => TestHost.Build(services =>
            services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", [.. configuration, ("KeepPins", keep)])));

        var (first, firstLog) = Build("true");
        await first.StartAsync();
        first.Services.GetRequiredService<HostingSkeleton>().Magic[0] = 42;
        var before = Id(first.Services.GetRequiredService<HostingSkeleton>(), "drop_udp");
        await first.StopAsync();
        first.Dispose();

        // Stopped, and still dropping.
        Assert.Equal([before], XdpPrograms(veth));
        Assert.True(File.Exists(pins["link"]));
        Assert.True(File.Exists(pins["magic"]));
        Assert.Contains(firstLog.Bpf, e => e.Id == 8);

        var (second, secondLog) = Build("false");
        using var _ = second;
        await second.StartAsync();

        var skeleton = second.Services.GetRequiredService<HostingSkeleton>();
        Assert.Contains(secondLog.Bpf, e => e.Id == 5); // taken over, not attached anew
        Assert.Equal([Id(skeleton, "drop_udp")], XdpPrograms(veth));
        Assert.Equal(42ul, skeleton.Magic[0]);

        await second.StopAsync();

        await Gone(() => XdpPrograms(veth));
        Assert.False(File.Exists(pins["link"]));
        Assert.False(File.Exists(pins["program"]));
        // The map's pin was the first run's, which was asked to keep it: a pin this run did not make stays.
        Assert.True(File.Exists(pins["magic"]));
    }
}
