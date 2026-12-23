using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// The verifier holds several program types to a range of return values (an fentry program returns 0, a cgroup program 0 or 1), so a value the compiler cannot
/// see is in the range is an error at its line (NBPF2007).
/// </summary>
internal static class ProgramReturns
{
    internal static void Check(IrModule module, DiagnosticBag diagnostics)
    {
        foreach (var function in module.Functions)
        {
            if (function.Program is not { } program || ProgramTypes.Returns(program) is not { } range)
                continue;

            foreach (var ret in function.Instructions.Where(i => i.Op == Op.Return && i.Operands.Count > 0))
            {
                if (Within(ret.Operands[0], range, []))
                    continue;

                diagnostics.Error(
                    DiagnosticCodes.Signature,
                    $"a [{program.Kind}] program in section {program.Section} returns {range}: the kernel's verifier refuses any other value, and '{function.Method.Name}' returns one the compiler cannot see is {(range.Low == range.High ? "that" : "one of them")}. Return constants.",
                    ret.Loc);
            }
        }
    }

    private static bool Within(IrInst value, ReturnRange range, HashSet<IrInst> seen) => value.Op switch
    {
        Op.Const => value.Imm >= range.Low && value.Imm <= range.High,
        Op.Phi => !seen.Add(value) || value.Operands.All(o => Within(o, range, seen)),
        // What the modules before an LSM or fmod_ret program decided is already in range, at any width.
        Op.Load when value.Aux is PreviousReturn => true,
        Op.Convert when value.Operands[0] is { Op: Op.Load, Aux: PreviousReturn } => true,
        // A comparison is 0 or 1.
        Op.Compare => range.Low <= 0 && range.High >= 1,
        // `x & 1` is at most the mask.
        Op.Binary when value.BinOp == BinOp.And => range.Low <= 0 && value.Operands.Any(o => o.Op == Op.Const && o.Imm >= 0 && o.Imm <= range.High),
        _ => false,
    };
}
