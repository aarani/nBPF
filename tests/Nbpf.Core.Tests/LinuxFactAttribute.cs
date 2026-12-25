using Nbpf.Testing;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>A fact that only runs on Linux; skipped (not failed) elsewhere.</summary>
public sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute() => Skip = LinuxOnly.SkipReason;
}

internal static class LinuxOnly
{
    /// <summary><see cref="Requirements.Linux"/>, with how this repository runs its Linux tests from another system.</summary>
    internal static string? SkipReason => Requirements.Linux() is { } reason ? $"{reason} Run via eng/test-linux.sh." : null;
}

/// <summary>The <see cref="TheoryAttribute"/> form of <see cref="LinuxFactAttribute"/>.</summary>
public sealed class LinuxTheoryAttribute : TheoryAttribute
{
    public override string? Skip
    {
        get => base.Skip ?? LinuxOnly.SkipReason;
        set => base.Skip = value;
    }
}
