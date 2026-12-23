using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// A Linux fact that needs attach features of the running kernel (<see cref="BpfAttachFeature"/>), BPF privileges, and, with
/// <see cref="UsdtTarget"/>, an x86_64 process to load usdt-target.so into; skipped (not failed) otherwise.
/// </summary>
public sealed class AttachFeatureFactAttribute : FactAttribute
{
    public bool KprobeMulti { get; set; }
    public bool UprobeMulti { get; set; }
    public bool Cookies { get; set; }
    public bool XdpFrags { get; set; }
    public bool UsdtTarget { get; set; }

    public override string? Skip
    {
        get => base.Skip ?? AttachFeatureRequirement.SkipReason(KprobeMulti, UprobeMulti, Cookies, XdpFrags, UsdtTarget);
        set => base.Skip = value;
    }
}

internal static class AttachFeatureRequirement
{
    internal static string? SkipReason(bool kprobeMulti, bool uprobeMulti, bool cookies, bool xdpFrags, bool usdtTarget)
    {
        if (!OperatingSystem.IsLinux())
            return LinuxOnly.Reason;
        if (usdtTarget && RuntimeInformation.ProcessArchitecture != Architecture.X64)
            return "usdt-target.so is an x86_64 library.";
        try
        {
            if (!KernelFeatures.Running.HasProgramType(BpfProgType.Kprobe))
                return "The running kernel has no kprobe programs.";
            foreach (var (needed, feature) in new[]
            {
                (kprobeMulti, BpfAttachFeature.KprobeMulti), (uprobeMulti, BpfAttachFeature.UprobeMulti),
                (cookies, BpfAttachFeature.PerfLinkCookie), (xdpFrags, BpfAttachFeature.XdpFrags),
            })
            {
                if (needed && !KernelFeatures.Running.HasAttachFeature(feature))
                    return $"The running kernel has no {feature}.";
            }
        }
        catch (BpfPermissionException e)
        {
            return $"Can't probe kernel features without BPF privileges: {e.Message}";
        }

        return null;
    }
}
