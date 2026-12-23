using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The RLIMIT_MEMLOCK bump (see <see cref="MemlockLimit"/>). It only does something
/// on kernels before 5.11, so the real check is the live 5.4 run in QEMU, where the
/// guest starts with the kernel's 64 KiB default. Before the bump, the suite passed
/// there only because every test map fit in that.
/// </summary>
public class MemlockLimitTests
{
    [Theory]
    [InlineData(true, "4.18", "Memcg")] // backported
    [InlineData(false, "5.10", "Memlock")]
    [InlineData(null, "5.11", "Memcg")]
    [InlineData(null, "6.8", "Memcg")]
    [InlineData(null, "5.10", "Unknown")]
    public void The_release_counts_only_when_the_probe_is_refused(bool? probedMemcg, string release, string expected) =>
        Assert.Equal(expected, MemlockLimit.Classify(probedMemcg, Version.Parse(release)).ToString());

    [Fact]
    public void A_refused_probe_on_an_old_kernel_names_both_causes()
    {
        var hint = MemlockLimit.Describe(MemlockLimit.Charging.Unknown, "64 KiB");

        Assert.Contains("CAP_BPF", hint);
        Assert.Contains("RLIMIT_MEMLOCK", hint);
        Assert.DoesNotContain("This kernel predates", hint);
        Assert.Null(MemlockLimit.Describe(MemlockLimit.Charging.Memcg, "64 KiB"));
    }

    [LinuxFact]
    public void A_map_far_beyond_the_default_limit_creates_on_any_kernel()
    {
        // 1 Mi entries of 8 bytes: 8 MiB of values, 128x the 64 KiB default.
        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1 << 20);

        Assert.False(map.Handle.IsInvalid);
    }

    [LinuxFact]
    public void The_limit_is_raised_exactly_where_the_kernel_charges_it()
    {
        using var _ = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);

        bool memcgAccounting = KernelFeatures.Running.HasHelper(BpfProgType.CgroupSkb, 160);
        Assert.Equal(memcgAccounting ? MemlockLimit.Outcome.NotNeeded : MemlockLimit.Outcome.Raised,
                     MemlockLimit.Result);

        if (!memcgAccounting)
        {
            Assert.Equal(0, Libc.getrlimit(Libc.RLIMIT_MEMLOCK, out var limit));
            Assert.Equal(Libc.RLIM_INFINITY, limit.Current);
        }
    }
}
