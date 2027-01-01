using Microsoft.Extensions.Hosting;

namespace Nbpf.Extensions.Hosting.Internal;

/// <summary>
/// Starts every registered object, in the order they were added, and stops them in the reverse one. It does so in the lifecycle's first and last steps:
/// every other hosted service starts with the programs loaded and attached, and can still read their maps while it stops.
/// </summary>
internal sealed class BpfHostedService(IEnumerable<IBpfInstance> instances) : IHostedLifecycleService, IDisposable
{
    private readonly IBpfInstance[] _instances = [.. instances];

    public Task StartingAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (var instance in _instances)
                instance.Start(cancellationToken);
            foreach (var instance in _instances)
                instance.Commit();
        }
        catch
        {
            StopAll();
            throw;
        }
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken)
    {
        StopAll();
        return Task.CompletedTask;
    }

    private void StopAll()
    {
        for (var i = _instances.Length - 1; i >= 0; i--)
            _instances[i].Stop();
    }

    // A host whose start failed in another service, or that is disposed without being stopped, still detaches: netlink attachments would outlive the process.
    public void Dispose() => StopAll();
}
