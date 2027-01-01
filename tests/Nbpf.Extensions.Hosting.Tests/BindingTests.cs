using Microsoft.Extensions.DependencyInjection;
using Nbpf.Core;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Extensions.Hosting.Tests;

/// <summary>What configuration binds to, and what is refused before anything reaches a kernel: these tests need none.</summary>
public class BindingTests
{
    /// <summary>A skeleton that keeps the options it is loaded with and loads nothing.</summary>
    private sealed class Recorded : IBpfSkeleton<Recorded>
    {
        private static readonly AsyncLocal<List<BpfLoadOptions>?> Loads = new();

        static string IBpfSkeleton<Recorded>.ObjectName => "Recorded";

        static IReadOnlyList<BpfConstant> IBpfSkeleton<Recorded>.Constants { get; } =
        [
            new("BlockedPort", "BlockedPort", TypeCode.UInt16), new("enabled", "Enabled", TypeCode.Boolean), new("offset", "Offset", TypeCode.Int32),
            new("wide", "Wide", TypeCode.UInt64),
        ];

        static Recorded IBpfSkeleton<Recorded>.Load(BpfLoadOptions options)
        {
            Loads.Value?.Add(options);
            throw new NotSupportedException("loaded");
        }

        public BpfObject Loaded => throw new NotSupportedException();

        public void Dispose()
        {
        }

        /// <summary>The options the host loads with, for a section of configuration; or why its start failed.</summary>
        public static async Task<(BpfLoadOptions? Options, Exception Error, LogCapture Log)> Start(
            (string, string?)[] configuration, Action<BpfOptions>? configure = null)
        {
            var loads = new List<BpfLoadOptions>();
            Loads.Value = loads;
            var (host, log) = TestHost.Build(services => services.AddBpf<Recorded>(TestHost.Configuration("App:Recorded", configuration), configure));
            using (host)
            {
                var error = await Record.ExceptionAsync(() => host.StartAsync());
                return (loads.SingleOrDefault(), error!, log);
            }
        }
    }

    [Fact]
    public async Task Globals_reach_the_loader_as_the_constants_of_their_types()
    {
        var (options, error, _) = await Recorded.Start(
            [("Globals:blockedport", "9999"), ("Globals:Enabled", "True"), ("Globals:Offset", "-1"), ("Globals:Wide", "0xffffffffffffffff")]);

        Assert.IsType<NotSupportedException>(error);
        Assert.Equal(
            new Dictionary<string, long> { ["BlockedPort"] = 9999, ["enabled"] = 1, ["offset"] = -1, ["wide"] = -1 },
            options!.Constants);
    }

    [Theory]
    [InlineData("BlockedPort", "65536", "ushort")]
    [InlineData("BlockedPort", "-1", "ushort")]
    [InlineData("BlockedPort", "http", "ushort")]
    [InlineData("Enabled", "yes", "true or false")]
    [InlineData("Offset", "2147483648", "int")]
    public async Task A_global_out_of_range_fails_the_start_and_names_the_key(string name, string value, string expected)
    {
        var (options, error, log) = await Recorded.Start([($"Globals:{name}", value)]);

        var failed = Assert.IsType<BpfStartException>(error);
        Assert.Equal($"App:Recorded:Globals:{name}", failed.ConfigurationKey);
        Assert.Contains($"App:Recorded:Globals:{name}: '{value}'", failed.Message);
        Assert.Contains(expected, failed.Message);
        Assert.Null(options);
        Assert.Contains(log.Bpf, e => e.Id == 3 && e.Message.Contains($"App:Recorded:Globals:{name}"));
    }

    [Theory]
    [InlineData("Globals:NoSuchGlobal", "1", "App:Recorded:Globals:NoSuchGlobal")]
    [InlineData("Programs:Filter:Interfce", "eth0", "App:Recorded:Programs:Filter:Interfce")]
    [InlineData("Programs:Filter:Mode", "Fast", "App:Recorded:Programs:Filter:Mode")]
    [InlineData("Programs:Filter:Mode", "2", "App:Recorded:Programs:Filter:Mode")]
    [InlineData("Programs:Filter:Attach", "perhaps", "App:Recorded:Programs:Filter:Attach")]
    [InlineData("Programs:Filter", "eth0", "App:Recorded:Programs:Filter")]
    [InlineData("Maps:counts:Path", "/sys/fs/bpf/x", "App:Recorded:Maps:counts:Path")]
    [InlineData("KeepPins", "sometimes", "App:Recorded:KeepPins")]
    [InlineData("Program:Filter:Interface", "eth0", "App:Recorded:Program")]
    public async Task What_means_nothing_is_refused_with_its_key(string key, string value, string named)
    {
        var (options, error, _) = await Recorded.Start([(key, value)]);

        Assert.Equal(named, Assert.IsType<BpfStartException>(error).ConfigurationKey);
        Assert.Null(options);
    }

    [Theory]
    [InlineData("counts", "/sys/fs/bpf/m", "s:Maps:counts:PinPath")]
    [InlineData("counts", "/sys/fs/bpf/elsewhere", "s:Maps:counts:PinPath")]
    [InlineData(null, "/sys/fs/bpf/m", "s:Maps:counts:PinPath")]
    [InlineData("byname", "/sys/fs/bpf/root/byname", "s:PinRootPath")]
    [InlineData("byname", "/sys/fs/bpf/rooted", null)]
    [InlineData("byname", null, null)]
    public void A_refused_pin_is_traced_to_its_key_by_what_the_loader_says_it_is(string? map, string? path, string? key)
    {
        List<(string? Map, string Path, string Key)> pins = [("counts", "/sys/fs/bpf/m", "s:Maps:counts:PinPath")];

        Assert.Equal(key, BpfConfiguration.PinKey(new BpfPinFailure(path, map, null), pins, "/sys/fs/bpf/root/", "s:PinRootPath"));
    }

