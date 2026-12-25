using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// A Linux fact that also needs the running kernel to offer a map type and/or a
/// program type, found by the feature probes; skipped (not failed) otherwise. This is
/// what lets one suite run unchanged across kernels: on 5.4 the ring buffer tests
/// skip, and under Apple container's default kernel (no tracepoint programs) the
/// object-load tests do. <see cref="Tracefs"/> also requires tracefs to be mounted,
/// for tests that attach to tracepoints (eng/test-linux.sh and the QEMU guest mount it),
/// <see cref="Pinning"/> a BPF filesystem mounted at /sys/fs/bpf,
/// <see cref="Cgroup2"/> a cgroup v2 mount, for tests that attach to a cgroup, and
/// <see cref="Ipv6Loopback"/> a usable ::1, for tests that need IPv6 traffic (containers
/// often run without it). <see cref="KernelFeatureFactAttribute.MinKernel"/> is for what no probe shows: how a kernel behaves from a release on.
/// </summary>
public sealed class KernelFeatureFactAttribute : FactAttribute
{
    public BpfMapType MapType { get; set; }
    public BpfProgType ProgType { get; set; }
    public bool Tracefs { get; set; }
    public bool Cgroup2 { get; set; }
    public bool Ipv6Loopback { get; set; }
    public bool Pinning { get; set; }

    /// <summary>The oldest kernel the test can run on, such as "5.8".</summary>
    public string? MinKernel { get; set; }

    /// <summary>A kernel module the test needs loaded, with its BTF (<see cref="TestModules"/>).</summary>
    public string? NeedsModule { get; set; }

    public override string? Skip
    {
        get => base.Skip
            ?? (MinKernel is { } oldest && OperatingSystem.IsLinux() && Environment.OSVersion.Version < Version.Parse(oldest) ? $"needs Linux {oldest}" : null)
            ?? (NeedsModule is { } module ? TestModules.SkipReason(module) : null)
            ?? KernelFeatureRequirement.SkipReason(MapType, ProgType, Tracefs, Cgroup2, Ipv6Loopback, Pinning);
        set => base.Skip = value;
    }
}

/// <summary>The <see cref="TheoryAttribute"/> form of <see cref="KernelFeatureFactAttribute"/>.</summary>
public sealed class KernelFeatureTheoryAttribute : TheoryAttribute
{
    public BpfMapType MapType { get; set; }
    public BpfProgType ProgType { get; set; }
    public bool Tracefs { get; set; }
    public bool Cgroup2 { get; set; }
    public bool Ipv6Loopback { get; set; }
    public bool Pinning { get; set; }
    public string? MinKernel { get; set; }
    public string? NeedsModule { get; set; }

    public override string? Skip
    {
        get => base.Skip
            ?? (MinKernel is { } oldest && OperatingSystem.IsLinux() && Environment.OSVersion.Version < Version.Parse(oldest) ? $"needs Linux {oldest}" : null)
            ?? (NeedsModule is { } module ? TestModules.SkipReason(module) : null)
            ?? KernelFeatureRequirement.SkipReason(MapType, ProgType, Tracefs, Cgroup2, Ipv6Loopback, Pinning);
        set => base.Skip = value;
    }
}

internal static class KernelFeatureRequirement
{
    /// <summary>Unspec means "no requirement" for either kind.</summary>
    internal static string? SkipReason(
        BpfMapType mapType, BpfProgType progType, bool tracefs = false, bool cgroup2 = false, bool ipv6Loopback = false, bool pinning = false)
    {
        if (!OperatingSystem.IsLinux())
            return LinuxOnly.Reason;
        try
        {
            if (mapType != BpfMapType.Unspec && !KernelFeatures.Running.HasMapType(mapType))
                return $"The running kernel has no {KernelFeatureCatalog.Describe(mapType)}.";
            if (progType != BpfProgType.Unspec && !KernelFeatures.Running.HasProgramType(progType))
                return $"The running kernel has no {KernelFeatureCatalog.Describe(progType)}.";
        }
        catch (BpfPermissionException e)
        {
            return $"Can't probe kernel features without BPF privileges: {e.Message}";
        }
        if (tracefs && Native.Tracefs.Root is null)
            return "tracefs is not mounted (mount -t tracefs nodev /sys/kernel/tracing).";
        if (pinning && !BpfFs.IsOnBpfFs(BpfFs.DefaultPath))
            return "bpffs is not mounted (mount -t bpf bpf /sys/fs/bpf).";
        if (cgroup2 && TestCgroup.Root is null)
            return "cgroup v2 is not mounted (mount -t cgroup2 none /sys/fs/cgroup).";
        if (ipv6Loopback && !HasIpv6Loopback.Value)
            return "IPv6 loopback (::1) is unavailable.";
        return null;
    }

    private static readonly Lazy<bool> HasIpv6Loopback = new(() =>
    {
        try
        {
            using var socket = new System.Net.Sockets.Socket(
                System.Net.Sockets.AddressFamily.InterNetworkV6, System.Net.Sockets.SocketType.Dgram,
                System.Net.Sockets.ProtocolType.Udp);
            socket.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.IPv6Loopback, 0));
            return true;
        }
        catch (System.Net.Sockets.SocketException)
        {
            return false;
        }
    });
}
