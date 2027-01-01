using Microsoft.Extensions.Diagnostics.HealthChecks;
using Nbpf.Extensions.Hosting;
using Service;

var builder = Host.CreateApplicationBuilder(args);

// The program is loaded, attached and detached with the host. What to set in it and where to attach it is in appsettings.json.
builder.Services
    .AddBpf<ReportingFirewallSkeleton>(builder.Configuration.GetSection("Firewall"))
    // Every datagram the program reports is handed to DropLogger; the ones it could not report are counted as lost.
    .AddRingBuffer<DroppedDatagram, DropLogger>(firewall => firewall.Drops, lost: firewall => firewall.Unreported)
    // The program's count of what it dropped, as a metric.
    .AddCounter("firewall.packets.dropped", firewall => firewall.Dropped, unit: "{packet}", description: "Datagrams dropped for the blocked port")
    // Healthy while the kernel has the program on the interface.
    .AddHealthCheck("firewall");

// Where the metrics and the health of a worker go is the application's business. These two write them to the log.
builder.Services.AddHostedService<MetricLog>();
builder.Services.AddSingleton<IHealthCheckPublisher, HealthLog>();
builder.Services.Configure<HealthCheckPublisherOptions>(options =>
{
    options.Delay = TimeSpan.FromSeconds(2);
    options.Period = TimeSpan.FromSeconds(10);
});

await builder.Build().RunAsync();
