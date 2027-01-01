using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nbpf.Core;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting.Internal;

/// <summary>
/// The background service that reads one buffer and hands its events to the application's handler. It starts after the object is loaded and attached, and
/// stops before it is detached: the event in hand is finished, and no other is taken from the buffer.
/// </summary>
internal abstract class BpfEventService : BackgroundService
{
    private static readonly long LogEvery = Stopwatch.Frequency; // a second

    private readonly CancellationTokenSource _abort = new();
    private readonly BpfEventOptions _options;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly BpfMeter _meter;
    private long _read, _suppressed, _reportedLost, _lastErrorLog, _lastLostCheck, _lastLost;

    protected BpfEventService(string objectName, BpfEventOptions options, BpfMeter meter, IHostApplicationLifetime lifetime, ILoggerFactory loggers)
    {
        ObjectName = objectName;
        _options = options;
        _meter = meter;
        _lifetime = lifetime;
        Logger = loggers.CreateLogger(Log.Category);
    }

    protected ILogger Logger { get; }

    protected string ObjectName { get; }

    protected BpfEventOptions Options => _options;

    /// <summary>The map's name in the object, once the buffer is open.</summary>
    protected string MapName { get; set; } = "";

    /// <summary>The token a handler is given: cancelled when the host's shutdown runs out of time.</summary>
    protected CancellationToken Abort => _abort.Token;

    private TagList Tags => new() { { BpfMetrics.ObjectTag, ObjectName }, { BpfMetrics.MapTag, MapName } };

    /// <summary>Opens the buffer, so that a wrong member or a second consumer fails the host's start.</summary>
    protected abstract void Open();

    /// <summary>Reads until <paramref name="stopping"/> is cancelled or the buffer is disposed.</summary>
    protected abstract Task ReadAsync(CancellationToken stopping);

    /// <summary>How many events were lost so far, or null where nothing counts them.</summary>
    protected abstract long? LostNow();

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        Open();
        _meter.ObserveLost(() =>
        {
            // The last count is kept, so that the counter does not go away once the buffer does.
            if (LostNow() is { } lost)
                _lastLost = lost;
            else if (_lastLost == 0)
                return null;
            return new Measurement<long>(_lastLost, Tags);
        });
        return base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Returns when the reading has ended or the shutdown is out of time, and only in the second case is the handler in hand told to give up. (A callback
        // registered on the token would not do: the base's wait registers after it, runs first and would dispose it before it ran.)
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        if (cancellationToken.IsCancellationRequested)
            await _abort.CancelAsync().ConfigureAwait(false);
        CheckLost(now: true);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Log.ReadingEvents(Logger, MapName, ObjectName);
        try
        {
            await ReadAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            Log.ConsumerFailed(Logger, MapName, ObjectName, e);
            throw; // the host's BackgroundServiceExceptionBehavior decides, which stops it by default
        }
        finally
        {
            Log.StoppedReading(Logger, MapName, ObjectName, Interlocked.Read(ref _read));
        }
    }

    /// <summary>Runs the handler for one event. False when no more events are to be taken.</summary>
    protected async ValueTask<bool> HandleAsync<TEvent>(IBpfEventHandler<TEvent> handler, TEvent bpfEvent) where TEvent : unmanaged
    {
        Interlocked.Increment(ref _read);
        _meter.EventsRead.Add(1, Tags);
        try
        {
            await handler.HandleAsync(bpfEvent, Abort).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Abort.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception e)
        {
            Failed(e);
            if (_options.OnHandlerError == BpfHandlerErrorBehavior.StopHost)
            {
                Log.StoppingHost(Logger, MapName, ObjectName);
                _lifetime.StopApplication();
                return false;
            }
        }
        CheckLost(now: false);
        return true;
    }

