using System.Text.RegularExpressions;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Verifier;

/// <summary>The codes of the refusals explained: the ones <c>nbpf-compiler verify</c> reports them with (<c>DiagnosticCodes</c>).</summary>
internal static class VerifierCodes
{
    internal const string Refused = "NBPF7001";
    internal const string Helper = "NBPF7002";
    internal const string Loop = "NBPF7003";
    internal const string License = "NBPF7004";
    internal const string Stack = "NBPF7005";
    internal const string Null = "NBPF7006";
    internal const string Reference = "NBPF7007";
    internal const string Context = "NBPF7008";
    internal const string Uninitialized = "NBPF7009";
    internal const string Packet = "NBPF7010";
}

/// <summary>What the translator knows about the program the kernel refused, besides the log.</summary>
/// <param name="Section">The section the program was in (<c>xdp</c>): its program type.</param>
/// <param name="License">The object's license, which GPL-only helpers check.</param>
/// <param name="Release">The running kernel's release string (<c>6.8.12-nbpf</c>), when known.</param>
/// <param name="FromNbpfCompiler">
/// Whether the nBPF compiler wrote the object, and so the program is C#: advice may then name what C# has (<c>IsNull</c>, <c>[BpfObject]</c>), the compiler's
/// diagnostics and its options. For any other object it is put in words that fit a program in any language.
/// </param>
internal sealed record AdviceContext(string Section, string? License, string? Release, bool FromNbpfCompiler = true)
{
    /// <summary>The words for the object's source: <paramref name="cSharp"/> for the compiler's objects, <paramref name="any"/> for the rest.</summary>
    internal string Words(string cSharp, string any) => FromNbpfCompiler ? cSharp : any;

    /// <summary>The release's major and minor, which is what a helper's first release is compared with.</summary>
    internal Version? Running =>
        Release?.Split('.') is [var major, var minor, ..] && int.TryParse(major, out var first) && int.TryParse(minor, out var second) && first >= 0 && second >= 0
            ? new Version(first, second)
            : null;
}

/// <summary>One refusal, explained: a code, advice, and where to point when it is not where the verifier stopped.</summary>
/// <param name="Code">The <see cref="VerifierCodes"/> code.</param>
/// <param name="Message">The advice, with the kernel's own words.</param>
/// <param name="Insn">The instruction to report at, when the reason names a better one than the last the verifier looked at.</param>
internal sealed record Advice(string Code, string Message, int? Insn = null);

