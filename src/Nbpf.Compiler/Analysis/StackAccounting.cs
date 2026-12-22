using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// Adds up the stack a program needs along its deepest call chain and reports the programs
/// over BPF's 512 bytes (NBPF2009), with where the bytes go. Slots and the scratch the map
/// calls need for their key and value are counted here; register spills are the backend's
/// (M4), so this is a lower bound that errs toward accepting.
/// </summary>
public static class StackAccounting
{
    /// <summary>The stack BPF gives a whole call chain.</summary>
    public const int Limit = 512;

    /// <summary>Computes the frame of every function in the module and reports the programs that are too deep.</summary>
    public static void Run(IrModule module, DiagnosticBag diagnostics)
    {
        foreach (var function in module.Functions)
            Frame(function);

        var deepest = new Dictionary<IrFunction, IrFunction?>();
        foreach (var function in module.Functions)
            Chain(function, deepest, []);

        foreach (var program in module.Functions.Where(f => f.Program is not null && f.ChainBytes > Limit))
        {
            var path = new List<IrFunction> { program };
            for (var next = deepest[program]; next is not null; next = deepest[next])
                path.Add(next);

            var largest = path.SelectMany(f => f.Slots.Select(s => (Function: f, Slot: s))).OrderByDescending(p => p.Slot.Size).FirstOrDefault();
            var detail = string.Join(" then ", path.Select(f => $"{f.Name} {f.FrameBytes}"));
            var biggest = largest.Slot is null ? "" : $" The largest is {largest.Slot.Name} ({largest.Slot.Type}), {largest.Slot.Size} bytes.";
            diagnostics.Error(
                DiagnosticCodes.StackLimit,
                $"'{program.Name}' needs at least {program.ChainBytes} bytes of stack along its deepest call chain ({detail}), over BPF's {Limit}-byte limit " +
                $"(this counts struct locals and map-call scratch; register spills come on top).{biggest} Keep large structs in a map, or read fewer headers into locals.",
                program.Instructions.Select(i => i.Loc).FirstOrDefault(l => l is not null));
        }
    }

    /// <summary>Computes the IR-level frame of one function (slots and map scratch).</summary>
    public static void Frame(IrFunction function)
    {
        var slots = function.Slots.Sum(s => RoundUp(s.Size));
        var scratch = 0;
        foreach (var inst in function.Instructions)
        {
            var map = inst.Aux as MapInfo;
            scratch = Math.Max(scratch, inst.Op switch
            {
                Op.MapLookup or Op.MapDelete => RoundUp(Size(map?.Key)),
                Op.MapUpdate => RoundUp(Size(map?.Key)) + RoundUp(Size(map?.Value)),
                _ => 0,
            });
        }

        function.TemporaryBytes = scratch;
        function.FrameBytes = slots + scratch;
    }

    private static int Size(IL.TypeSig? type) => type is null ? 8 : TypeLayouts.Of(type, out _)?.Size ?? 8;

    private static int RoundUp(int bytes) => (bytes + 7) / 8 * 8;

    /// <summary>The frame of <paramref name="function"/> plus the deepest chain below it. Recursion was ruled out earlier; a cycle is cut rather than followed.</summary>
    private static int Chain(IrFunction function, Dictionary<IrFunction, IrFunction?> deepest, HashSet<IrFunction> active)
    {
        if (function.ChainBytes >= 0)
            return function.ChainBytes;
        if (!active.Add(function))
            return 0;

        var below = 0;
        IrFunction? next = null;
        foreach (var callee in function.Instructions.Where(i => i.Op is Op.Call or Op.FuncAddr).Select(i => (IrFunction)i.Aux!).Distinct())
        {
            var depth = Chain(callee, deepest, active);
            if (depth > below)
            {
                below = depth;
                next = callee;
            }
        }

        active.Remove(function);
        deepest[function] = next;
        function.ChainBytes = function.FrameBytes + below;
        return function.ChainBytes;
    }
}
