using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nbpf.Core.Native;
using Nbpf.Testing;
using Xunit;

namespace Nbpf.Extensions.Hosting.Tests;

/// <summary>A message the host logged.</summary>
internal sealed record Logged(string Category, LogLevel Level, int Id, string Message);

/// <summary>Keeps what is logged, for a test to look at.</summary>
internal sealed class LogCapture : ILoggerProvider
{
    private readonly ConcurrentQueue<Logged> _entries = new();

    public IReadOnlyList<Logged> Entries => [.. _entries];

    /// <summary>What the package under test logged.</summary>
    public IReadOnlyList<Logged> Bpf => [.. _entries.Where(e => e.Category == "Nbpf.Extensions.Hosting")];

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Logger(LogCapture capture, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            capture._entries.Enqueue(new Logged(category, logLevel, eventId.Id, formatter(state, exception)));
    }
}

/// <summary>A measurement of one of the host's instruments.</summary>
internal sealed record Measured(string Instrument, string? Unit, long Value, IReadOnlyDictionary<string, object?> Tags);

/// <summary>Listens to the instruments of one host's meter: every host has a meter of its own name, which its meter factory tells apart.</summary>
internal sealed class MetricCapture : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly ConcurrentQueue<Measured> _measured = new();

    public MetricCapture(IHost host)
    {
        var factory = host.Services.GetRequiredService<IMeterFactory>();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == BpfMetrics.MeterName && ReferenceEquals(instrument.Meter.Scope, factory))
                listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            _measured.Enqueue(new Measured(instrument.Name, instrument.Unit, value, new Dictionary<string, object?>(tags.ToArray()))));
        _listener.Start();
    }

    /// <summary>What the observable instruments say now.</summary>
    public IReadOnlyList<Measured> Observe(string instrument)
    {
        var before = _measured.Count;
        _listener.RecordObservableInstruments();
        return [.. _measured.Skip(before).Where(m => m.Instrument == instrument)];
    }

    /// <summary>What a counter has added up to since this listens.</summary>
    public long Total(string instrument) => _measured.Where(m => m.Instrument == instrument).Sum(m => m.Value);

    public void Dispose() => _listener.Dispose();
}

internal static class TestHost
{
    /// <summary>A host as an application builds one, with the services added and what it logs kept.</summary>
    public static (IHost Host, LogCapture Log) Build(Action<IServiceCollection> add)
    {
        var builder = Host.CreateApplicationBuilder();
        var log = new LogCapture();
        builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Debug).AddProvider(log);
        add(builder.Services);
        return (builder.Build(), log);
    }

    public static IConfigurationSection Configuration(string section, params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => KeyValuePair.Create($"{section}:{v.Key}", v.Value)))
            .Build()
            .GetSection(section);

    /// <summary>Waits for what another thread or the kernel does; fails after ten seconds.</summary>
    public static async Task Until(Func<bool> done, string what)
    {
        var started = Stopwatch.GetTimestamp();
        while (!done())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"Timed out waiting for {what}.");
            await Task.Delay(20);
        }
    }
}

/// <summary>A test that loads programs: skipped, with the reason, where it cannot.</summary>
public sealed class HostingKernelFactAttribute : FactAttribute
{
    /// <summary>The oldest kernel the test can run on, such as "5.9".</summary>
    public string? MinKernel { get; set; }

    public bool RingBuffer { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? Requirements.All(
            Requirements.Linux(),
            Requirements.ProgramType(BpfProgType.Xdp),
            Requirements.Tracefs(),
            Requirements.BpfFs(),
            Requirements.Cgroup2(),
            MinKernel is { } oldest && OperatingSystem.IsLinux() ? Requirements.KernelVersion(oldest) : null,
            RingBuffer && OperatingSystem.IsLinux() ? Requirements.MapType(BpfMapType.RingBuf) : null);
        set => base.Skip = value;
    }
}

/// <summary>getpgid(2), which the fixtures' tracepoint programs count when its argument is the number the test put in their map.</summary>
internal static class Getpgid
{
    [DllImport("libc")]
    private static extern int getpgid(int pid);

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_getaffinity(int pid, nuint size, [Out] ulong[] mask);

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_setaffinity(int pid, nuint size, ulong[] mask);

    /// <summary>A number no process has, so that each call fails harmlessly, and no other test's.</summary>
    public static int Magic() => Random.Shared.Next(0x40000000, 0x7fff0000);

    public static void Call(int magic, int times = 1)
    {
        for (var i = 0; i < times; i++)
            getpgid(magic);
    }

    /// <summary>The calls made from the lowest of the CPUs this thread may run on: the program runs on the caller's, and a perf buffer is per CPU.</summary>
    public static void CallOnOneCpu(int magic, int times = 1)
    {
        var allowed = new ulong[16]; // cpu_set_t: 1024 bits
        var size = (nuint)(allowed.Length * sizeof(ulong));
        Assert.Equal(0, sched_getaffinity(0, size, allowed));
        var one = new ulong[allowed.Length];
        var first = 0;
        while (allowed[first] == 0)
            first++;
        one[first] = allowed[first] & (~allowed[first] + 1);
        Assert.Equal(0, sched_setaffinity(0, size, one));
        try
        {
            Call(magic, times);
        }
        finally
        {
            Assert.Equal(0, sched_setaffinity(0, size, allowed));
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostingKernelCollection
{
    /// <summary>The kernel tests run one at a time: they look for what is left of a program by its name.</summary>
    public const string Name = "Loads programs";
}
