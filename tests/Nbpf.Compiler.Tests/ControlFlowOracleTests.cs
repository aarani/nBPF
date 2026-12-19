using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The compiled IR of each <see cref="ControlFlow"/> function is run by the IR interpreter
/// on many inputs and compared with the real method, run by the CLR on the same inputs.
/// That exercises what is hardest to get right in the front end: the evaluation stack carried
/// across branches, phis at loop headers and joins, widening and narrowing, and signed versus
/// unsigned operations.
/// </summary>
public class ControlFlowOracleTests
{
    /// <summary>Functions whose loops are bounded by their arguments take small ones; the rest see the full range.</summary>
    private static readonly HashSet<string> SmallArguments =
    [
        "SumTo", "Nested", "Collatz", "Switch", "EarlyExits", "WhileTrue", "Calls", "AddressTaken",
        "CallsInLoop", "Fibonacci", "SwapLoop",
    ];

    private static readonly string[] FunctionNames =
        typeof(ControlFlow).GetMethods().Where(m => m.DeclaringType == typeof(ControlFlow)).Select(m => m.Name).ToArray();

    public static TheoryData<string> Functions => new(FunctionNames);

    [Theory]
    [MemberData(nameof(Functions))]
    public void The_IR_computes_what_the_method_computes(string name)
    {
        var reflected = typeof(ControlFlow).GetMethod(name)!;
        var method = IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, name);

        var diagnostics = new DiagnosticBag();
        var function = new IlToIr(null, diagnostics).BuildFunction(method);
        Assert.Empty(diagnostics);
        Assert.NotNull(function);

        var random = new Random(name.GetHashCode());
        var interpreter = new IrInterpreter();
        var parameters = reflected.GetParameters();
        for (var run = 0; run < 400; run++)
        {
            var arguments = parameters.Select(p => Argument(p.ParameterType, random, SmallArguments.Contains(name))).ToArray();
            var expected = Canonical(reflected.Invoke(null, arguments.Select(a => a.Boxed).ToArray())!);
            var actual = interpreter.Run(function, arguments.Select(a => a.Canonical).ToArray());

            Assert.True(expected == actual,
                $"{name}({string.Join(", ", arguments.Select(a => a.Boxed))}): the method returns {expected}, the IR {actual}\n{IrPrinter.Print(function)}");
        }
    }

    private static (object Boxed, long Canonical) Argument(Type type, Random random, bool small)
    {
        // Edge values first, then a spread. Sizes stay within what a signed 32-bit division cannot overflow.
        var edges = new long[] { 0, 1, 2, 3, -1, -2, 7, 8, 100, int.MaxValue, int.MinValue + 1, 0x7FFF, 0x8000, 0xFF, 0x100 };
        long value = small
            ? random.Next(-8, 80)
            : random.Next(4) == 0 ? edges[random.Next(edges.Length)] : random.NextInt64(-(1L << 33), 1L << 33);

        if (type == typeof(bool))
            return (value % 2 != 0, value % 2 != 0 ? 1 : 0);
        if (type == typeof(int))
            return ((int)value, (int)value);
        if (type == typeof(uint))
            return ((uint)value, (int)(uint)value);
        if (type == typeof(long))
            return (value, value);
        throw new NotSupportedException(type.ToString());
    }

    /// <summary>A result as the interpreter holds it: I32 sign-extended, bool as 0 or 1.</summary>
    private static long Canonical(object value) => value switch
    {
        bool b => b ? 1 : 0,
        int i => i,
        uint u => (int)u,
        long l => l,
        _ => throw new NotSupportedException(value.GetType().ToString()),
    };

    [Fact]
    public void Every_ControlFlow_function_is_covered()
    {
        // A new fixture function must be run by the theory above, not silently skipped.
        Assert.True(FunctionNames.Length >= 24, string.Join(", ", FunctionNames));
    }

    [Fact]
    public void Loop_headers_get_phis_and_straight_line_code_does_not()
    {
        var sum = Build("SumTo");
        var ternary = Build("Ternary");

        Assert.Contains(sum.Instructions, i => i.Op == Op.Phi);
        Assert.DoesNotContain(ternary.Instructions, i => i.Op == Op.Phi && i.Operands.Select(o => o.Shape).Distinct().Count() > 1);
    }

    [Fact]
    public void A_value_left_on_the_stack_across_a_branch_becomes_a_phi()
    {
        // `n = (n & 1) == 0 ? n >> 1 : 3 * n + 1` leaves each arm's result on the IL stack at the join.
        var join = Assert.Single(Build("Collatz").Instructions,
            i => i.Op == Op.Phi && i.Operands.Count == 2 && i.Operands.All(o => o.Op == Op.Binary));

        Assert.Equal(IrShape.I32, join.Shape);
        Assert.Equal([BinOp.Add, BinOp.UShr], join.Operands.Select(o => o.BinOp).Order());
    }

    [Fact]
    public void Address_taken_locals_live_in_stack_slots_and_calls_stay_calls()
    {
        var function = Build("AddressTaken");

        var slot = Assert.Single(function.Slots);
        Assert.Equal(4, slot.Size);
        Assert.Equal(2, function.Instructions.Count(i => i.Op == Op.Call));
        Assert.All(function.Instructions.Where(i => i.Op == Op.Call), call => Assert.Equal(IrShape.Void, call.Shape));
    }

    private static IrFunction Build(string name)
    {
        var diagnostics = new DiagnosticBag();
        var function = new IlToIr(null, diagnostics).BuildFunction(IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, name));
        Assert.Empty(diagnostics);
        return function!;
    }
}
