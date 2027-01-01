using System.Text.RegularExpressions;

namespace Nbpf.Core.Verifier;

/// <summary>What the verifier said when it refused a program, cut down to the parts that matter.</summary>
/// <param name="Insn">The instruction the verifier was at, in the linked program (the last instruction line of the log), or null.</param>
/// <param name="InsnText">That instruction as the log prints it (<c>call bpf_get_current_task#35</c>), or empty.</param>
/// <param name="Reason">The lines after it up to the summary: the kernel's own reason.</param>
internal sealed record VerifierVerdict(int? Insn, string InsnText, IReadOnlyList<string> Reason)
{
    /// <summary>The reason as one line.</summary>
    internal string ReasonText => string.Join(" ", Reason);

    /// <summary>The instruction that took the reference the refusal says was not released (<c>call bpf_skc_lookup_tcp#99</c>), or empty when it names none or the log has lost it.</summary>
    internal string TakenBy { get; init; } = "";
}

/// <summary>
/// Reads a verifier log (log level 1). Every instruction it checks is printed as <c>N: (opcode) text ; state</c>, so the
/// last such line is where it stopped, and what follows it, up to the <c>processed</c> summary, is why. The register
/// state it prints after each instruction differs from kernel to kernel (<c>R1_w=</c> or <c>R1=</c>) and is not read.
/// </summary>
internal static partial class VerifierLog
{
    internal static VerifierVerdict Parse(string log)
    {
        var lines = log.Replace("\r", "").Split('\n');
        var last = -1;
        for (var i = 0; i < lines.Length; i++)
            if (InstructionLine().IsMatch(lines[i]))
                last = i;

        int? insn = null;
        var text = "";
        if (last >= 0)
        {
            var m = InstructionLine().Match(lines[last]);
            insn = int.Parse(m.Groups["n"].Value);
            text = m.Groups["text"].Value.Split(';')[0].Trim();
        }

        var reason = new List<string>();
        for (var i = last + 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
                continue;
            if (Stop().IsMatch(line))
                break;
            if (SourceLine().IsMatch(line))
                continue; // from the line info the object was loaded with, not a reason
            if (Backtrack().IsMatch(line))
                continue; // the verifier's account of how it worked back through a value's history, not the reason it refused
            reason.Add(line);
        }

        // The refusals that name an instruction of their own: where a loop was found, where a reference was taken. For a reference, what took it says what it is,
        // so that instruction's text is kept too.
        var taken = "";
        if (AllocInsn().Match(string.Join(" ", reason)) is { Success: true } alloc)
            foreach (var line in lines)
                if (InstructionLine().Match(line) is { Success: true } at && at.Groups["n"].Value == alloc.Groups["insn"].Value)
                    taken = at.Groups["text"].Value.Split(';')[0].Trim();

        return new VerifierVerdict(insn, text, reason) { TakenBy = taken };
    }

    [GeneratedRegex(@"Unreleased reference id=\d+ alloc_insn=(?<insn>\d+)")]
    private static partial Regex AllocInsn();

    /// <summary><c>12: (61) r4 = *(u32 *)(r3 +8) ; state</c>. The first line of a log, <c>0: R1=ctx()</c>, is state, not an instruction.</summary>
    [GeneratedRegex(@"^(?<n>\d+): \([0-9a-f]{2}\) (?<text>.*)$")]
    private static partial Regex InstructionLine();

    /// <summary>The source line the kernel prints above the instructions it came from (<c>; return XdpAction.Pass; @ XdpDrop.cs:12</c>), and, in what it says of a loop, after an instruction number (<c>12: ; while (true)</c>).</summary>
    [GeneratedRegex(@"^(\d+: )?;( |$)")]
    private static partial Regex SourceLine();

    /// <summary>
    /// Where the reason ends: the summary, a dump of states, or the report that from 7.3 follows the kernel's one-line reason (<c>Verification failed: Policy:
    /// ...</c>, then why, the source and instructions around it, and a suggestion). The report says the reason again, at length, and prints kernel addresses,
    /// which differ from load to load; it stays in the log.
    /// </summary>
    [GeneratedRegex(@"^(processed \d+ insns|cur state:|old state:|verification time|max_states_per_insn|stack depth|Verification failed:)")]
    private static partial Regex Stop();

    /// <summary>
    /// The lines that follow the instruction a long walk ended on, which are not a reason: the precision-tracking account of 5.15 and later
    /// (<c>last_idx 10 first_idx 14</c>, <c>regs=8 stack=0 before 21: (05) goto pc-12</c>) and the register state the verifier prints with it.
    /// </summary>
    [GeneratedRegex(@"^(last_idx \d+ first_idx \d+|regs=[0-9a-f]+ stack=|parent didn't have regs|falling back to forcing all scalars precise|mark_precise|math between .* is not allowed for|R\d+(_\w+)?=|fp-?\d+(_\w+)?=)")]
    private static partial Regex Backtrack();
}
