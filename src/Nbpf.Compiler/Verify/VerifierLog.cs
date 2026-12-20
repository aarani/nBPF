using System.Text.RegularExpressions;

namespace Nbpf.Compiler.Verify;

/// <summary>What the verifier said when it refused a program, cut down to the parts that matter.</summary>
/// <param name="Insn">The instruction the verifier was at, in the linked program (the last instruction line of the log), or null.</param>
/// <param name="InsnText">That instruction as the log prints it (<c>call bpf_get_current_task#35</c>), or empty.</param>
/// <param name="Reason">The lines after it up to the summary: the kernel's own reason.</param>
internal sealed record VerifierVerdict(int? Insn, string InsnText, IReadOnlyList<string> Reason)
{
    /// <summary>The reason as one line.</summary>
    internal string ReasonText => string.Join(" ", Reason);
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
            reason.Add(line);
        }

        // The refusals that name an instruction of their own: where a loop was found, where a reference was taken.
        return new VerifierVerdict(insn, text, reason);
    }

    /// <summary><c>12: (61) r4 = *(u32 *)(r3 +8) ; state</c>. The first line of a log, <c>0: R1=ctx()</c>, is state, not an instruction.</summary>
    [GeneratedRegex(@"^(?<n>\d+): \([0-9a-f]{2}\) (?<text>.*)$")]
    private static partial Regex InstructionLine();

    [GeneratedRegex(@"^(processed \d+ insns|cur state:|old state:|verification time|max_states_per_insn|stack depth)")]
    private static partial Regex Stop();
}
