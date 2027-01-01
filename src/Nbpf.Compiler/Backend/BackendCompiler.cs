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

        var (compiled, spilled) = Compile(function, diagnostics, Spills.ThroughScratch);
        if (compiled is null || !spilled || !function.Optimize)
            return compiled;

        // A value that has no register for its whole life need not be on the stack for all of it: it can be reloaded into whatever register is free
        // where it is used and stay there, and R0 and R5 need not be kept aside for the reloads. Whether that comes out shorter depends on how the
        // registers then fall, so the function is compiled each way and the shortest is kept (the first, on a tie).
        foreach (var way in (ReadOnlySpan<Spills>)[Spills.ThroughAny, Spills.ThroughAnyWithEveryRegister])
        {
            var (other, _) = Compile(function, new DiagnosticBag(), way);
            if (other is not null && (other.Instructions.Length, other.FrameBytes).CompareTo((compiled.Instructions.Length, compiled.FrameBytes)) < 0)
                compiled = other;
        }

        return compiled;
    }

    internal static (CompiledFunction? Compiled, bool Spilled) Compile(IrFunction function, DiagnosticBag diagnostics, Spills way)
    {
        // What the selector leaves out because a comparison of the program's bounded a value holds while the compared value is in a register. Whether it is
        // is known after allocation, so a function where one was spilled is selected again without that comparison's word, until none is.
        var distrusted = new HashSet<IrInst>();
        MFunction? machine;
        int spills;
        bool spilled;
        while (true)
        {
            var selector = new Selector(function, diagnostics, distrusted);
            machine = selector.Select();
            if (machine is null)
                return (null, false);

            if (function.Optimize)
            {
                Coalescer.WidenCleanMoves(machine);
                Coalescer.WidenMovesReadAsHalves(machine);
                Coalescer.Run(machine);
            }

            // The registers as they are named now, after coalescing and before the allocator writes machine registers over them.
            var relied = selector.Relied().Select(r => (r.Compare, Register: r.Jump?.Dst)).ToList();
            var allocator = new RegisterAllocator(machine, relied.Where(r => r.Register is not null).Select(r => r.Register!.Value).ToHashSet(), way);
            spills = allocator.Allocate();
            spilled = allocator.Spilled;
            var lost = relied.Where(r => r.Register is not { } register || allocator.OnStack(register)).Select(r => r.Compare).ToList();
            if (lost.Count == 0)
                break;
            distrusted.UnionWith(lost);
        }

        if (function.Optimize)
        {
            spills = SpillReloads.Run(machine, machine.FixedFrameBytes);
            BlockMerger.Run(machine);
            LoopLayout.Run(machine);
        }

        return (Emitter.Emit(machine, spills, diagnostics), spilled);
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