    // Every failure is counted; at most one a second is logged, as a handler can fail as fast as events come.
    private void Failed(Exception exception)
    {
        _meter.HandlerErrors.Add(1, Tags);
        var now = Stopwatch.GetTimestamp();
        if (_lastErrorLog != 0 && now - _lastErrorLog < LogEvery)
        {
            _suppressed++;
            return;
        }
        _lastErrorLog = now;
        Log.HandlerFailed(Logger, MapName, ObjectName, _suppressed, exception);
        _suppressed = 0;
    }

    private void CheckLost(bool now)
    {
        var at = Stopwatch.GetTimestamp();
        if (!now && _lastLostCheck != 0 && at - _lastLostCheck < LogEvery)
            return;
        _lastLostCheck = at;
        if (LostNow() is { } lost && lost > _reportedLost)
        {
            Log.EventsLost(Logger, MapName, ObjectName, lost - _reportedLost, lost);
            _reportedLost = lost;
        }
    }

    public override void Dispose()
    {
        _abort.Dispose();
        base.Dispose();
    }
}

internal sealed class BpfRingBufferService<TSkeleton, TEvent>(
    BpfInstance<TSkeleton> instance, Func<TSkeleton, (BpfRingBuf<TEvent> Ring, string Map, bool Owned)> open, IBpfEventHandler<TEvent> handler,
    Func<TSkeleton, ulong>? lost, BpfEventOptions options, BpfMeter meter, IHostApplicationLifetime lifetime, ILoggerFactory loggers)
    : BpfEventService(instance.ObjectName, options, meter, lifetime, loggers)
    where TSkeleton : class, IBpfSkeleton<TSkeleton>
    where TEvent : unmanaged
{
    private BpfRingBuf<TEvent>? _ring;
    private bool _owned;

    protected override void Open() => (_ring, MapName, _owned) = open(instance.Skeleton);

    protected override long? LostNow() =>
        lost is not null && instance.TryUse(skeleton => (long)lost(skeleton), out var count) ? count : null;

    protected override async Task ReadAsync(CancellationToken stopping)
    {
        try
        {
            // An event is taken from the ring by the step that yields it, so that every one taken is handled.
            await foreach (var bpfEvent in _ring!.ReadAllAsync(stopping).ConfigureAwait(false))
            {
                if (!await HandleAsync(handler, bpfEvent).ConfigureAwait(false))
                    break;
            }
        }
        finally
        {
            if (_owned)
                _ring!.Dispose();
        }
    }
}

internal sealed class BpfPerfBufferService<TSkeleton, TEvent>(
    BpfInstance<TSkeleton> instance, Func<TSkeleton, BpfObjectMap> events, IBpfEventHandler<TEvent> handler,
    BpfEventOptions options, BpfMeter meter, IHostApplicationLifetime lifetime, ILoggerFactory loggers)
    : BpfEventService(instance.ObjectName, options, meter, lifetime, loggers)
    where TSkeleton : class, IBpfSkeleton<TSkeleton>
    where TEvent : unmanaged
{
    private BpfPerfBuffer<TEvent>? _buffer;

    protected override void Open()
    {
        var map = events(instance.Skeleton);
        MapName = map.Name;
        _buffer = map.AsPerfBuffer<TEvent>(Options.PerfBufferPagesPerCpu);
    }

    protected override long? LostNow() => _buffer?.LostCount; // the count is read from the consumer, which outlives its buffers

    // The buffer is read on a thread of its own, which waits for the handler: a handler that is slow leaves the events in the buffer, where the kernel counts
    // what does not fit, instead of piling them up here.
    protected override Task ReadAsync(CancellationToken stopping) => Task.Factory.StartNew(
        () =>
        {
            using var done = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            try
            {
                _buffer!.Consume(
                    (int _, scoped ref readonly TEvent bpfEvent, ReadOnlySpan<byte> _) =>
                    {
                        if (!done.IsCancellationRequested && !HandleAsync(handler, bpfEvent).AsTask().GetAwaiter().GetResult())
                            done.Cancel();
                    },
                    done.Token);
            }
            finally
            {
                _buffer!.Dispose();
            }
        },
        CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}
