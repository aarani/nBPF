using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.Tests;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A fact that needs a Linux kernel to load programs into: skipped (not failed) on other systems, without
/// BPF privileges, or when the kernel lacks the program type. Run these with eng/test-linux.sh, which
/// takes the test project from TEST_PROJECT. It carries the trait Category=Kernel, which is how CI selects these tests.
/// </summary>
[TraitDiscoverer(KernelTraitDiscoverer.TypeName, KernelTraitDiscoverer.AssemblyName)]
public sealed class KernelFactAttribute : FactAttribute, ITraitAttribute
{
    public BpfProgType ProgType { get; set; } = BpfProgType.Xdp;

    /// <summary>The test attaches to a tracepoint, so tracefs (where the ids are read from) has to be mounted.</summary>
    public bool Tracefs { get; set; }

    /// <summary>The test pins under <c>/sys/fs/bpf</c>, so bpffs has to be mounted there (eng/test-linux.sh and the QEMU guest mount it).</summary>
    public bool Pinning { get; set; }

    /// <summary>The test moves a process into a cgroup of its own, which needs cgroup v2.</summary>
    public bool Cgroup2 { get; set; }

    /// <summary>The test sends over <c>::1</c>, which containers often run without.</summary>
    public bool Ipv6Loopback { get; set; }

    /// <summary>When set, the fact also needs this environment variable (it is a tool, not a check).</summary>
    public string? EnvironmentVariable { get; set; }

    /// <summary>A file the test works with, such as a device only some kernels have.</summary>
    public string? NeedsFile { get; set; }

    /// <summary>The oldest kernel the test can run on, such as "5.17".</summary>
    public string? MinKernel { get; set; }

    /// <summary>The test attaches LSM programs, which only run where "bpf" is among the active LSMs (securityfs, mounted by eng/qemu-init.sh, says).</summary>
    public bool BpfLsm { get; set; }

    /// <summary>The test attaches a sched_ext scheduler, so the kernel needs <c>CONFIG_SCHED_CLASS_EXT</c>.</summary>
    public bool SchedExt { get; set; }

    /// <summary>The test reads the branch records of perf samples, which needs a CPU that keeps them.</summary>
    public bool BranchSampling { get; set; }

    /// <summary>A kernel function the test's programs call, which the running kernel's BTF has to have.</summary>
    public string? NeedsKfunc { get; set; }

    /// <summary>The test probes usdt-target.so, which only an x86_64 process can load.</summary>
    public bool UsdtTarget { get; set; }

    /// <summary>A kernel module the test needs loaded, with its BTF (<see cref="TestModules"/>).</summary>
    public string? NeedsModule { get; set; }

    public override string? Skip
    {
        get => base.Skip
            ?? (EnvironmentVariable is { } name && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name))
                ? $"set {name} to run this"
                : null)
            ?? (MinKernel is { } oldest && OperatingSystem.IsLinux() && Environment.OSVersion.Version < Version.Parse(oldest) ? $"needs Linux {oldest}" : null)
            ?? (NeedsFile is { } file && !File.Exists(file) ? $"there is no {file}" : null)
            ?? (NeedsModule is { } module ? TestModules.SkipReason(module) : null)
            ?? (UsdtTarget && RuntimeInformation.ProcessArchitecture != Architecture.X64 ? "usdt-target.so is an x86_64 library." : null)
            ?? KernelRequirement.SkipReason(ProgType)
            ?? (Tracefs ? KernelRequirement.TracefsSkipReason() : null)
            ?? (Pinning && !BpfFs.IsOnBpfFs(BpfFs.DefaultPath) ? $"bpffs is not mounted (mount -t bpf bpf {BpfFs.DefaultPath})." : null)
            ?? (Cgroup2 && TestCgroup.Root is null ? "cgroup v2 is not mounted" : null)
            ?? (Ipv6Loopback ? KernelRequirement.Ipv6LoopbackSkipReason() : null)
            ?? (BpfLsm ? KernelRequirement.BpfLsmSkipReason() : null)
            ?? (SchedExt && !Directory.Exists("/sys/kernel/sched_ext") ? "The running kernel has no sched_ext (CONFIG_SCHED_CLASS_EXT)." : null)
            ?? (BranchSampling ? BranchSamplingEvent.SkipReason() : null)
            ?? (NeedsKfunc is { } kfunc && !KernelRequirement.HasFunction(kfunc) ? $"The running kernel has no function {kfunc}." : null);
        set => base.Skip = value;
    }
}

