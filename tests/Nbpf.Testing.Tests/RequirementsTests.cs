using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Testing.Tests;

/// <summary>What the requirement checks say on a machine as this test finds it: any system, with or without BPF privileges.</summary>
public class RequirementsTests
{
    [Fact]
    public void All_is_the_first_reason_or_nothing()
    {
        Assert.Null(Requirements.All());
        Assert.Null(Requirements.All(null, null));
        Assert.Equal("first", Requirements.All(null, "first", "second"));
    }

    [Fact]
    public void Each_check_says_why_it_is_not_met_and_none_throws()
    {
        Assert.Equal(OperatingSystem.IsLinux(), Requirements.Linux() is null);
        Assert.Null(Requirements.Architecture(RuntimeInformation.ProcessArchitecture));
        Assert.Contains("needs a", Requirements.Architecture(RuntimeInformation.ProcessArchitecture == Architecture.X64 ? Architecture.Arm64 : Architecture.X64));
        Assert.NotNull(Requirements.KernelVersion("999.0"));
        Assert.NotNull(Requirements.Probe(_ => false, "such thing"));
        Assert.NotNull(Requirements.BpfFs("/nbpf-no-such-directory"));

        // These ask this machine: whatever it answers, it is an answer and not an exception.
        _ = Requirements.BpfPrivileges();
        _ = Requirements.ProgramType(BpfProgType.Xdp);
        _ = Requirements.MapType(BpfMapType.Array);
        _ = Requirements.KernelBtf();
        _ = Requirements.Tracefs();
        _ = Requirements.Cgroup2();
        _ = Requirements.Ipv6Loopback();
    }
}
