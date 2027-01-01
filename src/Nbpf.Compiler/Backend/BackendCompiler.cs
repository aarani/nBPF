using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Backend;

/// <summary>Compiles IR to BPF instructions.</summary>
public static class BackendCompiler
{
    /// <summary>The stack BPF gives a whole call chain, and the granularity at which the verifier counts each frame.</summary>
    public const int StackLimit = 512;

    private const int FrameGranularity = 32;

    /// <summary>
    /// Compiles every function of the module. A function that cannot be lowered is reported and left out.
    /// Also checks the exact stack depth, now that spills are known.
    /// </summary>
    public static CompiledModule Compile(IrModule module, DiagnosticBag diagnostics)
    {
        var compiled = new List<CompiledFunction>();
        foreach (var function in module.Functions.OrderBy(f => f.Program is null))
        {
            if (Compile(function, diagnostics) is { } result)
                compiled.Add(result);
        }

        CheckStack(compiled, diagnostics);
        return new CompiledModule(module, compiled);
    }

    /// <summary>Compiles one function, or null with the reasons in <paramref name="diagnostics"/>.</summary>
    public static CompiledFunction? Compile(IrFunction function, DiagnosticBag diagnostics)
    {
        if (function.FrameBytes < 0)
            Analysis.StackAccounting.Frame(function);

        var machine = new Selector(function, diagnostics).Select();
        if (machine is null)
            return null;

        if (function.Optimize)
        {
            Coalescer.WidenCleanMoves(machine);
            Coalescer.WidenMovesReadAsHalves(machine);
            Coalescer.Run(machine);
        }

        var spills = new RegisterAllocator(machine).Allocate();
        if (function.Optimize)
        {
            spills = SpillReloads.Run(machine, machine.FixedFrameBytes);
            BlockMerger.Run(machine);
        }

        return Emitter.Emit(machine, spills, diagnostics);
    }

    /// <summary>
    /// The verifier counts each frame rounded up to 32 bytes (and at least 32) and adds them along the call
    /// chain. That is exact where the IR-level estimate was a lower bound.
    /// </summary>
    private static void CheckStack(List<CompiledFunction> functions, DiagnosticBag diagnostics)
    {
        var byFunction = functions.ToDictionary(f => f.Source);
        var depth = new Dictionary<CompiledFunction, int>();

        int Depth(CompiledFunction function, HashSet<CompiledFunction> path)
        {
            if (depth.TryGetValue(function, out var known))
                return known;
            if (!path.Add(function))
                return 0;

            var below = function.Relocations
                .Where(r => r.Kind is RelocKind.Call or RelocKind.Function && byFunction.ContainsKey((IrFunction)r.Target))
                .Select(r => Depth(byFunction[(IrFunction)r.Target], path))
                .DefaultIfEmpty(0)
                .Max();
            path.Remove(function);
            return depth[function] = Round(function.FrameBytes) + below;
        }

        foreach (var program in functions.Where(f => f.Source.Program is not null))
        {
            var total = Depth(program, []);
            if (total <= StackLimit)
                continue;

            diagnostics.Error(
                DiagnosticCodes.StackLimit,
                $"'{program.Name}' needs {total} bytes of stack once register spills are counted ({program.SpillBytes} bytes of spills in the program itself), over BPF's {StackLimit}-byte limit. " +
                "Each frame counts in units of 32 bytes. Keep fewer values live across calls, or move large structs into a map.",
                program.Lines.FirstOrDefault(l => l is not null));
        }
    }

    private static int Round(int frame) => (Math.Max(frame, 1) + FrameGranularity - 1) / FrameGranularity * FrameGranularity;
}
