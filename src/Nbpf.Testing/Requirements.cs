using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Native;

namespace Nbpf.Testing;

/// <summary>
/// What a test needs of the machine it runs on. Each check returns null when the need is met and, when it is not, the reason to report for skipping the test, so a
/// test is skipped and not failed where it cannot run. This package references no test framework; an attribute of yours calls these, for example with xunit:
/// <code>
/// public sealed class BpfFactAttribute : FactAttribute
/// {
///     public BpfFactAttribute() => Skip = Requirements.ProgramType(BpfProgType.Xdp) ?? Requirements.KernelVersion("5.15");
/// }
/// </code>
/// Every check that asks the kernel returns the reason for another system or missing privileges rather than throwing.
/// </summary>
public static class Requirements
{
    private static readonly Lazy<bool> HasIpv6Loopback = new(() =>
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
            socket.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 0));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    });

    /// <summary>The first of <paramref name="reasons"/> that is not null: null when every requirement is met.</summary>
    public static string? All(params ReadOnlySpan<string?> reasons)
    {
        foreach (var reason in reasons)
        {
            if (reason is not null)
                return reason;
        }
        return null;
    }

    public static string? Linux() => OperatingSystem.IsLinux() ? null : "bpf(2) requires Linux.";

    public static string? Architecture(Architecture architecture) =>
        RuntimeInformation.ProcessArchitecture == architecture
            ? null
            : $"This needs a {architecture} process; this one is {RuntimeInformation.ProcessArchitecture}.";

    /// <summary>
    /// The privileges to load a networking program: root, or <c>CAP_BPF</c> and <c>CAP_NET_ADMIN</c> (<c>CAP_SYS_ADMIN</c> before 5.8). The checks of types and
    /// features say so too, for what each needs.
    /// </summary>
    public static string? BpfPrivileges() => Probe(features => features.HasProgramType(BpfProgType.SchedCls), "tc programs");

    /// <summary>A kernel of at least <paramref name="minimum"/>, such as "5.15": for what no probe shows, such as how a kernel behaves from a release on.</summary>
    public static string? KernelVersion(string minimum) =>
        Linux() ?? (Environment.OSVersion.Version >= Version.Parse(minimum) ? null : $"This needs Linux {minimum}; this kernel is {Environment.OSVersion.Version}.");

    public static string? ProgramType(BpfProgType type) =>
        Probe(features => features.HasProgramType(type), $"{type} programs");

    public static string? MapType(BpfMapType type) =>
        Probe(features => features.HasMapType(type), $"{type} maps");

    public static string? AttachFeature(BpfAttachFeature feature) => Probe(features => features.HasAttachFeature(feature), feature.ToString());

    public static string? BtfFeature(BpfBtfFeature feature) => Probe(features => features.HasBtfFeature(feature), $"BTF {feature}");

    /// <summary>A helper (its number in <c>enum bpf_func_id</c>) that programs of <paramref name="type"/> may call.</summary>
    public static string? Helper(BpfProgType type, int helperId) =>
        Probe(features => features.HasHelper(type, helperId), $"helper {helperId} for {type} programs");

    /// <summary>
    /// Any other question to the running kernel's probes: <paramref name="has"/> answers it, and <paramref name="what"/> names what is missing when it says no.
    /// </summary>
    public static string? Probe(Func<IKernelFeatures, bool> has, string what)
    {
        ArgumentNullException.ThrowIfNull(has);
        if (Linux() is { } other)
            return other;
        try
        {
            return has(KernelFeatures.Running) ? null : $"The running kernel has no {what}.";
        }
        catch (BpfPermissionException e)
        {
            return $"Can't probe kernel features without BPF privileges: {e.Message}";
        }
    }

    /// <summary>The kernel's own BTF, which CO-RE and BTF-typed programs are resolved against (<c>CONFIG_DEBUG_INFO_BTF</c>).</summary>
    public static string? KernelBtf() =>
        Linux() ?? (File.Exists(Nbpf.Core.KernelBtf.VmlinuxPath) ? null : $"This kernel does not expose {Nbpf.Core.KernelBtf.VmlinuxPath} (CONFIG_DEBUG_INFO_BTF).");

    /// <summary>tracefs, which attaching to a tracepoint reads its id from.</summary>
    public static string? Tracefs() =>
        Linux() ?? (Directory.Exists("/sys/kernel/tracing/events") || Directory.Exists("/sys/kernel/debug/tracing/events")
            ? null
            : "tracefs is not mounted (mount -t tracefs nodev /sys/kernel/tracing).");

    /// <summary>A BPF filesystem at <paramref name="path"/> (by default <c>/sys/fs/bpf</c>), for pinning.</summary>
    public static string? BpfFs(string? path = null)
    {
        if (Linux() is { } other)
            return other;
        var at = path ?? Nbpf.Core.BpfFs.DefaultPath;
        try
        {
            return Nbpf.Core.BpfFs.IsOnBpfFs(at) ? null : $"bpffs is not mounted (mount -t bpf bpf {at}).";
        }
        catch (BpfPermissionException e)
        {
            return e.Message;
        }
    }

    /// <summary>A cgroup v2 mount, for attaching to a cgroup.</summary>
    public static string? Cgroup2()
    {
        if (Linux() is { } other)
            return other;
        foreach (var line in File.ReadLines("/proc/self/mounts"))
        {
            var fields = line.Split(' ');
            if (fields.Length > 2 && fields[2] == "cgroup2")
                return null;
        }
        return "cgroup v2 is not mounted (mount -t cgroup2 none /sys/fs/cgroup).";
    }

    /// <summary>A usable <c>::1</c>, which containers often run without.</summary>
    public static string? Ipv6Loopback() => HasIpv6Loopback.Value ? null : "IPv6 loopback (::1) is unavailable.";
}
