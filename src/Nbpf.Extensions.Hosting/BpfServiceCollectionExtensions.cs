using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Nbpf.Core.ObjectFile;
using Nbpf.Extensions.Hosting.Internal;

namespace Nbpf.Extensions.Hosting;

/// <summary><c>AddBpf</c>: BPF objects as part of a host.</summary>
public static class BpfServiceCollectionExtensions
{
    /// <summary>
    /// Adds the object of <typeparamref name="TSkeleton"/> to the host. It is loaded when the host starts, and what the options say is attached; as the host
    /// stops, and when its start fails half way, everything is detached and unloaded in the reverse order. Every other hosted service starts after the object
    /// is loaded and attached, and <typeparamref name="TSkeleton"/> can be injected wherever its maps and globals are wanted.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configure">Sets the options in code.</param>
    /// <returns>What adds handlers of events, counters and a health check.</returns>
    public static BpfBuilder<TSkeleton> AddBpf<TSkeleton>(this IServiceCollection services, Action<BpfOptions>? configure = null)
        where TSkeleton : class, IBpfSkeleton<TSkeleton> => Add<TSkeleton>(services, configuration: null, configure);

    /// <summary>Adds the object with options bound from a configuration section, such as <c>builder.Configuration.GetSection("Firewall")</c>.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The section, whose keys are the properties of <see cref="BpfOptions"/>.</param>
    /// <param name="configure">Sets options in code, after the section is bound.</param>
    /// <inheritdoc cref="AddBpf{TSkeleton}(IServiceCollection, Action{BpfOptions})"/>
    public static BpfBuilder<TSkeleton> AddBpf<TSkeleton>(this IServiceCollection services, IConfiguration configuration, Action<BpfOptions>? configure = null)
        where TSkeleton : class, IBpfSkeleton<TSkeleton>
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return Add<TSkeleton>(services, configuration, configure);
    }

    private static BpfBuilder<TSkeleton> Add<TSkeleton>(IServiceCollection services, IConfiguration? configuration, Action<BpfOptions>? configure)
        where TSkeleton : class, IBpfSkeleton<TSkeleton>
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(s => s.ServiceType == typeof(BpfRegistration<TSkeleton>)))
            throw new InvalidOperationException($"AddBpf<{typeof(TSkeleton).Name}> was called already: an object is added to a host once.");

        var registration = new BpfRegistration<TSkeleton>(configuration);
        services.AddMetrics();
        services.AddSingleton(registration);
        services.TryAddSingleton<BpfMeter>();
        services.AddSingleton<BpfInstance<TSkeleton>>();
        services.AddSingleton<IBpfInstance>(provider => provider.GetRequiredService<BpfInstance<TSkeleton>>());
        services.AddSingleton<TSkeleton>(provider => provider.GetRequiredService<BpfInstance<TSkeleton>>().Skeleton);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, BpfHostedService>());

        var builder = new BpfBuilder<TSkeleton>(services, registration);
        if (configure is not null)
            builder.Configure(configure);
        return builder;
    }
}
