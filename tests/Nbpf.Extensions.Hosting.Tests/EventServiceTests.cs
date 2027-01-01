using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nbpf.Extensions.Hosting.Internal;
using Xunit;

namespace Nbpf.Extensions.Hosting.Tests;

/// <summary>
/// What the service that reads a buffer does with the handler and with shutdown, with events made here instead of read from a buffer: these tests need no
/// kernel. Reading the buffers themselves is <see cref="EventKernelTests"/>.
/// </summary>
public class EventServiceTests
{
    /// <summary>A consumer that "reads" what is put in its channel.</summary>
    private sealed class Fed(
        System.Threading.Channels.ChannelReader<uint> events, IBpfEventHandler<uint> handler, Func<long?> lost, BpfEventOptions options, BpfMeter meter,
        IHostApplicationLifetime lifetime, ILoggerFactory loggers) : BpfEventService("Fed", options, meter, lifetime, loggers)
    {
        protected override void Open() => MapName = "fed";

        protected override long? LostNow() => lost();

        protected override async Task ReadAsync(CancellationToken stopping)
        {
            // As a buffer is read: the token is looked at before an event is taken, and one taken is handled.
            while (!stopping.IsCancellationRequested && await events.WaitToReadAsync(stopping))
            {
                if (events.TryRead(out var bpfEvent) && !await HandleAsync(handler, bpfEvent))
                    break;
            }
        }
    }

    private sealed class Handler(Func<uint, CancellationToken, ValueTask> handle) : IBpfEventHandler<uint>
    {
        public ValueTask HandleAsync(uint bpfEvent, CancellationToken cancellationToken) => handle(bpfEvent, cancellationToken);
    }

    private static (IHost Host, LogCapture Log, System.Threading.Channels.ChannelWriter<uint> Events) Build(
        Func<uint, CancellationToken, ValueTask> handle, BpfHandlerErrorBehavior onError = default, Func<long?>? lost = null)
    {
        var events = System.Threading.Channels.Channel.CreateUnbounded<uint>();
        var (host, log) = TestHost.Build(services =>
        {
            services.AddMetrics();
            services.AddSingleton<BpfMeter>();
            services.AddSingleton<IHostedService>(s => new Fed(
                events.Reader, new Handler(handle), lost ?? (() => null), new BpfEventOptions { OnHandlerError = onError }, s.GetRequiredService<BpfMeter>(),
                s.GetRequiredService<IHostApplicationLifetime>(), s.GetRequiredService<ILoggerFactory>()));
        });
        return (host, log, events.Writer);
    }

    [Fact]
    public async Task A_handler_that_throws_is_logged_and_counted_and_the_next_event_is_handled()
    {
        var handled = new List<uint>();
        var (host, log, events) = Build((e, _) =>
        {
            if (e % 2 == 1)
                throw new InvalidOperationException("odd");
            handled.Add(e);
            return ValueTask.CompletedTask;
        });
        using var metrics = new MetricCapture(host);
        using (host)
        {
            await host.StartAsync();
            for (uint i = 0; i < 10; i++)
                events.TryWrite(i);
            await TestHost.Until(() => metrics.Total(BpfMetrics.EventsRead) == 10, "ten events");

            Assert.Equal([0u, 2, 4, 6, 8], handled);
            Assert.Equal(5, metrics.Total(BpfMetrics.HandlerErrors));
            // Each failure is counted; the log is not flooded with them.
            var logged = Assert.Single(log.Bpf, e => e.Id == 16);
            Assert.Equal(LogLevel.Error, logged.Level);
            Assert.Contains("map fed of Fed", logged.Message);
            Assert.False(host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
            await host.StopAsync();
        }
    }

    [Fact]
    public async Task A_handler_that_throws_stops_the_host_when_that_is_asked_for()
    {
        var (host, log, events) = Build((_, _) => throw new InvalidOperationException("no"), BpfHandlerErrorBehavior.StopHost);
        using (host)
        {
            await host.StartAsync();
            events.TryWrite(1);
            var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
            await TestHost.Until(() => stopping.IsCancellationRequested, "the host to stop");

            Assert.Contains(log.Bpf, e => e.Id == 19 && e.Level == LogLevel.Critical);
            await host.StopAsync();
        }
    }

    [Fact]
    public async Task Stopping_finishes_the_event_in_hand_and_takes_no_other()
    {
        var entered = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var handled = new List<uint>();
        var cancelled = false;
        var (host, _, events) = Build(async (e, token) =>
        {
            entered.TrySetResult();
            await release.Task;
            cancelled = token.IsCancellationRequested;
            handled.Add(e);
        });
        using (host)
        {
            await host.StartAsync();
            events.TryWrite(1);
            events.TryWrite(2);
            await entered.Task;

            var stop = host.StopAsync();
            await Task.Delay(100);
            Assert.False(stop.IsCompleted);
            release.SetResult();
            await stop;

            Assert.Equal([1u], handled);
            Assert.False(cancelled);
        }
    }

    [Fact]
    public async Task The_handlers_token_is_cancelled_when_the_shutdown_runs_out_of_time()
    {
        var entered = new TaskCompletionSource();
        var cancelled = new TaskCompletionSource();
        var (host, log, events) = Build(async (_, token) =>
        {
            entered.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                cancelled.TrySetResult();
                throw;
            }
        });
        using (host)
        {
            await host.StartAsync();
            events.TryWrite(1);
            await entered.Task;

            using var soon = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            await host.StopAsync(soon.Token);
            await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.DoesNotContain(log.Bpf, e => e.Id == 16);
        }
    }

    [Fact]
    public async Task Lost_events_are_measured_and_logged_only_where_something_counts_them()
    {
        var (host, log, events) = Build((_, _) => ValueTask.CompletedTask, lost: () => 7);
        using var metrics = new MetricCapture(host);
        using (host)
        {
            await host.StartAsync();
            events.TryWrite(1);
            await TestHost.Until(() => log.Bpf.Any(e => e.Id == 17), "the warning");

            var lost = Assert.Single(metrics.Observe(BpfMetrics.EventsLost));
            Assert.Equal((7L, "{event}"), (lost.Value, lost.Unit));
            Assert.Equal(("Fed", "fed"), (lost.Tags[BpfMetrics.ObjectTag], lost.Tags[BpfMetrics.MapTag]));
            Assert.Contains("7 events of map fed of Fed were lost", log.Bpf.First(e => e.Id == 17).Message);
            await host.StopAsync();
        }

        var (uncounted, _, _) = Build((_, _) => ValueTask.CompletedTask);
        using var none = new MetricCapture(uncounted);
        using (uncounted)
        {
            await uncounted.StartAsync();
            Assert.Empty(none.Observe(BpfMetrics.EventsLost)); // not a zero nobody counted
            await uncounted.StopAsync();
        }
    }
}
