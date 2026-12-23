using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// Checks every helper call against the kernel the object targets: a helper the target is too old for
/// (NBPF5001), one that no measured kernel lets this program type call (NBPF5002), and one the program
/// type may call only from a newer release (NBPF5003). Each message names the release that is needed,
/// at the C# line of the call. A helper called from a function that several programs share is checked for
/// each program, so a helper one program may call and another may not is reported once, for the other.
/// </summary>
internal static class HelperChecker
{
    private static readonly KernelVersion XdpFragsSince = new(5, 18);

    internal static void Run(IrModule module, KernelVersion target, DiagnosticBag diagnostics, IReadOnlyList<ProbedKernel>? probed = null)
    {
        var reported = new HashSet<(string Code, SourceLocation? Where, string Helper)>();
        foreach (var program in module.Functions.Where(f => f.Program is not null))
        {
            var kind = program.Program!.Kind;
            // An freplace program is verified as the type of the program whose function it replaces, which its context says where only one type has it.
            if (kind == ProgramKind.Freplace && program.Method.Signature.Parameters.Any(p => p is NamedSig { FullName: "Nbpf.Kernel.XdpContext" }))
                kind = ProgramKind.Xdp;
            // The kernel takes an xdp.frags program only from the release that has them, and a program type a newer kernel added loads on nothing older, so
            // what those releases added is there.
            var floor = program.Program.Section == "xdp.frags" && target < XdpFragsSince ? XdpFragsSince : target;
            if (TracingProgramTypes.Since(program.Program) is { } since && since > floor)
                floor = since;
            foreach (var call in CallsReachableFrom(program))
            {
                var info = HelperTable.FindByKernelName(call.Op == Op.RingbufReserve ? "bpf_ringbuf_reserve" : (string)call.Aux!);
                if (info is null)
                    continue; // the selector reports a name that is not in the table

                var decision = HelperAvailability.Decide(info, kind, floor, probed, program.Program.Section);
                if (decision.Verdict == HelperVerdict.Allowed)
                    continue;

                var (code, message) = decision.Verdict switch
                {
                    HelperVerdict.TooNew => (DiagnosticCodes.HelperTooNew,
                        $"'{info.KernelName}' needs Linux {decision.Needs} or later (it was added in {info.Since}), but the target kernel is {floor}. " +
                        $"Raise the target kernel to {decision.Needs}, or avoid this helper."),
                    HelperVerdict.NeedsNewerKernel => (DiagnosticCodes.HelperNeedsNewerKernel,
                        $"'{info.KernelName}' cannot be called from {kind} programs on the target kernel {floor}, but can on Linux {decision.Needs} ({decision.Detail}). " +
                        $"Raise the target kernel to {decision.Needs}, or avoid this helper."),
                    _ => (DiagnosticCodes.HelperWrongProgramType,
                        $"'{info.KernelName}' cannot be called from {kind} programs: {decision.Detail}. " +
                        "The kernel's verifier would refuse the program; call it from a program type that may."),
                };

                if (reported.Add((code, call.Loc, info.KernelName)))
                    diagnostics.Error(code, message, call.Loc);
            }
        }
    }

    /// <summary>The helper calls in a program and in every function it calls, directly or not.</summary>
    private static IEnumerable<IrInst> CallsReachableFrom(IrFunction program)
    {
        var seen = new HashSet<IrFunction>();
        var pending = new Stack<IrFunction>();
        pending.Push(program);
        while (pending.Count > 0)
        {
            var function = pending.Pop();
            if (!seen.Add(function))
                continue;
            foreach (var inst in function.Instructions)
            {
                if (inst.Op is Op.CallHelper or Op.RingbufReserve)
                    yield return inst;
                else if (inst.Op is Op.Call or Op.FuncAddr && inst.Aux is IrFunction callee)
                    pending.Push(callee);
            }
        }
    }
}
