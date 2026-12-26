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
/// A call the target allows that passes a constant size larger than the structure had on that kernel is
/// warned about (NBPF5004).
/// What the verifier of a newer release refuses, and an older one took (<see cref="Removals"/>), is checked too: it is an error where the target is that
/// new, and a warning (NBPF5005) where it is older, since the program then loads on its target and not on the newer kernels.
/// </summary>
internal static class HelperChecker
{
    private static readonly KernelVersion XdpFragsSince = new(5, 18);

    /// <summary>Something the verifier accepted and from a release on refuses.</summary>
    /// <param name="Since">The first release that refuses it.</param>
    /// <param name="Losers">
    /// What a message calls the programs that lose it there ("Tc programs"), for a program of the kind given, or null for one that does not: it still can, or
    /// never could.
    /// </param>
    /// <param name="Code">The error where the target is <paramref name="Since"/> or newer.</param>
    /// <param name="Subject">
    /// What an instruction does it to, as a message begins (<c>'socks' is a socket map</c>), or null for an instruction that does not do it.
    /// </param>
    /// <param name="Action">What such a program did, completing "which Tc programs cannot ...".</param>
    /// <param name="Instead">What to do, a sentence of its own.</param>
    private sealed record Removal(
        KernelVersion Since, Func<ProgramKind, ProgramInfo, string?> Losers, string Code, Func<IrInst, string?> Subject, string Action, string Instead);

    private static readonly Removal[] Removals =
    [
        // A delete from a sockmap or sockhash (the verifier's may_update_sockmap).
        new(new(7, 3),
            (kind, _) => kind is ProgramKind.Xdp or ProgramKind.Tc or ProgramKind.SocketFilter or ProgramKind.FlowDissector ? $"{kind} programs" : null,
            DiagnosticCodes.HelperWrongProgramType, SocketMapDeleted, "delete from",
            "Delete from a sockops, sk_lookup or sk_reuseport program, or from the host."),
        // The same function, a release later: of the iterators, only the one over a socket map is left.
        new(new(7, 4),
            (kind, program) => kind == ProgramKind.Iterator && ProgramParameters.Function(program) != "sockmap" ? "Iterator programs on another target than sockmap" : null,
            DiagnosticCodes.HelperWrongProgramType, SocketMapDeleted, "delete from",
            "Delete from an iterator on sockmap or a sockops, sk_lookup or sk_reuseport program, or from the host."),
    ];

    private static string? SocketMapDeleted(IrInst inst) =>
        inst is { Op: Op.MapDelete, Aux: MapInfo { Kind: MapKind.SockMap or MapKind.SockHash } map } ? $"'{map.Name}' is a socket map" : null;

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
            CheckRemovals(program, kind, floor, reported, diagnostics);
            foreach (var call in ReachableFrom(program).Where(i => i.Op is Op.CallHelper or Op.RingbufReserve))
            {
                var info = HelperTable.FindByKernelName(call.Op == Op.RingbufReserve ? "bpf_ringbuf_reserve" : (string)call.Aux!);
                if (info is null)
                    continue; // the selector reports a name that is not in the table

                var decision = HelperAvailability.Decide(info, kind, floor, probed, program.Program.Section);
                if (decision.Verdict == HelperVerdict.Allowed)
                {
                    CheckStructureSizes(call, info, floor, reported, diagnostics);
                    continue;
                }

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

    /// <summary>
    /// Warns where a call gives a structure's size as a constant that is larger than the structure was on the target kernel: the program loads there, and the
    /// helper returns an error when it runs. Not an error, since a program may try the larger size and fall back to the smaller one. A size the compiler does
    /// not see is left alone.
    /// </summary>
    private static void CheckStructureSizes(IrInst call, HelperInfo info, KernelVersion target, HashSet<(string Code, SourceLocation? Where, string Helper)> reported, DiagnosticBag diagnostics)
    {
        foreach (var argument in HelperTable.GrownStructureArguments)
        {
            if (argument.Helper != info.KernelName || call.Operands[argument.SizeParameter] is not { Op: Op.Const, Imm: var size })
                continue;
            // The size on the target: that of the last release up to it. There is none below the structure's first release, where the helper is refused anyway.
            var had = argument.Sizes.LastOrDefault(s => s.Since <= target);
            if (had.Bytes == 0 || had.Bytes == argument.Sizes[^1].Bytes || size <= had.Bytes)
                continue;
            // The first release that takes this size, or the newest one that made the structure larger.
            var needs = argument.Sizes.FirstOrDefault(s => s.Bytes >= size, argument.Sizes[^1]).Since;

            if (reported.Add((DiagnosticCodes.HelperStructureTooNew, call.Loc, info.KernelName)))
                diagnostics.Warning(DiagnosticCodes.HelperStructureTooNew,
                    $"'{info.KernelName}' is given {size} bytes of struct {argument.Structure}, but on the target kernel {target} it takes at most {had.Bytes}: " +
                    $"Linux {needs} made the structure larger. An older kernel loads the program, and the helper returns an error when it runs. " +
                    $"Pass {argument.TypeName}.SizeFromLinux{had.Since.Major}_{had.Since.Minor} as the size, or raise the target kernel to {needs}.", call.Loc);
        }
    }

    /// <summary>
    /// What the program does that a release from the target on, or before it, refuses (<see cref="Removals"/>). A target kernel is a floor, so a program whose
    /// target is older than the release is told too: it compiles, and loads on its target and not on the newer kernels.
    /// </summary>
    private static void CheckRemovals(IrFunction program, ProgramKind kind, KernelVersion target, HashSet<(string Code, SourceLocation? Where, string Helper)> reported, DiagnosticBag diagnostics)
    {
        foreach (var removal in Removals)
        {
            if (removal.Losers(kind, program.Program!) is not { } programs)
                continue;

            foreach (var inst in ReachableFrom(program))
            {
                if (removal.Subject(inst) is not { } subject)
                    continue;

                if (target >= removal.Since)
                {
                    if (reported.Add((removal.Code, inst.Loc, subject)))
                        diagnostics.Error(removal.Code,
                            $"{subject}, which {programs} cannot {removal.Action} on the target kernel {target}: from Linux {removal.Since} " +
                            $"the kernel's verifier refuses the program. {removal.Instead}", inst.Loc);
                }
                else if (reported.Add((DiagnosticCodes.RefusedByNewerKernels, inst.Loc, subject)))
                {
                    diagnostics.Warning(DiagnosticCodes.RefusedByNewerKernels,
                        $"{subject}, which {programs} can {removal.Action} only before Linux {removal.Since}: the program loads on the target kernel {target}, " +
                        $"and from Linux {removal.Since} the kernel's verifier refuses it. {removal.Instead}", inst.Loc);
                }
            }
        }
    }

    /// <summary>The instructions of a program and of every function it calls, directly or not.</summary>
    private static IEnumerable<IrInst> ReachableFrom(IrFunction program)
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
                yield return inst;
                if (inst.Op is Op.Call or Op.FuncAddr && inst.Aux is IrFunction callee)
                    pending.Push(callee);
            }
        }
    }
}
