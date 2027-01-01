using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Nbpf.Extensions.Hosting.Internal;

/// <summary>The instruments of one host.</summary>
internal sealed class BpfMeter
{
    private readonly ConcurrentBag<Func<Measurement<long>?>> _lost = [];

    public BpfMeter(IMeterFactory factory)
    {
        Meter = factory.Create(BpfMetrics.MeterName);
        EventsRead = Meter.CreateCounter<long>(BpfMetrics.EventsRead, "{event}", "Events taken from a ring or perf buffer.");
        HandlerErrors = Meter.CreateCounter<long>(BpfMetrics.HandlerErrors, "{error}", "Events whose handler threw.");
        Meter.CreateObservableCounter(BpfMetrics.EventsLost, Lost, "{event}", "Events lost: written faster than they were read.");
    }

    public Meter Meter { get; }

    public Counter<long> EventsRead { get; }

    public Counter<long> HandlerErrors { get; }

    /// <summary>Adds a source of <see cref="BpfMetrics.EventsLost"/>; it says null when it has nothing to say.</summary>
    public void ObserveLost(Func<Measurement<long>?> source) => _lost.Add(source);

    private List<Measurement<long>> Lost()
    {
        var measurements = new List<Measurement<long>>();
        foreach (var source in _lost)
        {
            if (source() is { } measurement)
                measurements.Add(measurement);
        }
        return measurements;
    }
}
