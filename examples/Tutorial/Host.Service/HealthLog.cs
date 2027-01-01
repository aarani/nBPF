using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Service;

// Writes what the health checks say to the log. A web application would answer a probe with it instead: app.MapHealthChecks("/health").
internal sealed partial class HealthLog(ILogger<HealthLog> logger) : IHealthCheckPublisher
{
    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        foreach (var (name, entry) in report.Entries)
            Checked(name, entry.Status, entry.Description);
        return Task.CompletedTask;
    }

    [LoggerMessage(LogLevel.Information, "Health of {Name}: {Status}. {Description}")]
    private partial void Checked(string name, HealthStatus status, string? description);
}
