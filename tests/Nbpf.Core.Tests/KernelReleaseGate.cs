using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// What the tests of both projects make of the kernel's release number: the gates of what a test says it needs of the version, where no probe can tell,
/// and the check that what a kernel has is what its release says. With NBPF_IGNORE_KERNEL_RELEASE=1 the number is not believed: no gate holds a test back,
/// and it runs and may fail, and nothing is checked against it. For measuring a distribution's kernel whose release number says little about what it has
/// (RHEL 8's 4.18, .github/workflows/rhel8-kernel.yml). The gates that probe the kernel are not affected.
/// </summary>
internal static class KernelReleaseGate
{
    private static bool Ignored => Environment.GetEnvironmentVariable("NBPF_IGNORE_KERNEL_RELEASE") == "1";

    /// <summary>Whether the release number says what the kernel has, as an upstream kernel's does.</summary>
    internal static bool Believed => !Ignored;

    /// <summary>Whether a test that needs Linux <paramref name="oldest"/> is to be held back.</summary>
    internal static bool IsOlderThan(string oldest) => Believed && OperatingSystem.IsLinux() && Environment.OSVersion.Version < Version.Parse(oldest);

    /// <summary>
    /// <paramref name="found"/>: whether the kernel, when asked, has what upstream added in <paramref name="since"/>. It is what a test decides by what it
    /// asserts, since a kernel with backports has more than its number says. Where the number is believed, this also asserts that it says the same: there
    /// the kernel has it from <paramref name="since"/> on and not before.
    /// </summary>
    internal static bool Has(string since, bool found)
    {
        if (Believed)
        {
            var release = Environment.OSVersion.Version;
            Assert.True(found == release >= Version.Parse(since),
                $"Linux {release} was asked for what upstream added in {since} and {(found ? "has it" : "does not have it")}.");
        }

        return found;
    }
}
