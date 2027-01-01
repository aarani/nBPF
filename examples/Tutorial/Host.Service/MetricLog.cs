using System.Diagnostics.Metrics;
using Nbpf.Extensions.Hosting;

namespace Service;

// Reads the package's metrics every two seconds and writes them to the log, as an exporter such as OpenTelemetry's would send them away.
internal sealed partial class MetricLog(ILogger<MetricLog> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meters) =>
        {
            // The counters that are read when asked for; the others report every event as it happens.
            if (instrument.Meter.Name == BpfMetrics.MeterName && instrument.IsObservable)
                meters.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, _, _) => Measured(instrument.Name, value));
        listener.Start();

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            listener.RecordObservableInstruments();
    }

    [LoggerMessage(LogLevel.Information, "{Instrument} = {Value}")]
    private partial void Measured(string instrument, long value);
}
