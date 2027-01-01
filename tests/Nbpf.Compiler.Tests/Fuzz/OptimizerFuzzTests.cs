using System.Reflection;
using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Optimization;
using Xunit;
using Xunit.Abstractions;

namespace Nbpf.Compiler.Tests.Fuzz;

/// <summary>
/// The optimizer's IR passes under the fuzzer: each seed's random program is generated twice, one copy is rewritten (header reads, dead stores,
/// simplification) and compiled, and its instructions must compute what the copy that was left alone computes, on the inputs <see cref="IrFuzzTests"/>
/// uses. The comparison, the check of the encoding and the seeds are that class's own, called as they are, so that the two runs differ in nothing but the
/// passes; <c>NBPF_FUZZ_SEEDS</c> replays a seed or runs more, as there.
/// </summary>
public class OptimizerFuzzTests(ITestOutputHelper log)
{
    private const int Inputs = 3;

    private static T Borrowed<T>(string name) where T : Delegate =>
        typeof(IrFuzzTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)?.CreateDelegate<T>()
        ?? throw new InvalidOperationException($"IrFuzzTests has no {name}: the optimizer's fuzz run uses its comparison");

    private static readonly Func<(int First, int Last, bool Fixed)> Range = Borrowed<Func<(int, int, bool)>>("Range");
    private static readonly Action<FuzzProgram, List<CompiledFunction>, Random> Compare = Borrowed<Action<FuzzProgram, List<CompiledFunction>, Random>>("Compare");
    private static readonly Func<CompiledFunction, List<string>> Encoding = Borrowed<Func<CompiledFunction, List<string>>>("Encoding");
    private static readonly Func<int, int, int> HashCode = Borrowed<Func<int, int, int>>("HashCode");

    [Fact]
    public void Random_functions_rewritten_by_the_optimizer_compute_what_they_computed_before()
    {
        var (first, last, _) = Range();
        int functions = 0, before = 0, after = 0;
        for (var seed = first; seed <= last; seed++)
        {
            before += new IrGenerator(seed).Generate().Functions.Sum(f => f.Instructions.Count());
            foreach (var compiled in Check(seed))
            {
                functions++;
                after += compiled.Source.Instructions.Count();
            }
        }

        log.WriteLine($"seeds {first}-{last}: {functions} functions, {before} IR instructions before the optimizer and {after} after");
        Assert.True(after < before, "the optimizer found nothing to do in any of the programs");
    }

    /// <summary>The optimizer's passes over the IR, as the front end runs them, on a generated program: callers before what they call.</summary>
    /// <returns>The functions that are left once those that were inlined everywhere are gone, the root first.</returns>
    private static List<IrFunction> Optimize(FuzzProgram program)
    {
        var order = new List<IrFunction>();
        var seen = new HashSet<IrFunction>();
        void Visit(IrFunction function)
        {
            if (!seen.Add(function))
                return;
            foreach (var call in function.Instructions.Where(i => i.Op is Op.Call or Op.FuncAddr))
                Visit((IrFunction)call.Aux!);
            order.Add(function);
        }

        foreach (var function in program.Functions)
            Visit(function);
        order.Reverse();

        // In the compiler's order (IlToIr.BuildModule).
        HeaderReads.Run(order);
        foreach (var function in order)
            DeadStores.Run(function);

        var functions = program.Functions.ToList();
        var (left, inlined) = Inliner.Run(functions, order, [program.Root]);
        if (inlined)
        {
            HeaderReads.Run(left);
            foreach (var function in left)
                DeadStores.Run(function);
        }

        var measuring = new PacketWrites(left);
        foreach (var function in left)
        {
            // Every loop that can be, not only the ones over a packet that the compiler takes: the random programs have few of those.
            LoopUnroller.Run(function, measuring, every: true);
            LoopInvariants.Run(function, measuring);
        }

        var packets = new PacketWrites(left);
        foreach (var function in left)
        {
            Simplify.Run(function);
            if (CommonValues.Run(function, packets))
                DeadStores.Run(function);
            Simplify.Run(function);
            while (Branches.Fold(function))
                Simplify.Run(function);
            Assert.Empty(IrVerifier.Verify(function));
        }

        return functions;
    }

    /// <summary>Generates the seed's program twice, optimizes and compiles the second, and compares its instructions with what the first computes.</summary>
    private static List<CompiledFunction> Check(int seed)
    {
        FuzzProgram? program = null, lowered = null;
        var compiled = new List<CompiledFunction>();
        try
        {
            program = new IrGenerator(seed).Generate();
            lowered = new IrGenerator(seed).Generate();
            var diagnostics = new DiagnosticBag();
            foreach (var function in lowered.Functions)
                KindAnalysis.Run(function, diagnostics);
            var left = Optimize(lowered);
            Assert.Empty(diagnostics);
            Assert.Same(lowered.Root, left[0]);

            foreach (var function in left)
            {
                var code = BackendCompiler.Compile(function, diagnostics);
                Assert.True(code is not null, string.Join('\n', diagnostics));
                compiled.Add(code);
                Assert.Empty(Encoding(code));
            }

            for (var input = 0; input < Inputs; input++)
                Compare(program, compiled, new Random(HashCode(seed, input)));
            return compiled;
        }
        catch (Exception e)
        {
            var listing = new StringWriter();
            listing.WriteLine($"seed {seed} fails with the optimizer. Replay it with NBPF_FUZZ_SEEDS={seed}.");
            listing.WriteLine((e as TargetInvocationException)?.InnerException?.Message ?? e.Message);
            foreach (var function in program?.Functions ?? [])
            {
                listing.WriteLine();
                listing.WriteLine("as generated:");
                IrPrinter.Print(function, listing);
            }

            foreach (var function in lowered?.Functions ?? [])
            {
                listing.WriteLine();
                listing.WriteLine("as optimized:");
                IrPrinter.Print(function, listing);
            }

            foreach (var code in compiled)
                listing.Write(Disassembler.Format(code));
            throw new Xunit.Sdk.XunitException(listing.ToString());
        }
    }
}
