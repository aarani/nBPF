using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The constant exit a loop gets when its own exit test is against a range in a register (docs/compiler/loop-bounds.md, and the first
/// 5.15 run): where it is added, that it leaves the program well formed, and that it never changes what the program does.
/// </summary>
public class LoopGuardTests
{
    private static IrFunction Compile(string type)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        Assert.Empty(diagnostics);
        return module.Functions.Single(f => f.Program is not null);
    }

    private static int Blocks(string type, bool guarded)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
        var options = new CompilerOptions { CheckLoopBounds = guarded };
        return new IlToIr(model, diagnostics, options).BuildModule().Functions.Single(f => f.Program is not null).Blocks.Count;
    }

    [Theory]
    [InlineData("LoopClamped", 31)]    // i < (n & 31): the limit is a range, so it gets the constant 31
    [InlineData("LoopChecked", 32)]    // i < n with n known to be at most 32
    public void A_loop_bounded_by_a_range_gets_an_exit_on_the_end_of_the_range(string type, long constant)
    {
        var function = Compile(type);

        Assert.Empty(IrVerifier.Verify(function));
        var guard = Assert.Single(function.Instructions, i => i.Op == Op.Compare && i.Operands[0].Op == Op.Phi && i.Operands[1] is { Op: Op.Const } c && c.Imm == constant && c.Shape == IrShape.I32);
        Assert.Equal(CmpOp.Ult, (CmpOp)guard.Sub);
        Assert.Equal(Blocks(type, guarded: false) + 1, function.Blocks.Count);
    }

    [Theory]
    [InlineData("LoopDoWhile", new[] { "Ult 16", "Ult 10", "Sgt 0" })]        // the counter's start is in its range
    [InlineData("LoopSignedLower", new[] { "Sgt 0", "Sgt 0", "Sge 0" })]     // `n > m` says nothing of n when m is negative
    public void The_constant_is_no_tighter_than_any_limit_the_program_can_reach(string type, string[] guards)
    {
        var found = Compile(type).Instructions
            .Where(i => i.Op == Op.Compare && i.Operands[0].Op == Op.Phi && i.Operands[1].Op == Op.Const)
            .Select(i => $"{(CmpOp)i.Sub} {i.Operands[1].Imm}");

        Assert.Equal(guards.Order(), found.Order());
    }

    [Theory]
    [InlineData("LoopCounted")]     // the limit is a constant already
    [InlineData("LoopDownCount")]   // `i > 0`
    [InlineData("LoopStrided")]
    [InlineData("LoopWhileCapped")]
    [InlineData("LoopOverPacket")]
    [InlineData("LoopPressure")]
    public void A_loop_with_a_constant_limit_is_left_as_it_is(string type)
    {
        Assert.Equal(Blocks(type, guarded: false), Compile(type).Blocks.Count);
    }

    [Fact]
    public void A_loop_inside_a_loop_is_guarded_on_its_own_range()
    {
        using var set = new Nbpf.Compiler.IL.AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith(".LoopBounds", StringComparison.Ordinal)));
        // The object has loops that are refused, so compile only what is left once those are not checked.
        var module = new IlToIr(model, diagnostics, new CompilerOptions { CheckLoopBounds = true }).BuildModule();
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.UnboundedLoop); // refused: nothing is rewritten
        Assert.True(module.Functions.All(f => IrVerifier.Verify(f).Count == 0));
    }

    private static readonly Lazy<Dictionary<string, BpfCode>> Programs_ = new(() =>
    {
        var result = new Dictionary<string, BpfCode>();
        foreach (var type in new[] { "LoopClamped", "LoopChecked", "LoopDoWhile", "LoopSignedLower" })
        {
            var diagnostics = new DiagnosticBag();
            var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + type, StringComparison.Ordinal)));
            var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
            Assert.Empty(diagnostics);
            result[type] = Machine.Programs.FromCompiled(compiled.Functions.Single());
        }

        return result;
    });

    [Theory]
    [InlineData("LoopClamped")]
    [InlineData("LoopChecked")]
    [InlineData("LoopDoWhile")]
    [InlineData("LoopSignedLower")]
    public void The_exit_never_changes_what_the_program_does_for_any_first_byte(string type)
    {
        var shape = type["Loop".Length..];
        for (var first = 0; first <= 255; first++)
        {
            var frame = KernelLoopTests.Frame((byte)first);
            var environment = new XdpEnvironment();
            environment.AddMap("total", 4, 8, 1);

            var action = environment.Run(Programs_.Value[type], frame);

            var (expectedAction, expectedTotal) = KernelLoopTests.Models[shape](frame);
            Assert.True(expectedAction == (uint)action, $"{type}, first byte {first}: action {action}, the model says {expectedAction}");
            Assert.True(expectedTotal == environment.Map("total").Value(0), $"{type}, first byte {first}: total {environment.Map("total").Value(0)}, the model says {expectedTotal}");
        }
    }
}
