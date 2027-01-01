using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nbpf.Core;
using Nbpf.Core.Maps;
using Nbpf.Core.ObjectFile;
using Nbpf.Extensions.Hosting.Internal;

namespace Nbpf.Extensions.Hosting;

/// <summary>
/// What is added to one object of the host: options set in code, attachments made in code, handlers of its events, its maps' counters as metrics and a health
/// check. From <see cref="BpfServiceCollectionExtensions.AddBpf{TSkeleton}(IServiceCollection, Action{BpfOptions})"/>.
/// </summary>
/// <typeparam name="TSkeleton">The class <c>Nbpf.SourceGen</c> generated for the object.</typeparam>
public sealed class BpfBuilder<TSkeleton> where TSkeleton : class, IBpfSkeleton<TSkeleton>
{
    private readonly BpfRegistration<TSkeleton> _registration;

    internal BpfBuilder(IServiceCollection services, BpfRegistration<TSkeleton> registration)
    {
        Services = services;
        _registration = registration;
    }

    public IServiceCollection Services { get; }

    /// <summary>Sets options in code, after what configuration bound.</summary>
    public BpfBuilder<TSkeleton> Configure(Action<BpfOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _registration.Configure.Add((_, options) => configure(options));
        return this;
    }

    /// <summary>Sets options in code, with services of the host.</summary>
    public BpfBuilder<TSkeleton> Configure(Action<IServiceProvider, BpfOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _registration.Configure.Add(configure);
        return this;
    }

