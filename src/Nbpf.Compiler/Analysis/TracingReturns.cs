using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// An fentry or fexit program returns 0: the verifier refuses any other value, so a return the compiler cannot see is 0 is an error at its line (NBPF2007).
/// </summary>
internal static class TracingReturns
{
    internal static void Check(IrModule module, DiagnosticBag diagnostics)
    {
        foreach (var function in module.Functions)
        {
            if (function.Program is not { Kind: ProgramKind.Fentry or ProgramKind.Fexit } program)
                continue;

            foreach (var ret in function.Instructions.Where(i => i.Op == Op.Return && i.Operands.Count > 0))
            {
                if (IsZero(ret.Operands[0], []))
                    continue;

                diagnostics.Error(
                    DiagnosticCodes.Signature,
                    $"a [{program.Kind}] program returns 0: the kernel's verifier refuses any other value, and '{function.Method.Name}' returns one that may not be 0.",
                    ret.Loc);
            }
        }
    }

    private static bool IsZero(IrInst value, HashSet<IrInst> seen) => value.Op switch
    {
        Op.Const => value.Imm == 0,
        Op.Phi => !seen.Add(value) || value.Operands.All(o => IsZero(o, seen)),
        _ => false,
    };
}
