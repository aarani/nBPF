using Microsoft.Extensions.Diagnostics.HealthChecks;
using Nbpf.Core;
using Nbpf.Extensions.Hosting.Internal;

namespace Nbpf.Extensions.Hosting;

/// <summary>
/// Healthy while the kernel still has every program the host attached where it attached it. It asks the kernel (<see cref="BpfAttachment.QueryState"/>), so a
/// program taken off from outside (<c>ip link set dev … xdp off</c>, <c>bpftool link detach</c>, a removed cgroup or interface) is seen. The description and
/// the data name the programs that are not where they were put.
/// </summary>
internal sealed class BpfHealthCheck(string objectName, Func<IReadOnlyList<AttachmentStatus>?> query) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var failure = context.Registration.FailureStatus;
        if (query() is not { } attachments)
            return Task.FromResult(new HealthCheckResult(failure, $"{objectName} is not loaded: the host has not started it, or has stopped it."));

        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        var wrong = new List<string>();
        Exception? error = null;
        foreach (var attachment in attachments)
        {
            var said = attachment switch
            {
                { Error: { } e } => $"the kernel could not be asked about {attachment.Target}: {e.Message}",
                { State: BpfAttachmentState.Detached } => $"no longer attached to {attachment.Target}",
                { State: BpfAttachmentState.Unknown } => $"attached to {attachment.Target}, which the kernel cannot be asked about",
                _ => $"attached to {attachment.Target}",
            };
            // One program may be attached more than once.
            data[attachment.Program] = data.TryGetValue(attachment.Program, out var earlier) ? $"{earlier}; {said}" : said;
            error ??= attachment.Error;
            if (attachment.Error is not null || attachment.State == BpfAttachmentState.Detached)
                wrong.Add($"Program '{attachment.Program}' of {objectName}: {said}.");
        }

        return Task.FromResult(wrong.Count > 0
            ? new HealthCheckResult(failure, string.Join(" ", wrong), error, data)
            : HealthCheckResult.Healthy($"The {attachments.Count} attachment(s) of {objectName} are in place.", data));
    }
}
