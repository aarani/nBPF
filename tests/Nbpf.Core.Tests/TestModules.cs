namespace Nbpf.Core.Tests;

/// <summary>Kernel modules a test needs loaded, with their BTF.</summary>
internal static class TestModules
{
    /// <summary>
    /// Why a test that needs <paramref name="module"/> is skipped, or null to run it. A run that loads the module first says so in
    /// <c>NBPF_EXPECT_MODULES</c> (comma separated), and the test then runs, to fail where the module is not there after all.
    /// </summary>
    internal static string? SkipReason(string module) =>
        !OperatingSystem.IsLinux() ? "bpf(2) requires Linux"
        : File.Exists($"/sys/kernel/btf/{module}") || Expected.Contains(module) ? null
        : $"the module {module} is not loaded, or the kernel has no module BTF";

    private static string[] Expected =>
        Environment.GetEnvironmentVariable("NBPF_EXPECT_MODULES")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
}
