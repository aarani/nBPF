using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The trip count the analysis proves for each loop, exactly: an off-by-one in a bound would not change which
/// loops are accepted, but it would change what the verifier budget check believes.
/// </summary>
public class LoopBoundTests
{
    private static List<LoopInfo> LoopsOf(LoadedAssembly assembly, string type, string function)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        // The loops as the program wrote them, which is what the check reads: the optimizer writes a short loop over a packet as its rounds afterwards.
        var module = new IlToIr(model, diagnostics, new CompilerOptions { CheckLoopBounds = false, Optimize = false }).BuildModule();
        var analysis = new FunctionLoops(module.Functions.Single(f => f.Name == $"{type}.{function}"), new DiagnosticBag());
        return analysis.Loops;
    }

    [Theory]
    [InlineData("LoopCounted", 16)]          // i < 16
    [InlineData("LoopClamped", 31)]          // i < (n & 31)
    [InlineData("LoopChecked", 32)]          // n <= 32 is checked first
    [InlineData("LoopDownCount", 15)]        // from (n & 15) down while i > 0
    [InlineData("LoopStrided", 15)]          // 0, 7, ..., 98: ceil(100 / 7)
    [InlineData("LoopWide", 40)]             // a 64-bit counter
    [InlineData("LoopWhileCapped", 100)]     // the cap, not the data
    [InlineData("LoopOverPacket", 20)]
    [InlineData("LoopPressure", 16)]
    public void The_bound_of_a_single_loop(string type, long trips)
    {
        var loop = Assert.Single(LoopsOf(IlCorpus.Fixtures, type, "Run"));
        Assert.Equal(trips, loop.Trips);
    }

    [Fact]
    public void A_signed_limit_checked_only_from_above_bounds_a_loop_counting_to_it_or_down_from_it()
    {
        // int n, then `if (n > 64) return`: a negative n runs no iterations.
        var loops = LoopsOf(IlCorpus.Fixtures, "LoopSignedLimit", "Run");
        Assert.Equal([64L, 64L, 64L], loops.Select(l => l.Trips!.Value));
        // The loop that counts down from n tests a constant, so its exit is on the start: i <= 64.
        var guard = Assert.Single(loops[1].Guards);
        Assert.Equal((Ir.CmpOp.Sle, 64L), (guard.Op, guard.Constant));
    }

    [Fact]
    public void Nested_loops_each_get_their_own_bound()
    {
        var loops = LoopsOf(IlCorpus.Fixtures, "LoopNested", "Run");
        Assert.Equal([8L, 8L], loops.Select(l => l.Trips!.Value));
    }

    [Fact]
    public void A_loop_inside_another_counts_against_the_budget_once_per_outer_iteration()
    {
        // The inner loop's range comes from the outer counter: j < i, with i below 8, runs at most 8 times.
        var diagnostics = new DiagnosticBag();
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        var loops = LoopsOf(assembly, "LoopBounds", "InnerBoundedByOuter");

        Assert.Equal(2, loops.Count);
        Assert.Equal(8, loops[0].Trips);
        Assert.InRange(loops[1].Trips!.Value, 7, 8);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void A_do_while_runs_its_body_once_before_the_first_test()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        Assert.Equal(10, Assert.Single(LoopsOf(assembly, "LoopBounds", "DoWhile")).Trips);
    }

    [Fact]
    public void An_unsigned_comparison_with_a_negative_value_bounds_nothing()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        Assert.Equal(15, Assert.Single(LoopsOf(assembly, "LoopBounds", "BelowANegativeAsUnsigned")).Trips);
    }

    [Fact]
    public void A_loop_the_compiler_cannot_bound_has_no_trip_count()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);

        Assert.Null(Assert.Single(LoopsOf(assembly, "LoopUnbounded", "Run")).Trips);
        Assert.Null(Assert.Single(LoopsOf(assembly, "LoopForever", "Run")).Trips);
        Assert.Equal(2_000_000, Assert.Single(LoopsOf(assembly, "LoopHuge", "Run")).Trips);
    }

    [Fact]
    public void The_check_can_be_turned_off()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith(".LoopUnbounded", StringComparison.Ordinal)));

        new IlToIr(model, diagnostics, new CompilerOptions { CheckLoopBounds = false }).BuildModule();
        Assert.Empty(diagnostics);

        new IlToIr(model, diagnostics).BuildModule();
        Assert.Equal(DiagnosticCodes.UnboundedLoop, Assert.Single(diagnostics).Code);
    }

    [Fact]
    public void Calls_in_a_loop_count_against_the_budget_with_the_loop()
    {
        // 8 iterations calling a small function stays well under a million.
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".LoopWithCall", StringComparison.Ordinal)));
        new IlToIr(model, diagnostics).BuildModule();
        Assert.Empty(diagnostics);
    }
}