    [Fact]
    public void Every_option_binds_by_its_property_name()
    {
        var options = new BpfOptions();

        BpfConfiguration.Bind(TestHost.Configuration("s",
            ("Programs:Filter:Attach", "true"), ("Programs:Filter:Interface", "eth0"), ("Programs:Filter:Cgroup", "/sys/fs/cgroup/a"),
            ("Programs:Filter:NetworkNamespace", "/proc/1/ns/net"), ("Programs:Filter:Mode", "generic"), ("Programs:Filter:Mechanism", "Netlink"),
            ("Programs:Filter:Direction", "Egress"), ("Programs:Filter:AttachType", "InetIngress"), ("Programs:Filter:PinPath", "/sys/fs/bpf/p"),
            ("Programs:Filter:LinkPinPath", "/sys/fs/bpf/l"), ("Maps:counts:PinPath", "/sys/fs/bpf/m"), ("PinRootPath", "/sys/fs/bpf/root"), ("KeepPins", "true")),
            options);

        var program = options.Programs["filter"];
        Assert.Equal(
            (true, "eth0", "/sys/fs/cgroup/a", "/proc/1/ns/net", XdpAttachMode.Generic, "Netlink", "Egress", CgroupAttachType.InetIngress),
            (program.Attach, program.Interface, program.Cgroup, program.NetworkNamespace, program.Mode, program.Mechanism, program.Direction, program.AttachType));
        Assert.Equal(("/sys/fs/bpf/p", "/sys/fs/bpf/l"), (program.PinPath, program.LinkPinPath));
        Assert.Equal("/sys/fs/bpf/m", options.Maps["counts"].PinPath);
        Assert.Equal(("/sys/fs/bpf/root", true), (options.PinRootPath, options.KeepPins));
    }

    [Fact]
    public async Task Code_sets_options_after_configuration()
    {
        var (options, _, _) = await Recorded.Start([("Globals:BlockedPort", "1")], o => o.Globals["BlockedPort"] = "2");

        Assert.Equal(2, options!.Constants!["BlockedPort"]);
    }

    [Fact]
    public async Task The_loaders_own_options_are_kept()
    {
        var reported = new List<BpfFallback>();
        var (options, _, log) = await Recorded.Start([], o => o.Load = new BpfLoadOptions
        {
            Constants = new Dictionary<string, long> { ["other"] = 3 },
            OnFallback = reported.Add,
        });
        options!.OnFallback!(new BpfFallback(BpfFallbackKind.NetlinkAttach, "Filter", "over netlink"));
        options.OnFallback!(new BpfFallback(BpfFallbackKind.HelperReplaced, "Filter", "another helper"));

        Assert.Equal(3, options.Constants!["other"]);
        // What the application asked to be told, it is told; and the host logs it too, by how much it matters.
        Assert.Equal(2, reported.Count);
        Assert.Contains(log.Bpf, e => e is { Id: 12, Level: Microsoft.Extensions.Logging.LogLevel.Warning } && e.Message.Contains("over netlink"));
        Assert.Contains(log.Bpf, e => e is { Id: 13, Level: Microsoft.Extensions.Logging.LogLevel.Information } && e.Message.Contains("another helper"));
    }

    /// <summary>A skeleton whose load the verifier refuses.</summary>
    private sealed class Refused : IBpfSkeleton<Refused>
    {
        static string IBpfSkeleton<Refused>.ObjectName => "Refused";

        static IReadOnlyList<BpfConstant> IBpfSkeleton<Refused>.Constants { get; } = [];

        static Refused IBpfSkeleton<Refused>.Load(BpfLoadOptions options) =>
            throw new Nbpf.Core.Native.BpfVerifierException("R0 !read_ok\nprocessed 1 insns", 13) { ProgramName = "drop_udp" };

        public BpfObject Loaded => throw new NotSupportedException();

        public void Dispose()
        {
        }
    }

    [Fact]
    public async Task A_verifier_refusal_is_logged_with_the_program_and_the_whole_message_and_comes_out_as_thrown()
    {
        var (host, log) = TestHost.Build(services => services.AddBpf<Refused>());
        using (host)
        {
            var refused = await Assert.ThrowsAsync<Nbpf.Core.Native.BpfVerifierException>(() => host.StartAsync());

            var logged = Assert.Single(log.Bpf, e => e.Id == 2);
            Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, logged.Level);
            Assert.Equal($"The kernel refused program drop_udp of Refused: {refused.Message}", logged.Message);
            Assert.Contains("processed 1 insns", logged.Message);
        }
    }

    [Fact]
    public void An_object_is_added_to_a_host_once()
    {
        var services = new ServiceCollection();
        services.AddBpf<Recorded>();

        var again = Assert.Throws<InvalidOperationException>(() => services.AddBpf<Recorded>());

        Assert.Contains("AddBpf<Recorded>", again.Message);
    }

    [Fact]
    public async Task A_host_that_has_not_started_is_not_healthy()
    {
        var (host, _) = TestHost.Build(services => services.AddBpf<Recorded>().AddHealthCheck());
        using (host)
        {
            var report = await host.Services.GetRequiredService<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckService>().CheckHealthAsync();

            var check = report.Entries["nbpf:Recorded"];
            Assert.Equal(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy, check.Status);
            Assert.Contains("not loaded", check.Description);
        }
    }
}
