using Microsoft.Extensions.Configuration;
using Nbpf.Core;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting.Internal;

/// <summary>What <c>AddBpf</c> and its builder collected for one skeleton class, before the host is built.</summary>
internal sealed class BpfRegistration<TSkeleton>(IConfiguration? configuration) where TSkeleton : class, IBpfSkeleton<TSkeleton>
{
    public IConfiguration? Configuration { get; } = configuration;

    /// <summary>The start of the configuration keys of messages: the section's path, or the object's name for options set in code alone.</summary>
    public string Key { get; } = configuration is IConfigurationSection section ? section.Path : TSkeleton.ObjectName;

    public List<Action<IServiceProvider, BpfOptions>> Configure { get; } = [];

    /// <summary>The attachments made in code.</summary>
    public List<Func<IServiceProvider, TSkeleton, BpfAttachment>> Attach { get; } = [];

    public List<Action<BpfInstance<TSkeleton>, BpfMeter>> Counters { get; } = [];

    /// <summary>The options as configuration and then code set them.</summary>
    public BpfOptions Options(IServiceProvider services)
    {
        var options = new BpfOptions();
        if (Configuration is not null)
            BpfConfiguration.Bind(Configuration, options);
        foreach (var configure in Configure)
            configure(services, options);
        return options;
    }
}