    /// <summary>
    /// Attaches in code, for what options do not say (a socket, a netfilter hook, a perf event): <c>Attach(skeleton =&gt; skeleton.Filter.Attach("eth0"))</c>.
    /// The host detaches it as it stops, and its health check asks the kernel about it.
    /// </summary>
    public BpfBuilder<TSkeleton> Attach(Func<TSkeleton, BpfAttachment> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);
        _registration.Attach.Add((_, skeleton) => attach(skeleton));
        return this;
    }

    /// <summary>Attaches in code, with services of the host.</summary>
    public BpfBuilder<TSkeleton> Attach(Func<IServiceProvider, TSkeleton, BpfAttachment> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);
        _registration.Attach.Add(attach);
        return this;
    }

    // ------------------------------------------------------------ events

    /// <summary>Reads a ring buffer in a background service, which hands each event to <typeparamref name="THandler"/>.</summary>
    /// <param name="ring">The skeleton's ring buffer: <c>skeleton =&gt; skeleton.Events</c>.</param>
    /// <param name="lost">
    /// How many events the program could not write, which only the program knows (a global or a map it counts its failed reserves or outputs in): the value of
    /// <see cref="BpfMetrics.EventsLost"/>. Without it nothing says how many were lost, as the kernel keeps no such count for a ring buffer.
    /// </param>
    /// <param name="configure">How they are read.</param>
    public BpfBuilder<TSkeleton> AddRingBuffer<TEvent, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(
        Func<TSkeleton, BpfRingBuf<TEvent>> ring, Func<TSkeleton, ulong>? lost = null, Action<BpfEventOptions>? configure = null)
        where TEvent : unmanaged where THandler : class, IBpfEventHandler<TEvent>
    {
        Services.TryAddSingleton<THandler>();
        return AddRing(Typed(ring), services => services.GetRequiredService<THandler>(), lost, configure);
    }

    /// <summary>Reads a ring buffer whose events are handled by <paramref name="handler"/>.</summary>
    /// <inheritdoc cref="AddRingBuffer{TEvent, THandler}(Func{TSkeleton, BpfRingBuf{TEvent}}, Func{TSkeleton, ulong}, Action{BpfEventOptions})"/>
    public BpfBuilder<TSkeleton> AddRingBuffer<TEvent>(
        Func<TSkeleton, BpfRingBuf<TEvent>> ring, Func<TEvent, CancellationToken, ValueTask> handler, Func<TSkeleton, ulong>? lost = null,
        Action<BpfEventOptions>? configure = null) where TEvent : unmanaged
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddRing(Typed(ring), _ => new DelegateHandler<TEvent>(handler), lost, configure);
    }

    /// <summary>
    /// Reads a ring buffer that does not say what it carries (a <c>RingBuffer</c> without an event type), whose member is the map itself:
    /// <c>skeleton =&gt; skeleton.Events</c>.
    /// </summary>
    /// <inheritdoc cref="AddRingBuffer{TEvent, THandler}(Func{TSkeleton, BpfRingBuf{TEvent}}, Func{TSkeleton, ulong}, Action{BpfEventOptions})"/>
    public BpfBuilder<TSkeleton> AddRingBuffer<TEvent, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(
        Func<TSkeleton, BpfObjectMap> ring, Func<TSkeleton, ulong>? lost = null, Action<BpfEventOptions>? configure = null)
        where TEvent : unmanaged where THandler : class, IBpfEventHandler<TEvent>
    {
        Services.TryAddSingleton<THandler>();
        return AddRing(Untyped<TEvent>(ring), services => services.GetRequiredService<THandler>(), lost, configure);
    }

    /// <summary>Reads a ring buffer that does not say what it carries, whose events are handled by <paramref name="handler"/>.</summary>
    /// <inheritdoc cref="AddRingBuffer{TEvent, THandler}(Func{TSkeleton, BpfRingBuf{TEvent}}, Func{TSkeleton, ulong}, Action{BpfEventOptions})"/>
    public BpfBuilder<TSkeleton> AddRingBuffer<TEvent>(
        Func<TSkeleton, BpfObjectMap> ring, Func<TEvent, CancellationToken, ValueTask> handler, Func<TSkeleton, ulong>? lost = null,
        Action<BpfEventOptions>? configure = null) where TEvent : unmanaged
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddRing(Untyped<TEvent>(ring), _ => new DelegateHandler<TEvent>(handler), lost, configure);
    }

    /// <summary>
    /// Reads a perf buffer (a perf event array) in a background service, which hands each event to <typeparamref name="THandler"/>. The kernel says how many
    /// records were lost (<see cref="BpfMetrics.EventsLost"/>).
    /// </summary>
    /// <param name="events">The skeleton's perf event array: <c>skeleton =&gt; skeleton.Events</c>.</param>
    /// <param name="configure">How they are read.</param>
    public BpfBuilder<TSkeleton> AddPerfBuffer<TEvent, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(
        Func<TSkeleton, BpfObjectMap> events, Action<BpfEventOptions>? configure = null)
        where TEvent : unmanaged where THandler : class, IBpfEventHandler<TEvent>
    {
        Services.TryAddSingleton<THandler>();
        return AddPerf<TEvent>(events, services => services.GetRequiredService<THandler>(), configure);
    }

    /// <summary>Reads a perf buffer whose events are handled by <paramref name="handler"/>.</summary>
    /// <inheritdoc cref="AddPerfBuffer{TEvent, THandler}(Func{TSkeleton, BpfObjectMap}, Action{BpfEventOptions})"/>
    public BpfBuilder<TSkeleton> AddPerfBuffer<TEvent>(
        Func<TSkeleton, BpfObjectMap> events, Func<TEvent, CancellationToken, ValueTask> handler, Action<BpfEventOptions>? configure = null)
        where TEvent : unmanaged
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddPerf<TEvent>(events, _ => new DelegateHandler<TEvent>(handler), configure);
    }

    private static Func<TSkeleton, (BpfRingBuf<TEvent>, string, bool)> Typed<TEvent>(Func<TSkeleton, BpfRingBuf<TEvent>> ring) where TEvent : unmanaged
    {
        ArgumentNullException.ThrowIfNull(ring);
        return skeleton =>
        {
            var buffer = ring(skeleton);
            // The map's name, for messages and tags: the map the buffer's descriptor is of.
            var name = skeleton.Loaded.Maps.FirstOrDefault(m => ReferenceEquals(m.Value.Handle, buffer.Handle)).Key ?? "ringbuf";
            return (buffer, name, false); // the skeleton's own, which it disposes
        };
    }

    private static Func<TSkeleton, (BpfRingBuf<TEvent>, string, bool)> Untyped<TEvent>(Func<TSkeleton, BpfObjectMap> ring) where TEvent : unmanaged
    {
        ArgumentNullException.ThrowIfNull(ring);
        return skeleton =>
        {
            var map = ring(skeleton);
            return (map.AsRingBuf<TEvent>(), map.Name, true);
        };
    }

    private BpfBuilder<TSkeleton> AddRing<TEvent>(
        Func<TSkeleton, (BpfRingBuf<TEvent>, string, bool)> open, Func<IServiceProvider, IBpfEventHandler<TEvent>> handler,
        Func<TSkeleton, ulong>? lost, Action<BpfEventOptions>? configure) where TEvent : unmanaged
    {
        var options = new BpfEventOptions();
        configure?.Invoke(options);
        Services.AddSingleton<IHostedService>(services => new BpfRingBufferService<TSkeleton, TEvent>(
            services.GetRequiredService<BpfInstance<TSkeleton>>(), open, handler(services), lost, options, services.GetRequiredService<BpfMeter>(),
            services.GetRequiredService<IHostApplicationLifetime>(), services.GetRequiredService<ILoggerFactory>()));
        return this;
    }

    private BpfBuilder<TSkeleton> AddPerf<TEvent>(
        Func<TSkeleton, BpfObjectMap> events, Func<IServiceProvider, IBpfEventHandler<TEvent>> handler, Action<BpfEventOptions>? configure)
        where TEvent : unmanaged
    {
        ArgumentNullException.ThrowIfNull(events);
        var options = new BpfEventOptions();
        configure?.Invoke(options);
        Services.AddSingleton<IHostedService>(services => new BpfPerfBufferService<TSkeleton, TEvent>(
            services.GetRequiredService<BpfInstance<TSkeleton>>(), events, handler(services), options, services.GetRequiredService<BpfMeter>(),
            services.GetRequiredService<IHostApplicationLifetime>(), services.GetRequiredService<ILoggerFactory>()));
        return this;
    }

    private sealed class DelegateHandler<TEvent>(Func<TEvent, CancellationToken, ValueTask> handle) : IBpfEventHandler<TEvent> where TEvent : unmanaged
    {
        public ValueTask HandleAsync(TEvent bpfEvent, CancellationToken cancellationToken) => handle(bpfEvent, cancellationToken);
    }

    // ------------------------------------------------------------ metrics

    /// <summary>
    /// A counter of the host's meter (<see cref="BpfMetrics.MeterName"/>) that reads a value of the object when it is observed: a global the program counts in,
    /// such as <c>skeleton =&gt; skeleton.Dropped</c>.
    /// </summary>
    /// <param name="name">The instrument's name, by OpenTelemetry's conventions: lower case, with dots between the parts, such as <c>firewall.packets.dropped</c>.</param>
    /// <param name="value">The count, which only grows.</param>
    /// <param name="unit">The unit, such as <c>{packet}</c> or <c>By</c>.</param>
    /// <param name="description">What it counts.</param>
    public BpfBuilder<TSkeleton> AddCounter(string name, Func<TSkeleton, long> value, string? unit = null, string? description = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(value);
        _registration.Counters.Add((instance, meter) => meter.Meter.CreateObservableCounter(
            name,
            () => instance.TryUse(value, out var count)
                ? [new Measurement<long>(count, new KeyValuePair<string, object?>(BpfMetrics.ObjectTag, instance.ObjectName))]
                : Array.Empty<Measurement<long>>(),
            unit, description));
        return this;
    }

    /// <inheritdoc cref="AddCounter(string, Func{TSkeleton, long}, string, string)"/>
    public BpfBuilder<TSkeleton> AddCounter(string name, Func<TSkeleton, ulong> value, string? unit = null, string? description = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return AddCounter(name, skeleton => long.CreateSaturating(value(skeleton)), unit, description);
    }

    /// <summary>
    /// A counter for each entry of a map, read when it is observed, with the entry's key as the tag <paramref name="keyTag"/>. Each observation reads the whole
    /// map, so it is for the small maps that hold counters.
    /// </summary>
    /// <param name="name">The instrument's name.</param>
    /// <param name="map">The skeleton's map: <c>skeleton =&gt; skeleton.ByProtocol</c>.</param>
    /// <param name="key">The tag's value for a key; the key's own text by default.</param>
    /// <param name="keyTag">The tag's name.</param>
    /// <param name="unit">The unit, such as <c>{packet}</c>.</param>
    /// <param name="description">What it counts.</param>
    public BpfBuilder<TSkeleton> AddCounter<TKey, TValue>(
        string name, Func<TSkeleton, BpfMap<TKey, TValue>> map, Func<TKey, string>? key = null, string keyTag = BpfMetrics.KeyTag, string? unit = null,
        string? description = null) where TKey : unmanaged where TValue : unmanaged, IBinaryInteger<TValue>
    {
        ArgumentNullException.ThrowIfNull(map);
        return AddMapCounter(name, skeleton => map(skeleton).ReadAll()
            .Select(entry => (entry.Key, long.CreateSaturating(entry.Value))), key, keyTag, unit, description);
    }

    /// <summary>The same for a per-CPU map: each entry's value is the sum of every CPU's.</summary>
    /// <inheritdoc cref="AddCounter{TKey, TValue}(string, Func{TSkeleton, BpfMap{TKey, TValue}}, Func{TKey, string}, string, string, string)"/>
    public BpfBuilder<TSkeleton> AddCounter<TKey, TValue>(
        string name, Func<TSkeleton, BpfPerCpuMap<TKey, TValue>> map, Func<TKey, string>? key = null, string keyTag = BpfMetrics.KeyTag, string? unit = null,
        string? description = null) where TKey : unmanaged where TValue : unmanaged, IBinaryInteger<TValue>
    {
        ArgumentNullException.ThrowIfNull(map);
        return AddMapCounter(name, skeleton => map(skeleton).ReadAll()
            .Select(entry =>
            {
                var sum = Int128.Zero;
                foreach (var value in entry.Value)
                    sum += Int128.CreateSaturating(value);
                return (entry.Key, long.CreateSaturating(sum));
            }), key, keyTag, unit, description);
    }

    private BpfBuilder<TSkeleton> AddMapCounter<TKey>(
        string name, Func<TSkeleton, IEnumerable<(TKey Key, long Value)>> read, Func<TKey, string>? key, string keyTag, string? unit, string? description)
        where TKey : unmanaged
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(keyTag);
        _registration.Counters.Add((instance, meter) => meter.Meter.CreateObservableCounter(
            name,
            () => instance.TryUse(skeleton => read(skeleton).Select(entry => new Measurement<long>(
                    entry.Value,
                    new KeyValuePair<string, object?>(BpfMetrics.ObjectTag, instance.ObjectName),
                    new KeyValuePair<string, object?>(keyTag, key is null ? Convert.ToString(entry.Key, CultureInfo.InvariantCulture) : key(entry.Key)))).ToArray(),
                out var measurements) ? measurements : [],
            unit, description));
        return this;
    }

    // ------------------------------------------------------------ health

    /// <summary>
    /// A health check that is healthy while the kernel has every program the host attached where it attached it, and that names the ones it has not.
    /// </summary>
    /// <param name="name">The check's name; <c>nbpf:&lt;object&gt;</c> by default.</param>
    /// <param name="failureStatus">What a program that is not where it was put makes the check; <see cref="HealthStatus.Unhealthy"/> by default.</param>
    /// <param name="tags">The check's tags.</param>
    public BpfBuilder<TSkeleton> AddHealthCheck(string? name = null, HealthStatus? failureStatus = null, IEnumerable<string>? tags = null)
    {
        Services.AddHealthChecks().Add(new HealthCheckRegistration(
            name ?? $"nbpf:{TSkeleton.ObjectName}",
            services =>
            {
                var instance = services.GetRequiredService<BpfInstance<TSkeleton>>();
                return new BpfHealthCheck(instance.ObjectName, instance.Query);
            },
            failureStatus,
            tags));
        return this;
    }
}