/// <summary>The <see cref="TheoryAttribute"/> form of <see cref="KernelFactAttribute"/>.</summary>
[TraitDiscoverer(KernelTraitDiscoverer.TypeName, KernelTraitDiscoverer.AssemblyName)]
public sealed class KernelTheoryAttribute : TheoryAttribute, ITraitAttribute
{
    public BpfProgType ProgType { get; set; } = BpfProgType.Xdp;
    public string? MinKernel { get; set; }
    public string? NeedsModule { get; set; }

    public override string? Skip
    {
        get => base.Skip
            ?? (MinKernel is { } oldest && OperatingSystem.IsLinux() && Environment.OSVersion.Version < Version.Parse(oldest) ? $"needs Linux {oldest}" : null)
            ?? (NeedsModule is { } module ? TestModules.SkipReason(module) : null)
            ?? KernelRequirement.SkipReason(ProgType);
        set => base.Skip = value;
    }
}

public sealed class KernelTraitDiscoverer : ITraitDiscoverer
{
    internal const string AssemblyName = "Nbpf.Compiler.Tests";
    internal const string TypeName = AssemblyName + "." + nameof(KernelTraitDiscoverer);

    public IEnumerable<KeyValuePair<string, string>> GetTraits(IAttributeInfo traitAttribute) => [new("Category", "Kernel")];
}

internal static class KernelRequirement
{
    private static readonly Lazy<HashSet<string>> Functions = new(() =>
    {
        if (!KernelBtf.TryLoadVmlinux(out var btf))
            return [];
        var names = btf.Types.OfType<Nbpf.Btf.IBtfFunc>().Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        // And those of the loaded modules, which the loader looks in too.
        foreach (var module in Directory.GetFiles("/sys/kernel/btf").Where(path => Path.GetFileName(path) != "vmlinux"))
            names.UnionWith(Nbpf.Btf.BtfReader.ReadSplit(File.ReadAllBytes(module), btf).OwnTypes.OfType<Nbpf.Btf.IBtfFunc>().Select(f => f.Name));
        return names;
    });

    /// <summary>Whether the BTF of the running kernel, or of a loaded module, has a function of this name.</summary>
    internal static bool HasFunction(string name) => OperatingSystem.IsLinux() && Functions.Value.Contains(name);

    internal static string? BpfLsmSkipReason()
    {
        const string active = "/sys/kernel/security/lsm";
        return File.Exists(active) && File.ReadAllText(active).Trim().Split(',').Contains("bpf")
            ? null
            : "The bpf LSM is not active (or securityfs is not mounted), so LSM programs would not run.";
    }

    /// <summary>Tracepoint ids are read from tracefs; containers start without it mounted (eng/test-linux.sh mounts it when it can).</summary>
    internal static string? TracefsSkipReason() =>
        Directory.Exists("/sys/kernel/tracing/events") || Directory.Exists("/sys/kernel/debug/tracing/events")
            ? null
            : "tracefs is not mounted, so tracepoint ids cannot be read";

    internal static string? Ipv6LoopbackSkipReason()
    {
        try
        {
            using var socket = new System.Net.Sockets.Socket(
                System.Net.Sockets.AddressFamily.InterNetworkV6, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
            socket.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.IPv6Loopback, 0));
            return null;
        }
        catch (System.Net.Sockets.SocketException)
        {
            return "IPv6 loopback (::1) is unavailable.";
        }
    }

    internal static string? SkipReason(BpfProgType progType)
    {
        if (!OperatingSystem.IsLinux())
            return "bpf(2) requires Linux: run eng/test-linux.sh with TEST_PROJECT=tests/Nbpf.Compiler.Tests";
        try
        {
            return KernelFeatures.Running.HasProgramType(progType)
                ? null
                : $"The running kernel has no {KernelFeatureCatalog.Describe(progType)}.";
        }
        catch (BpfPermissionException e)
        {
            return $"Can't probe kernel features without BPF privileges: {e.Message}";
        }
    }
}
