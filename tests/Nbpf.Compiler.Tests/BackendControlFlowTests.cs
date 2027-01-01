using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The integer functions of <see cref="ControlFlow"/>, compiled all the way to BPF and run in the
/// interpreter, against the real C# methods run by the CLR. This is what exercises the allocator (values
/// live across calls, spills, phi cycles), call sequences, and the 32-bit and 64-bit arithmetic: 32-bit
/// arguments arrive with garbage in the upper half, as they may from a caller.
/// </summary>
public class BackendControlFlowTests
{
    /// <summary>Signed division needs ISA v4 and is rejected on v3 (see <see cref="Signed_division_is_rejected_with_the_fix"/>).</summary>
    private static readonly HashSet<string> NeedsV4 = ["SignedDivision"];

    private static readonly HashSet<string> SmallArguments =
    [
        "SumTo", "Nested", "Collatz", "Switch", "EarlyExits", "WhileTrue", "Calls", "AddressTaken",
        "CallsInLoop", "Fibonacci", "SwapLoop",
    ];

    private static readonly string[] FunctionNames = typeof(ControlFlow).GetMethods()
        .Where(m => m.DeclaringType == typeof(ControlFlow) && !NeedsV4.Contains(m.Name)).Select(m => m.Name).ToArray();

    public static TheoryData<string> Functions => new(FunctionNames);

    private static (CompiledFunction Root, Dictionary<string, BpfCode> Codes, Dictionary<string, CompiledFunction> Compiled) Build(string name)
    {
        var diagnostics = new DiagnosticBag();
        var function = new IlToIr(null, diagnostics).BuildFunction(IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, name));
        Assert.Empty(diagnostics);
        Assert.NotNull(function);

        var codes = new Dictionary<string, BpfCode>();
        var compiled = new Dictionary<string, CompiledFunction>();
        var work = new Stack<Ir.IrFunction>([function]);
        while (work.Count > 0)
        {
            var next = work.Pop();
            if (compiled.ContainsKey(next.Name))
                continue;
            var result = BackendCompiler.Compile(next, diagnostics);
            Assert.True(result is not null, string.Join('\n', diagnostics));
            compiled[next.Name] = result;
            codes[next.Name] = Programs.FromCompiled(result);
            foreach (var call in next.Instructions.Where(i => i.Op == Ir.Op.Call))
                work.Push((Ir.IrFunction)call.Aux!);
        }

        return (compiled[function.Name], codes, compiled);
    }

    [Theory]
    [MemberData(nameof(Functions))]
    public void The_compiled_function_computes_what_the_method_computes(string name)
    {
        var (root, codes, _) = Build(name);
        var reflected = typeof(ControlFlow).GetMethod(name)!;
        var random = new Random(name.GetHashCode() ^ 0x5EED);
        var interpreter = new BpfInterpreter(
            (id, _, _) => throw new BpfFault($"helper {id}"), n => throw new BpfFault(n), n => throw new BpfFault(n), n => codes[n]);

        for (var run = 0; run < 300; run++)
        {
            var arguments = reflected.GetParameters().Select(p => Argument(p.ParameterType, random, SmallArguments.Contains(name))).ToArray();
            var expected = Canonical(reflected.Invoke(null, arguments.Select(a => a.Boxed).ToArray())!);

            ulong result;
            try
            {
                result = interpreter.Run(codes[root.Name], arguments.Select(a => a.Register).ToArray());
            }
            catch (BpfFault fault)
            {
                throw new Xunit.Sdk.XunitException($"{name}({string.Join(", ", arguments.Select(a => a.Boxed))}) faulted: {fault.Message}\n{Disassembler.Format(root)}");
            }

            var actual = reflected.ReturnType == typeof(long) ? (long)result : (long)(int)(uint)result;
            Assert.True(expected == actual, $"{name}({string.Join(", ", arguments.Select(a => a.Boxed))}): the method returns {expected}, the compiled code {actual}\n{Disassembler.Format(root)}");
        }
    }

    private static (object Boxed, ulong Register) Argument(Type type, Random random, bool small)
    {
        var edges = new long[] { 0, 1, 2, 3, -1, -2, 7, 8, 100, int.MaxValue, int.MinValue + 1, 0x7FFF, 0x8000, 0xFF, 0x100 };
        long value = small
            ? random.Next(-8, 80)
            : random.Next(4) == 0 ? edges[random.Next(edges.Length)] : random.NextInt64(-(1L << 33), 1L << 33);

        // A 32-bit argument sits in the low half of its register; what is above it is anyone's guess.
        var garbage = (ulong)random.NextInt64() << 32;
        if (type == typeof(bool))
            return (value % 2 != 0, (value % 2 != 0 ? 1ul : 0ul) | garbage);
        if (type == typeof(int))
            return ((int)value, (uint)(int)value | garbage);
        if (type == typeof(uint))
            return ((uint)value, (uint)value | garbage);
        if (type == typeof(long))
            return (value, (ulong)value);
        throw new NotSupportedException(type.ToString());
    }

    private static long Canonical(object value) => value switch
    {
        bool b => b ? 1 : 0,
        int i => i,
        uint u => (int)u,
        long l => l,
        _ => throw new NotSupportedException(value.GetType().ToString()),
    };

    [Fact]
    public void Values_live_across_calls_spill_and_still_compute_the_right_answer()
    {
        // Pressure and CallsInLoop keep far more than R6 to R9 alive over a call; the rest must go to the stack.
        Assert.True(Build("Pressure").Root.SpillBytes > 0, "Pressure was expected to spill");
        Assert.True(Build("CallsInLoop").Root.SpillBytes > 0, "CallsInLoop was expected to spill");
        // And a function with few values does not.
        Assert.Equal(0, Build("Ternary").Root.SpillBytes);
    }

    [Fact]
    public void Spill_slots_extend_the_frame_below_the_slots_and_scratch()
    {
        var (root, _, _) = Build("Pressure");

        Assert.Equal(root.Source.FrameBytes + root.SpillBytes, root.FrameBytes);
    }

    [Fact]
    public void Signed_division_is_rejected_with_the_fix()
    {
        var diagnostics = new DiagnosticBag();
        var function = new IlToIr(null, diagnostics).BuildFunction(IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, "SignedDivision"));

        Assert.NotNull(function);
        Assert.Null(BackendCompiler.Compile(function, diagnostics));
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.SignedDivision, error.Code);
        Assert.Contains("ISA v4", error.Message);
        Assert.Contains("unsigned", error.Message);
        Assert.NotNull(error.Location);
    }

    [Fact]
    public void A_simple_function_compiles_to_the_obvious_instructions()
    {
        var (ternary, _, _) = Build("Ternary");

        // `a > b ? a - b : b - a`: one signed 32-bit compare and jump, then each arm is a subtract where the value is and the return (a plain copy, the
        // subtraction having left the upper half clear).
        Assert.Equal(
            ["if w1 s> w2 goto +0x3", "w2 -= w1", "r0 = r2", "exit", "w1 -= w2", "r0 = r1", "exit"],
            Lines(ternary));
    }

    private static List<string> Lines(CompiledFunction f) =>
        Disassembler.Format(f).Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l[(l.IndexOf(':') + 1)..].Trim()).ToList();
}
