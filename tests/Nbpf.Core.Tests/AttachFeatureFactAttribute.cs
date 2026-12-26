using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Testing;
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
    internal static string? SkipReason(bool kprobeMulti, bool uprobeMulti, bool cookies, bool xdpFrags, bool usdtTarget) =>
        LinuxOnly.SkipReason ?? Requirements.All(
            usdtTarget && Requirements.Architecture(Architecture.X64) is { } other ? $"usdt-target.so is an x86_64 library. {other}" : null,
            Requirements.ProgramType(BpfProgType.Kprobe),
            kprobeMulti ? Requirements.AttachFeature(BpfAttachFeature.KprobeMulti) : null,
            uprobeMulti ? Requirements.AttachFeature(BpfAttachFeature.UprobeMulti) : null,
            cookies ? Requirements.AttachFeature(BpfAttachFeature.PerfLinkCookie) : null,
            xdpFrags ? Requirements.AttachFeature(BpfAttachFeature.XdpFrags) : null);
}
