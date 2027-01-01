---
title: Run it as a service
sidebar_position: 5
---

# Run it as a service

A program that watches or filters a machine usually runs for as long as the machine does. In .NET that is a service of the
[generic host](https://learn.microsoft.com/dotnet/core/extensions/generic-host), and `Nbpf.Extensions.Hosting` makes a BPF object part of one:

- the object is loaded and attached when the host starts, and detached and unloaded when it stops;
- the events of a ring or perf buffer reach a handler of yours;
- loads, attachments, fallbacks and refusals go to `ILogger`;
- events and map counters are `System.Diagnostics.Metrics` instruments;
- a health check asks the kernel whether the programs are still attached.

This page makes the firewall of the tutorial's [chapter 6](../tutorial/firewall.md) into a service, which logs what it drops and exports the count.

## The program

The firewall of chapter 6, with one addition: it writes an event for each datagram it drops to a ring buffer. When the buffer is full the event cannot
be written, and only the program knows it, so it counts those itself.

<!-- sample: examples/Tutorial/Kernel/ReportingFirewall.cs -->
```csharp title="Kernel/ReportingFirewall.cs"
using Nbpf.Kernel;
using Nbpf.Kernel.Structs;

/// <summary>What the program sends for every datagram it drops. The application reads this very type.</summary>
public struct DroppedDatagram
{
    /// <summary>The sender's IPv4 address and port, in the host's byte order.</summary>
    public uint Source;
    public ushort SourcePort;

    /// <summary>The port it was sent to.</summary>
    public ushort Port;
}

// The firewall of chapter 6, which also says what it drops: for an application that wants to log it.
[BpfObject(License = "GPL")]
public static partial class ReportingFirewall
{
    static readonly ushort BlockedPort = 9999;

    static ulong dropped;

    // The datagrams whose event found no room in the ring buffer. Only the program knows of them.
    static ulong unreported;

    [MaxEntries(1 << 16)] static RingBuffer<DroppedDatagram> drops;

    [Xdp]
    public static XdpAction Filter(XdpContext ctx)
    {
        var packet = ctx.Packet;
        if (!packet.TryRead(out Ethhdr eth) || eth.HProto != EtherType.Ip)
            return XdpAction.Pass;
        if (!packet.TryRead(14, out Iphdr ip) || ip.Protocol != IpProto.Udp)
            return XdpAction.Pass;

        if (!packet.TryRead(14 + ip.Ihl * 4, out Udphdr udp))
            return XdpAction.Pass;

        if (udp.Dest != BlockedPort)
            return XdpAction.Pass;

        Atomic.Add(ref dropped, 1);

        DroppedDatagram datagram = default;
        datagram.Source = ip.Saddr;
        datagram.SourcePort = udp.Source;
        datagram.Port = udp.Dest;
        if (!drops.Output(datagram))
            Atomic.Add(ref unreported, 1);

        return XdpAction.Drop;
    }
}
```

## The application

A worker project. It references the project with the program, the loader's meta package, `Nbpf.Extensions.Hosting` and the generic host:

<!-- sample: examples/Tutorial/Host.Service/Host.csproj -->
```xml title="Host/Host.csproj"
<Project Sdk="Microsoft.NET.Sdk.Worker">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <!-- "dotnet publish" makes one native executable, with no .NET to install beside it. -->
    <PublishAot>true</PublishAot>
    <!-- The namespace of the application and of the generated classes: "Host" is the name of the class that builds a host. -->
    <RootNamespace>Service</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Kernel/Kernel.csproj" />
    <PackageReference Include="Nbpf.Userspace.All" Version="0.1.0-preview.6" />
    <PackageReference Include="Nbpf.Extensions.Hosting" Version="0.1.0-preview.6" />
    <PackageReference Include="Microsoft.Extensions.Hosting" Version="10.0.0" />
  </ItemGroup>
</Project>
```

`Nbpf.Extensions.Hosting` is in neither meta package, as it brings `Microsoft.Extensions.*` with it. It is published from the release after
`0.1.0-preview.6`.

`AddBpf` takes the class generated for the program, and what follows adds to it:

<!-- sample: examples/Tutorial/Host.Service/Program.cs -->
```csharp title="Host/Program.cs"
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
```

What to set in the program and where to attach it is configuration:

<!-- sample: examples/Tutorial/Host.Service/appsettings.json -->
```json title="Host/appsettings.json"
{
  "Firewall": {
    "Globals": {
      "BlockedPort": 9999
    },
    "Programs": {
      "Filter": {
        "Interface": "lo"
      }
    }
  }
}
```

The handler of the events is a class that implements `IBpfEventHandler<TEvent>`:

<!-- sample: examples/Tutorial/Host.Service/DropLogger.cs -->
```csharp title="Host/DropLogger.cs"
using System.Buffers.Binary;
using System.Net;
using Nbpf.Extensions.Hosting;

namespace Service;

// The handler of the ring buffer's events. It is a service of the host, so it can ask for others in its constructor.
internal sealed partial class DropLogger(ILogger<DropLogger> logger) : IBpfEventHandler<DroppedDatagram>
{
    public ValueTask HandleAsync(DroppedDatagram datagram, CancellationToken cancellationToken)
    {
        // The program read the address as a number; an IPAddress takes its bytes in the order they were on the wire.
        var source = new IPEndPoint(new IPAddress(BinaryPrimitives.ReverseEndianness(datagram.Source)), datagram.SourcePort);
        Dropped(source, datagram.Port);
        return ValueTask.CompletedTask;
    }

    [LoggerMessage(LogLevel.Information, "Dropped a datagram from {Source} to port {Port}")]
    private partial void Dropped(IPEndPoint source, ushort port);
}
```

The other two classes write the metrics and the health to the log, so that you see them here. `MetricLog` listens to the package's meter, as an
exporter does:

<!-- sample: examples/Tutorial/Host.Service/MetricLog.cs -->
```csharp title="Host/MetricLog.cs"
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
```

<!-- sample: examples/Tutorial/Host.Service/HealthLog.cs -->
```csharp title="Host/HealthLog.cs"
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
```

## Run it

As root, from the project's directory, where `appsettings.json` is:

```bash
cd Host
dotnet build
sudo dotnet bin/Debug/net10.0/Host.dll
```

Send a datagram to the blocked port from another terminal (`echo hello > /dev/udp/127.0.0.1/9999`), then press Ctrl-C. Among the host's own lines:

```text
info: Nbpf.Extensions.Hosting[1]
      Loaded ReportingFirewall: 1 program(s), 3 map(s)
info: Nbpf.Extensions.Hosting[4]
      Attached Filter of ReportingFirewall to interface lo (XDP)
info: Service.DropLogger[...]
      Dropped a datagram from 127.0.0.1:52114 to port 9999
info: Service.MetricLog[...]
      nbpf.events.lost = 0
info: Service.MetricLog[...]
      firewall.packets.dropped = 1
info: Service.HealthLog[...]
      Health of firewall: Healthy. The 1 attachment(s) of ReportingFirewall are in place.
info: Microsoft.Hosting.Lifetime[0]
      Application is shutting down...
info: Nbpf.Extensions.Hosting[15]
      Stopped reading the events of map drops of ReportingFirewall, after 1 of them
info: Nbpf.Extensions.Hosting[7]
      Detached Filter of ReportingFirewall from interface lo (XDP)
info: Nbpf.Extensions.Hosting[10]
      Unloaded ReportingFirewall
```

## Lifetime

- The object is loaded and attached before any other hosted service starts, and detached and unloaded after they have all stopped. Your services can
  read its maps and globals from start to stop: ask for the generated class in a constructor.
- The host detaches in the reverse order of attaching, and unloads objects in the reverse order they were added.
- When the start fails half way, because of a program the verifier refuses, an interface that does not exist or anything else, what was already
  attached, loaded and pinned is undone before the failure comes out. This holds across several objects. What an earlier run left behind
  (`KeepPins`) is not undone: a pinned link the start had taken over gets its program back.
- Closing a bpf_link detaches its program, which some kernels (5.10 among them) finish a moment after the host has stopped.
- A host that is disposed without being stopped detaches too. A process that is killed cannot: a bpf_link is closed by the kernel then, but a netlink or
  `BPF_PROG_ATTACH` attachment (which older kernels use, and which the log warns of) stays.

## Configuration

`AddBpf` takes a configuration section, an `Action<BpfOptions>`, or both; code runs after configuration. No reflection binds it, so it works trimmed.
A key that means nothing, or a value that is wrong, fails the start with a message that begins with the key, as
`Firewall:Globals:BlockedPort: '70000' is not a ushort, which is a whole number from 0 to 65535.` does.

| Key | What it says |
|---|---|
| `Globals:<name>` | The value of a read-only global (a `static readonly` field), set before the verifier sees the program |
| `Programs:<program>:Interface` | The interface of an XDP, tc or netkit program |
| `Programs:<program>:Cgroup` | The cgroup v2 directory of a cgroup program |
| `Programs:<program>:NetworkNamespace` | The network namespace of a flow dissector or sk_lookup program; the process's own when absent |
| `Programs:<program>:Attach` | `true` attaches a program whose section names its target (tracepoint, kprobe, uprobe, USDT, fentry, LSM); `false` keeps one that has a target from being attached |
| `Programs:<program>:Mode`, `Mechanism`, `Direction`, `AttachType` | XDP's mode; the attach mechanism (such as `Netlink` or `Link`); `Ingress` or `Egress` (netkit: `Primary` or `Peer`); a cgroup hook the section does not name |
| `Programs:<program>:PinPath`, `LinkPinPath` | Where the program, and the attachment's bpf_link, are pinned |
| `Maps:<map>:PinPath` | Where the map is pinned; a map pinned there already is used instead of a new one |
| `PinRootPath` | Where maps the object pins by name go (`/sys/fs/bpf`) |
| `KeepPins` | `false`, the default, removes the pins the host made when it stops. `true` keeps them: a map keeps its contents, and a pinned link stays attached until the next start takes it over and replaces its program in one step |

A program that is not listed is loaded and not attached. What options cannot say (a socket, a netfilter hook, a perf event, a struct_ops implementation)
is attached in code, and the host detaches it and checks it like the rest:

```csharp
builder.Services.AddBpf<EventsSkeleton>()
    .Attach(events => events.OnExec.Attach());
```

## Events

`AddRingBuffer` and `AddPerfBuffer` each add a background service that reads one buffer and hands every event to a handler, one at a time: a class
registered as `IBpfEventHandler<TEvent>`, or a function. `AddPerfBuffer<TEvent, THandler>(s => s.Events)` takes the skeleton's perf event array, and its
options set the size of each CPU's buffer (`PerfBufferPagesPerCpu`).

Stopping the host takes no more events from the buffer and lets the handler finish the one it has; its `CancellationToken` is cancelled only when the
host's shutdown runs out of time.

A handler that throws does not stop the host. The failure is logged (at most once a second, with the number that were not) and counted in
`nbpf.events.handler.errors`, and the next event is handled; the one that failed is not given again. To stop the host instead, set
`options.OnHandlerError = BpfHandlerErrorBehavior.StopHost`.

**Lost events.** A handler slower than the program loses events, and what can be said of them depends on the buffer:

- **Perf buffer:** the kernel counts the records it dropped, and that count is the metric and the warning.
- **Ring buffer:** the kernel counts nothing. The program's write fails and only the program knows. Count it there, as `unreported` above does, and give
  the count to `lost:`. Without it, no number of lost events is reported, not even zero.

## Logging

All of the package's messages are in the category `Nbpf.Extensions.Hosting`:

| Id | Name | Level | When |
|---|---|---|---|
| 1 | Loaded | Information | An object was loaded |
| 2 | ProgramRefused | Error | The kernel refused a program: the program's name and the exception's whole message |
| 3 | LoadFailed | Error | Loading failed for another reason, a wrong option included |
| 4 | Attached | Information | A program was attached |
| 5 | TookOver | Information | A link pinned by an earlier run now runs this run's program |
| 6 | AttachFailed | Error | Attaching failed |
| 7 | Detached | Information | A program was detached |
| 8 | LeftAttached | Information | An attachment stays, by its pinned link (`KeepPins`) |
| 9 | CleanupFailed | Error | Something could not be detached or removed as the host stopped |
| 10 | Unloaded | Information | An object was unloaded |
| 11 | PinRemoved | Debug | A pin was removed |
| 12 | Fallback | Warning | A fallback that changes how long an attachment lasts or what can be seen of it |
| 13 | Adaptation | Information | A fallback that does the same another way |
| 14 | ReadingEvents | Debug | A buffer is being read |
| 15 | StoppedReading | Information | Reading stopped, with the number of events read |
| 16 | HandlerFailed | Error | A handler threw |
| 17 | EventsLost | Warning | Events were lost |
| 18 | ConsumerFailed | Critical | Reading a buffer failed |
| 19 | StoppingHost | Critical | A handler threw and `StopHost` was asked for |

A fallback is what the loader does when the kernel lacks what it tries first: netlink in place of a bpf_link for XDP or tc, `BPF_PROG_ATTACH` for a
cgroup, an ioctl for a perf event, a probe for each function in place of one multi-probe link, an older helper, rewritten BTF, and so on
([`BpfFallbackKind`](../../api/Nbpf.Core/BpfFallbackKind.md) lists every one). Without the host, `BpfLoadOptions.OnFallback` is told of the same.

A program the verifier refuses fails the start with a `BpfVerifierException`, and event 2 has its message.

## Metrics

The meter is `Nbpf.Extensions.Hosting` (`BpfMetrics.MeterName`). Every measurement has the tag `nbpf.object`.

| Instrument | Unit | What |
|---|---|---|
| `nbpf.events.read` | `{event}` | Events taken from a buffer; tag `nbpf.map` |
| `nbpf.events.lost` | `{event}` | Events lost, as above; tag `nbpf.map` |
| `nbpf.events.handler.errors` | `{error}` | Events whose handler threw; tag `nbpf.map` |
| *yours* | *yours* | `AddCounter`: a value of the object, or an entry of a map each |

`AddCounter` takes a global, as above, or a map of integers, with a measurement for each key (the tag `nbpf.map.key`, or a name you give). A per-CPU
map's entry is the sum of every CPU's:

```csharp
builder.Services.AddBpf<PacketsSkeleton>(builder.Configuration.GetSection("Packets"))
    .AddCounter("packets.received", packets => packets.ByProtocol, protocol => protocol.ToString(), keyTag: "network.transport", unit: "{packet}");
```

To export them with [OpenTelemetry](https://opentelemetry.io/docs/languages/dotnet/), add its packages to the application
(`OpenTelemetry.Extensions.Hosting` and an exporter) and name the meter. The package itself references none of them.

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter(BpfMetrics.MeterName)
        .AddOtlpExporter());
```

## Health

`AddHealthCheck` adds a check that is healthy while the kernel has every program the host attached where it attached it. It asks the kernel, so it sees
what was done from outside: `ip link set dev lo xdp off`, `bpftool link detach`, a removed cgroup or interface. The description names the program that
is gone. The check needs what asking needs: `CAP_NET_ADMIN` for a cgroup or tc hook.

`Nbpf.Core` has the same question for any attachment: `attachment.QueryState()`.

## Trimming and NativeAOT

The loader and the package use no reflection over your types, and configuration is bound by hand, so an application publishes trimmed or as a native
executable:

```bash
dotnet publish -c Release
cd bin/Release/net10.0/linux-x64/publish
sudo ./Host
```

The tutorial's build does this with every warning an error.
