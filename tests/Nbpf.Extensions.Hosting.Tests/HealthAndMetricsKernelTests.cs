using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.Tests;
using Nbpf.Testing;
using Xunit;

namespace Nbpf.Extensions.Hosting.Tests;

/// <summary>The health check, with programs taken off from outside the host, and the counters of maps and globals.</summary>
[Collection(HostingKernelCollection.Name)]
public class HealthAndMetricsKernelTests
{
    private static async Task<HealthReportEntry> Check(IHost host) =>
        (await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync()).Entries["nbpf:Hosting"];

    private static (IHost Host, LogCapture Log) Build(params (string, string?)[] configuration) => TestHost.Build(services =>
        services.AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", configuration)).AddHealthCheck());

    private static async Task Unhealthy(IHost host, string program, string where)
    {
        HealthReportEntry entry = default;
        await TestHost.Until(() => (entry = Check(host).GetAwaiter().GetResult()).Status == HealthStatus.Unhealthy, "the check to see it");
        Assert.Contains($"Program '{program}' of Hosting", entry.Description);
        Assert.Contains(where, entry.Description);
        Assert.Contains("no longer attached", (string)entry.Data[program]);
    }

    [HostingKernelFact]
    public async Task Healthy_while_attached_and_unhealthy_after_ip_link_set_xdp_off()
    {
        using var veth = TestVethPair.Create();
        var (host, log) = Build(("Programs:drop_udp:Interface", veth.Name), ("Programs:drop_udp:Mechanism", "Netlink"), ("Programs:on_getpgid:Attach", "true"));
        using var _ = host;
        await host.StartAsync();
        Assert.Equal(HealthStatus.Healthy, (await Check(host)).Status);

        // What `ip link set dev <veth> xdp off` asks of the kernel.
        Assert.Equal(0, RtNetlink.SetXdp(veth.Index, RtNetlink.DetachFd, 0).Errno);

        await Unhealthy(host, "drop_udp", veth.Name);
        await host.StopAsync();
        Assert.DoesNotContain(log.Bpf, e => e.Id == 9);
    }

    [HostingKernelFact(MinKernel = "5.9")]
    public async Task Unhealthy_after_the_link_is_detached_from_outside()
    {
        using var veth = TestVethPair.Create();
        var (host, _) = Build(("Programs:drop_udp:Interface", veth.Name));
        using var __ = host;
        await host.StartAsync();
        Assert.Equal(HealthStatus.Healthy, (await Check(host)).Status);
        var program = host.Services.GetRequiredService<HostingSkeleton>().Loaded.Programs["drop_udp"].GetInfo().Id;

        // What `bpftool link detach id <id>` does.
        using (var link = BpfLink.OpenById(BpfLink.List().Single(l => l.ProgramId == program).Id))
            link.Detach();

        await Unhealthy(host, "drop_udp", veth.Name);
        await host.StopAsync();
    }

    [HostingKernelFact]
    public async Task Unhealthy_after_the_cgroup_is_removed()
    {
        using var cgroup = TestCgroup.Create();
        var (host, _) = Build(("Programs:count_egress:Cgroup", cgroup.Path));
        using var __ = host;
        await host.StartAsync();
        Assert.Equal(HealthStatus.Healthy, (await Check(host)).Status);

        Directory.Delete(cgroup.Path);

        await Unhealthy(host, "count_egress", cgroup.Path);
        await host.StopAsync();
    }

    [HostingKernelFact]
    public async Task Unhealthy_after_the_interface_is_deleted()
    {
        var veth = TestVethPair.Create();
        var (host, _) = Build(("Programs:drop_udp:Interface", veth.Name));
        using var __ = host;
        await host.StartAsync();

        veth.Dispose();

        await Unhealthy(host, "drop_udp", veth.Name);
        await host.StopAsync();
    }

    [HostingKernelFact]
    public async Task A_per_CPU_maps_counter_is_the_sum_over_the_CPUs_and_a_globals_is_its_value()
    {
        var (host, _) = TestHost.Build(services => services.AddBpf<HostingSkeleton>()
            .AddCounter("hosting.calls", s => s.Calls, keyTag: "hosting.slot", unit: "{call}")
            .AddCounter("hosting.dropped", s => s.Dropped, unit: "{packet}"));
        using var __ = host;
        using var metrics = new MetricCapture(host);
        await host.StartAsync();
        var skeleton = host.Services.GetRequiredService<HostingSkeleton>();
        // A different count for every CPU, which only their sum gives.
        var perCpu = Enumerable.Range(1, skeleton.Calls.CpuCount).Select(i => (ulong)i * 1000).ToArray();
        skeleton.Calls.Update(1u, perCpu);
        for (var i = 0; i < 3; i++)
            skeleton.Loaded.Programs["drop_udp"].TestRun(
                new PacketBuilder().Ethernet().IPv4("10.0.0.1", "10.0.0.2").Udp(40000, 13135).Payload("hello").Build());

        var calls = metrics.Observe("hosting.calls");
        var dropped = Assert.Single(metrics.Observe("hosting.dropped"));

        Assert.Equal(
            [("0", 0L), ("1", (long)perCpu.Aggregate(0ul, (a, b) => a + b))],
            calls.Select(m => ((string)m.Tags["hosting.slot"]!, m.Value)).Order());
        Assert.All(calls, m => Assert.Equal(("{call}", "Hosting"), (m.Unit, m.Tags[BpfMetrics.ObjectTag])));
        Assert.Equal((3L, "{packet}"), (dropped.Value, dropped.Unit));

        await host.StopAsync();
        // Nothing is read of an object that is not there.
        Assert.Empty(metrics.Observe("hosting.calls"));
        Assert.Empty(metrics.Observe("hosting.dropped"));
    }
}
