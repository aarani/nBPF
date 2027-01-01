using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;

namespace Nbpf.Core.Verifier;

/// <summary>A refusal explained: the verifier's reason as advice, at the source line it came from.</summary>
/// <param name="Code">The <see cref="VerifierCodes"/> code.</param>
/// <param name="Message">The advice, with the kernel's own words.</param>
/// <param name="Location">The source line, or null when the object does not say or the log names no instruction.</param>
internal sealed record Refusal(string Code, string Message, SourceLine? Location);

/// <summary>
/// Explains why the kernel refused a program of an object (docs/compiler/verifier-messages.md): the log says which instruction and why, the segments how the program was put
/// together, and the object's own line info which source line that is. The loader puts the result on its exception, and <c>nbpf-compiler verify</c> reports it
/// as a diagnostic.
/// </summary>
internal static class VerifierRefusals
{
    /// <summary>
    /// The section by which the nBPF compiler's objects are known, which holds <see cref="CompilerIdent"/>; a refusal of such an object is worded for C#
    /// (<see cref="AdviceContext.FromNbpfCompiler"/>). It is a string table: libbpf passes over one without a word, and leaves it out of an object it links
    /// from several, which is then no longer taken for the compiler's.
    /// </summary>
    internal const string IdentSection = ".nbpf.ident";

    /// <summary>What <see cref="IdentSection"/> holds, NUL-terminated.</summary>
    internal const string CompilerIdent = "nbpf-compiler";

    /// <summary>Whether the nBPF compiler wrote the object. Any other, and one an older compiler wrote, is advised in words that fit any source.</summary>
    internal static bool WrittenByNbpfCompiler(IElfObject elf) =>
        elf.FindSection(IdentSection) is { } ident && System.Text.Encoding.ASCII.GetString(ident.Data) == CompilerIdent + "\0";

    /// <summary>
    /// The refusal explained for the loader to put on its exception, or null when there is no log to explain. It throws nothing: what the caller gets is the
    /// kernel's refusal, with its log, whatever becomes of the explanation.
    /// </summary>
    internal static Refusal? TryExplain(BpfException refused, string log, IReadOnlyList<BpfInsnSegment> segments, byte[] objectFile, string? kernelRelease = null)
    {
        if (log.Length == 0)
            return null;
        try
        {
            return Explain(refused, log, segments, objectFile, kernelRelease ?? RunningRelease());
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// The refusal explained. A part that cannot be worked out (an object that cannot be read again, a rule that fails on what the log says) is left out,
    /// and what remains is the kernel's reason.
    /// </summary>
    /// <param name="refused">The loader's exception, which tells an <c>E2BIG</c> and a log that filled from other refusals.</param>
    /// <param name="log">The verifier's log, which is not empty.</param>
    /// <param name="segments">Where the refused program's instructions came from in the object.</param>
    /// <param name="objectFile">The object the program was loaded from.</param>
    /// <param name="kernelRelease">The release of the kernel that refused it, when known.</param>
    internal static Refusal Explain(BpfException refused, string log, IReadOnlyList<BpfInsnSegment> segments, byte[] objectFile, string? kernelRelease)
    {
        // An object that cannot be read again has no license to name, and is not taken for the compiler's.
        var elf = OrNull(() => ElfReader.Read(objectFile));
        var context = new AdviceContext(segments.Count > 0 ? segments[0].Section : "", elf is null ? null : OrNull(() => LicenseOf(elf)), kernelRelease,
            elf is not null && WrittenByNbpfCompiler(elf));

        var verdict = VerifierLog.Parse(log);

        // E2BIG says the verifier gave up, whatever the log (cut off at the end of its buffer, as a long walk's is) managed to say.
        if (refused is BpfProgramTooLargeException)
            verdict = verdict with { Reason = ["BPF program is too large (the kernel returned E2BIG)", .. verdict.Reason] };

        // 5.15 replaces whatever it refused with ENOSPC when its log fills up, and the log holds the start of the walk, not why it
        // stopped. For a program refused after a log that filled, the likeliest cause is a walk too long to log: a loop.
        else if (refused is BpfVerifierException { Errno: 28 })
            verdict = verdict with { Reason = ["the verifier's log filled up before it said why (ENOSPC): the program was refused after a very long walk", .. verdict.Reason] };
        var advice = OrNull(() => VerifierAdvice.Explain(verdict, context)) ?? VerifierAdvice.Unexplained(verdict.ReasonText);

        var insn = advice.Insn ?? verdict.Insn;
        SourceLine? location = null;
        if (insn is { } at && segments.Count > 0)
        {
            try
            {
                location = new LineMap(objectFile).Find(segments, at);
            }
            catch (Exception)
            {
                // An object whose line info cannot be read says no line.
            }
        }

        return new Refusal(advice.Code, advice.Message, location);
    }

    /// <summary>The release of the kernel this process runs on, or null off Linux.</summary>
    internal static string? RunningRelease() =>
        OperatingSystem.IsLinux() && File.Exists("/proc/sys/kernel/osrelease") ? File.ReadAllText("/proc/sys/kernel/osrelease").Trim() : null;

    private static T? OrNull<T>(Func<T?> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? LicenseOf(IElfObject elf) =>
        elf.FindSection("license") is { } section ? System.Text.Encoding.ASCII.GetString(section.Data).TrimEnd('\0') : null;
}
