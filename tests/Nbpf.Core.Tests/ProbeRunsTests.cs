using Xunit;
using Xunit.Sdk;

namespace Nbpf.Core.Tests;

/// <summary>What <see cref="ProbeRuns"/> accepts and refuses, with counts and misses that no kernel is asked for.</summary>
public class ProbeRunsTests
{
    /// <summary>Counts 5 calls a round, of which the kernel skips <c>skipped[round]</c> and says it skipped <c>reported[round]</c>.</summary>
    private sealed class Fake(ulong[] skipped, ulong[]? reported = null)
    {
        private ulong _hits, _misses;

        public int Rounds { get; private set; }

        public void Round()
        {
            var at = Math.Min(Rounds++, skipped.Length - 1);
            _hits += 5 - skipped[at];
            _misses += (reported ?? skipped)[at];
        }

        public ProbeCount Count => new("calls", () => _hits, () => _misses, 5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_round_counted_in_full_is_enough(bool kernelCountsSkips)
    {
        var fake = new Fake([0]);

        ProbeRuns.Count(kernelCountsSkips, fake.Round, fake.Count);

        Assert.Equal(1, fake.Rounds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Calls_are_repeated_after_a_round_the_kernel_skipped_runs_of(bool kernelCountsSkips)
    {
        var fake = new Fake([5, 1, 0]);

        ProbeRuns.Count(kernelCountsSkips, fake.Round, fake.Count);

        Assert.Equal(3, fake.Rounds);
    }

    [Fact]
    public void A_round_short_by_more_than_the_reported_skips_fails_at_once()
    {
        var fake = new Fake([3], reported: [2]);

        var failure = Assert.Throws<XunitException>(() => ProbeRuns.Count(true, fake.Round, fake.Count));

        Assert.Contains("calls: counted 2 of 5, 2 runs reported skipped", failure.Message);
        Assert.Equal(1, fake.Rounds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_program_that_never_runs_fails(bool kernelCountsSkips)
    {
        var fake = new Fake([5]); // every run skipped, as a kernel that counts them says

        var failure = Assert.Throws<XunitException>(() => ProbeRuns.Count(kernelCountsSkips, fake.Round, fake.Count));

        Assert.Contains("calls: counted 0 of 5", failure.Message);
        Assert.Equal(10, fake.Rounds);
    }

    [Fact]
    public void Counting_more_than_the_calls_fails_unless_others_may_count_too()
    {
        ulong hits = 0;
        var exactly = new ProbeCount("calls", () => hits, () => 0, 5);

        Assert.Throws<XunitException>(() => ProbeRuns.Count(false, () => hits += 6, exactly));
        ProbeRuns.Count(true, () => hits += 6, exactly with { MayCountMore = true });
    }

    [Fact]
    public void A_shortfall_of_a_sum_is_measured_in_runs()
    {
        // Three runs of at most 1000 each: 1000 and 7 and 7.
        ulong sum = 0, misses = 0;
        var cookies = new ProbeCount("cookies", () => sum, () => misses, 1014, MostPerRun: 1000);
        var rounds = 0;

        ProbeRuns.Count(
            true,
            () =>
            {
                sum += rounds++ == 0 ? 14ul : 1014;
                misses += rounds == 1 ? 1ul : 0;
            },
            cookies);

        Assert.Equal(2, rounds);
    }

    [Fact]
    public void What_a_run_sets_is_asked_for_after_the_round()
    {
        ulong set = 0, misses = 0;
        var ran = new ProbeCount("ran", () => set, () => misses, 1, IsState: true);
        var rounds = 0;

        ProbeRuns.Count(
            true,
            () =>
            {
                if (rounds++ == 0)
                    misses++;
                else
                    set = 1;
            },
            ran);

        Assert.Equal(2, rounds);
        ProbeRuns.Count(true, () => { }, ran); // true already, as it is after a repeat another count asked for
    }
}
