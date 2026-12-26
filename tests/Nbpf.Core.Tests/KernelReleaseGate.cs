namespace Nbpf.Core.Tests;

/// <summary>
/// The release-number gates of both test projects: what a test says it needs of the kernel's version, where no probe can tell. With
/// NBPF_IGNORE_KERNEL_RELEASE=1 no gate holds a test back, and it runs and may fail: for measuring a distribution's kernel whose release
/// number says little about what it has (RHEL 8's 4.18, .github/workflows/rhel8-kernel.yml). The gates that probe the kernel are not affected.
/// </summary>
internal static class KernelReleaseGate
{
    private static bool Ignored => Environment.GetEnvironmentVariable("NBPF_IGNORE_KERNEL_RELEASE") == "1";

    /// <summary>Whether a test that needs Linux <paramref name="oldest"/> is to be held back.</summary>
    internal static bool IsOlderThan(string oldest) => !Ignored && OperatingSystem.IsLinux() && Environment.OSVersion.Version < Version.Parse(oldest);
}
