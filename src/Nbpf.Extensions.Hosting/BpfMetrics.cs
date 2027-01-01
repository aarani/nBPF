namespace Nbpf.Extensions.Hosting;

/// <summary>
/// The names of what the package measures with <c>System.Diagnostics.Metrics</c>, for whatever listens: OpenTelemetry's
/// <c>AddMeter(BpfMetrics.MeterName)</c>, <c>dotnet-counters</c> or a <c>MeterListener</c>.
/// </summary>
public static class BpfMetrics
{
    /// <summary>The meter of every instrument here, the counters <see cref="BpfBuilder{TSkeleton}.AddCounter(string, Func{TSkeleton, long}, string, string)"/> makes included.</summary>
    public const string MeterName = "Nbpf.Extensions.Hosting";

    /// <summary>Events taken from a ring or perf buffer (counter, <c>{event}</c>).</summary>
    public const string EventsRead = "nbpf.events.read";

    /// <summary>
    /// Events that were lost (observable counter, <c>{event}</c>): what the kernel says of a perf buffer, and what the application's program counted of a
    /// ring buffer. A ring buffer with no such count has no measurement here, as the kernel keeps none.
    /// </summary>
    public const string EventsLost = "nbpf.events.lost";

    /// <summary>Events whose handler threw (counter, <c>{error}</c>).</summary>
    public const string HandlerErrors = "nbpf.events.handler.errors";

    /// <summary>The tag with the object's name, on every measurement.</summary>
    public const string ObjectTag = "nbpf.object";

    /// <summary>The tag with the map's name, on the measurements of events.</summary>
    public const string MapTag = "nbpf.map";

    /// <summary>The tag with the key, on the measurements of a map counter, unless another is given.</summary>
    public const string KeyTag = "nbpf.map.key";
}