/// <summary>
/// Turns the verifier's reason for refusing a program into advice about the code that caused it: C#, or, for an object the compiler did not write, whatever
/// it was (<see cref="AdviceContext.FromNbpfCompiler"/>). The rules are the
/// refusals the compiler's own output can reach or a user can provoke; anything else is reported with the kernel's
/// words and the line they point to. The wording the rules match was read from real logs on 6.8 and 6.18 (and
/// differs between them: <c>unknown func</c> became <c>program of this type cannot use helper</c>).
/// </summary>
internal static partial class VerifierAdvice
{
    internal static Advice Explain(VerifierVerdict verdict, AdviceContext context)
    {
        var reason = verdict.ReasonText;
        var kernel = reason.Length > 0 ? $" (the kernel said: {reason})" : "";

        if (MissingHelper().Match(reason) is { Success: true } missing)
        {
            var id = int.Parse(missing.Groups["id"].Value);
            // Two calls to helpers that do not exist are the loader's own, put where an instruction could not be made for this kernel. The verifier refuses them
            // only where it can reach them.
            return id switch
            {
                CoreRelocator.PoisonCallImm => new Advice(VerifierCodes.Refused,
                    $"this uses a kernel type, field or enum value that {context.Release ?? "this kernel"} does not have, so the loader could not relocate the instruction " +
                    $"(CO-RE). Run on a kernel that has it, or keep the program from reaching it on this one{kernel}."),
                BpfLinker.NotCreatedMapLoad => new Advice(VerifierCodes.Refused,
                    $"this uses per-CPU global data (a .percpu variable), which needs Linux 7.3, and {context.Release ?? "this kernel"} cannot hold it. " +
                    $"Run on Linux 7.3 or later, or use a per-CPU map{kernel}."),
                _ => ExplainHelper(id, context, kernel),
            };
        }

        if (reason.Contains("GPL-restricted", StringComparison.Ordinal))
        {
            var name = CalledHelper().Match(verdict.InsnText) is { Success: true } called ? $"'{called.Groups["name"].Value}'" : "this helper";
            return new Advice(VerifierCodes.License,
                $"{name} may only be called from a GPL-licensed program, and this object's license is '{context.License ?? "unknown"}'. " +
                context.Words("Declare [BpfObject(License = \"GPL\")] on the class", "Give the object a GPL-compatible license (its \"license\" section)") +
                $", or avoid the helper{kernel}.");
        }

        if (Unreleased().Match(reason) is { Success: true } leaked)
            return new Advice(VerifierCodes.Reference, ExplainLeak(verdict.TakenBy, context) + kernel + ".", int.Parse(leaked.Groups["insn"].Value));

        if (reason.Contains("reference leak", StringComparison.Ordinal))
            return new Advice(VerifierCodes.Reference,
                $"something acquired earlier (a ring buffer record, a socket) is still held when the program ends. Give it back on every path{kernel}.");

        if (InfiniteLoop().Match(reason) is { Success: true } infinite)
            return new Advice(VerifierCodes.Loop,
                "the verifier cannot see this loop end: it found the same state again. Count with a variable that moves by a constant " +
                $"and stop at a bounded value, or add a step cap to the condition{kernel}.", int.Parse(infinite.Groups["insn"].Value));

        if (reason.Contains("BPF program is too large", StringComparison.OrdinalIgnoreCase) || reason.Contains("too many instructions", StringComparison.OrdinalIgnoreCase)
            || reason.Contains("back-edge", StringComparison.Ordinal)
            || reason.Contains("jumps is too complex", StringComparison.Ordinal)
            || reason.Contains("log filled up", StringComparison.Ordinal))
            return new Advice(VerifierCodes.Loop,
                "the verifier gave up here: it would have to walk more than its budget (a million instructions, or a long run of jumps), which is what a loop with no short bound costs. " +
                $"Bound the loop (a constant, a clamped or checked value, or a step cap) or lower its iterations{kernel}.");

        if (reason.Contains("tail_calls are not allowed", StringComparison.Ordinal))
            return new Advice(VerifierCodes.Stack,
                $"a tail call is refused because the stack in use in the calling frames is too large for it. Use less stack, or call fewer subprograms before the tail call{kernel}.");

        if (StackReason().IsMatch(reason))
            return new Advice(VerifierCodes.Stack,
                "this function reads or writes the stack out of range, or the call chain uses more stack than BPF allows in all (512 bytes; from Linux 7.4, more for some programs). " +
                context.Words("The compiler counts locals and map scratch (NBPF2009), so this may be spills: use fewer live values here",
                    "Keep accesses inside the stack, and put large values in a map or use fewer of them at once") + $"{kernel}.");

        if (NullDereference().IsMatch(reason))
            return new Advice(VerifierCodes.Null,
                "a pointer that can be null is used here. " +
                context.Words("Check IsNull on the lookup (or Reserve) result first; the compiler normally reports this as NBPF1001",
                    "Check what the lookup (or reservation) returned against null before using it") + $"{kernel}.");

        if (reason.Contains("invalid bpf_context access", StringComparison.Ordinal))
            return new Advice(VerifierCodes.Context,
                $"this reads the program's context at an offset or size the kernel does not allow for this program type{kernel}.");

        if (Uninitialized().IsMatch(reason))
            return new Advice(VerifierCodes.Uninitialized,
                "a register is read here before anything set it" +
                context.Words(". The compiler should not produce this: please report it with the program",
                    ": every register has to be set before it is read, and R0, the return value, before the program returns") + $"{kernel}.");

        if (reason.Contains("invalid access to packet", StringComparison.Ordinal) || reason.Contains("math between pkt pointer", StringComparison.Ordinal))
            return new Advice(VerifierCodes.Packet,
                "the verifier could not prove this packet access is inside the packet. " +
                context.Words("Packet.TryRead, Has and RefAt emit the check it needs; if this came from them, please report it with the program",
                    "Compare the pointer plus the size of the access with the end of the packet (data_end) first, on the same path") + $"{kernel}.");

        return Unexplained(reason);
    }

