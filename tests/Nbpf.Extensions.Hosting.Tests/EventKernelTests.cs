using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Nbpf.Extensions.Hosting.Tests;

/// <summary>Events from a kernel's buffers to a handler, and the counts of what was read and lost.</summary>
[Collection(HostingKernelCollection.Name)]
public class EventKernelTests
{
    /// <summary>Keeps the events, and holds the first until it is let go.</summary>
    private sealed class Collector : IBpfEventHandler<CallEvent>
    {
        private readonly ConcurrentQueue<CallEvent> _events = new();

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyCollection<CallEvent> Events => _events;

        public async ValueTask HandleAsync(CallEvent bpfEvent, CancellationToken cancellationToken)
        {
            await Release.Task;
            _events.Enqueue(bpfEvent);
        }
    }

    private static readonly (string, string?)[] Attach = [("Programs:on_getpgid:Attach", "true")];

    private static async Task CallUntil(int magic, Func<bool> done, string what) =>
        await TestHost.Until(
            () =>
            {
                Getpgid.Call(magic);
                return done();
            },
            what);

    [HostingKernelFact]
    public async Task Perf_buffer_events_reach_the_registered_handler()
    {
        var (host, log) = TestHost.Build(services => services
            .AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", Attach))
            .AddPerfBuffer<CallEvent, Collector>(s => s.Events));
        using var _ = host;
        using var metrics = new MetricCapture(host);
        var collector = host.Services.GetRequiredService<Collector>();
        collector.Release.SetResult();
        await host.StartAsync();
        var magic = Getpgid.Magic();
        host.Services.GetRequiredService<HostingSkeleton>().Magic[0] = (ulong)magic;

        await CallUntil(magic, () => collector.Events.Count >= 5, "five events");
        await host.StopAsync();

        Assert.All(collector.Events, e => Assert.Equal((uint)magic, e.Argument));
        Assert.Equal(collector.Events.Count, metrics.Total(BpfMetrics.EventsRead));
        Assert.Contains(log.Bpf, e => e.Id == 15 && e.Message.Contains("map events of Hosting"));
    }

    [HostingKernelFact]
    public async Task What_a_perf_buffer_lost_is_what_the_kernel_says()
    {
        var (host, log) = TestHost.Build(services => services
            .AddBpf<HostingSkeleton>(TestHost.Configuration("Hosting", Attach))
            .AddPerfBuffer<CallEvent, Collector>(s => s.Events, o => o.PerfBufferPagesPerCpu = 1));
        using var _ = host;
        using var metrics = new MetricCapture(host);
        var collector = host.Services.GetRequiredService<Collector>();
        await host.StartAsync();
        var magic = Getpgid.Magic();
        host.Services.GetRequiredService<HostingSkeleton>().Magic[0] = (ulong)magic;

        // The handler holds the first event, and one CPU's page fills.
        Getpgid.CallOnOneCpu(magic, 20_000);
        collector.Release.SetResult();
        // The kernel says what it dropped from a CPU's buffer with the next record that fits in that one, so the calls go on from the same CPU.
        await TestHost.Until(
            () =>
            {
                Getpgid.CallOnOneCpu(magic);
                return metrics.Observe(BpfMetrics.EventsLost).Any(m => m.Value > 0);
            },
            "the kernel to say what was lost");
        await host.StopAsync();

        Assert.Contains(log.Bpf, e => e.Id == 17 && e.Message.Contains("events of map events of Hosting were lost"));
        Assert.True(collector.Events.Count < 20_000);
    }

    [HostingKernelFact(RingBuffer = true)]
    public async Task Ring_buffer_events_reach_the_handler_and_what_was_lost_is_what_the_program_counted()
    {
        var collector = new Collector();
        var (host, log) = TestHost.Build(services => services
            .AddBpf<HostingRingSkeleton>(TestHost.Configuration("Ring", Attach))
            .AddRingBuffer<CallEvent>(
                s => s.Ring, async (e, token) => await collector.HandleAsync(e, token), lost: s => s.Lost));
        using var _ = host;
        using var metrics = new MetricCapture(host);
        await host.StartAsync();
        var skeleton = host.Services.GetRequiredService<HostingRingSkeleton>();
        var magic = Getpgid.Magic();
        skeleton.Magic[0] = (ulong)magic;

        // The handler holds the first event, and the ring's one page fills.
        Getpgid.Call(magic, 2_000);
        var written = skeleton.Loaded.Global<ulong>("written").Value;
        var lost = skeleton.Lost;
        Assert.True(lost > 0, $"{written} events fit a ring of one page");
        var measured = Assert.Single(metrics.Observe(BpfMetrics.EventsLost));
        Assert.Equal(((long)lost, "ring"), (measured.Value, measured.Tags[BpfMetrics.MapTag]));

        collector.Release.SetResult();
        await TestHost.Until(() => (ulong)collector.Events.Count == written - lost, "what fit to be handled");
        await host.StopAsync();

        Assert.Equal((long)(written - lost), metrics.Total(BpfMetrics.EventsRead));
        Assert.Contains(log.Bpf, e => e.Id == 17 && e.Message.Contains("events of map ring of HostingRing were lost"));
    }

    [HostingKernelFact(RingBuffer = true)]
    public async Task A_ring_buffer_that_does_not_say_what_it_carries_is_read_as_the_type_given()
    {
        var collector = new Collector();
        collector.Release.SetResult();
        var (host, _) = TestHost.Build(services => services
            .AddBpf<HostingRawRingSkeleton>(TestHost.Configuration("Ring", Attach))
            .AddRingBuffer<CallEvent>(s => s.Ring, async (e, token) => await collector.HandleAsync(e, token)));
        using var __ = host;
        using var metrics = new MetricCapture(host);
        await host.StartAsync();
        var magic = Getpgid.Magic();
        host.Services.GetRequiredService<HostingRawRingSkeleton>().Loaded.Maps["magic"].AsTyped<uint, ulong>()[0] = (ulong)magic;

        await CallUntil(magic, () => collector.Events.Count >= 3, "three events");
        // No count was given, so nothing is said of lost events: the kernel keeps none for a ring buffer.
        Assert.Empty(metrics.Observe(BpfMetrics.EventsLost));
        await host.StopAsync();

        Assert.All(collector.Events, e => Assert.Equal((uint)magic, e.Argument));
    }
}