    /// <summary>A refusal no rule has advice for: the kernel's words and the line they point to.</summary>
    internal static Advice Unexplained(string reason) =>
        new(VerifierCodes.Refused, $"the kernel's verifier refused the program here: {(reason.Length > 0 ? reason : "no reason in its log")}.");

    /// <summary>What was not given back, by the call that took it.</summary>
    private static string ExplainLeak(string takenBy, AdviceContext context)
    {
        var call = CalledHelper().Match(takenBy) is { Success: true } called ? called.Groups["name"].Value : "";
        return call switch
        {
            "bpf_ringbuf_reserve" or "bpf_ringbuf_reserve_dynptr" =>
                "this ring buffer record is reserved here and not submitted or discarded on every path before the program ends. " +
                context.Words("Call Submit or Discard on it before every return after the null check",
                    "Call bpf_ringbuf_submit or bpf_ringbuf_discard (or their dynptr forms) on it before every return after the null check"),
            // The lookup helpers, and a lookup in a socket map, which is the one map lookup that hands out a reference.
            "bpf_sk_lookup_tcp" or "bpf_sk_lookup_udp" or "bpf_skc_lookup_tcp" or "bpf_map_lookup_elem" =>
                "this socket is looked up here and not released on every path before the program ends. " +
                context.Words("Call Bpf.SkRelease", "Call bpf_sk_release") + " on it before every return after the null check",
            _ => "what is acquired here is not given back on every path before the program ends. Release it before every return after the null check",
        };
    }

    private static Advice ExplainHelper(int id, AdviceContext context, string kernel)
    {
        var type = context.Section.Split('/')[0];
        if (KernelHelpers.Find(id) is not { } helper)
            return new Advice(VerifierCodes.Helper,
                $"helper #{id} does not exist: the newest {context.Words("the compiler knows", "known here")} is #{KernelHelpers.All.Length} (Linux {KernelHelpers.NewestRelease}){kernel}.");

        if (context.Running is { } running && helper.Since > running)
            return new Advice(VerifierCodes.Helper,
                $"'{helper.KernelName}' was added in Linux {helper.Since}, and this kernel is {context.Release}. Run on Linux {helper.Since} or later, " +
                $"or avoid the helper{context.Words($" (compile with --target-kernel {helper.Since} to have the compiler say so earlier)", "")}{kernel}.");

        // Which program types the measured kernels let call it, from the newest kernel measured.
        var newest = KernelHelpers.Measured.OrderBy(k => k.Version).LastOrDefault();
        var allowed = newest is null
            ? ""
            : newest.Available.Where(t => t.Value.Contains(id)).Select(t => t.Key).Order().ToList() is { Count: > 0 } types
                ? $" On {newest.Release} it can be called from {string.Join(", ", types)} programs."
                : $" None of the program types measured on {newest.Release} may call it.";
        return new Advice(VerifierCodes.Helper,
            $"'{helper.KernelName}' (added in Linux {helper.Since}) cannot be called from {type} programs on {context.Release ?? "this kernel"}.{allowed}{kernel}");
    }

    [GeneratedRegex(@"(?:invalid func|unknown func|program of this type cannot use helper) \S+#(?<id>-?\d+)")]
    private static partial Regex MissingHelper();

    [GeneratedRegex(@"call (?<name>\w+)#(?<id>\d+)")]
    private static partial Regex CalledHelper();

    [GeneratedRegex(@"Unreleased reference id=\d+ alloc_insn=(?<insn>\d+)")]
    private static partial Regex Unreleased();

    [GeneratedRegex(@"infinite loop detected at insn (?<insn>\d+)")]
    private static partial Regex InfiniteLoop();

    [GeneratedRegex(@"invalid (?:write to|read from) stack|invalid stack off|combined stack size|stack depth|call stack of \d+ frames")]
    private static partial Regex StackReason();

    [GeneratedRegex(@"invalid mem access '\w*_or_null'|type=\w*_or_null expected=")]
    private static partial Regex NullDereference();

    [GeneratedRegex(@"R\d+ !read_ok")]
    private static partial Regex Uninitialized();
}
