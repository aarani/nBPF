using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;

namespace Nbpf.Compiler.Verify;

/// <summary>
/// Turns the loader's exception for a program the kernel refused into a compiler diagnostic: the verifier's reason,
/// explained, at the C# line it came from (docs/compiler/verifier-messages.md). The loader says which program was refused and how its
/// instructions were put together; the log says which instruction and why; the object's own line info says which line.
/// </summary>
internal static class VerifierDiagnostics
{
    /// <summary>The diagnostic for a refused program, or null when the exception is not a refusal (a missing file, a kernel without BPF).</summary>
    internal static Diagnostic? Translate(Exception exception, byte[] objectFile, string? kernelRelease = null)
    {
        var (log, program, segments) = exception switch
        {
            BpfVerifierException e => (e.VerifierLog, e.ProgramName, e.Segments),
            BpfFeatureUnsupportedException { VerifierLog.Length: > 0 } e => (e.VerifierLog, e.ProgramName, e.Segments),
            BpfProgramTooLargeException { VerifierLog.Length: > 0 } e => (e.VerifierLog, e.ProgramName, e.Segments),
            _ => ("", null, (IReadOnlyList<BpfInsnSegment>)[]),
        };
        if (log.Length == 0)
            return null;

        var elf = ElfReader.Read(objectFile);
        var license = elf.FindSection("license") is { } section ? System.Text.Encoding.ASCII.GetString(section.Data).TrimEnd('\0') : null;
        var context = new AdviceContext(segments.Count > 0 ? segments[0].Section : "", license, kernelRelease);

        var verdict = VerifierLog.Parse(log);

        // E2BIG says the verifier gave up, whatever the log (cut off at the end of its buffer, as a long walk's is) managed to say.
        if (exception is BpfProgramTooLargeException)
            verdict = verdict with { Reason = ["BPF program is too large (the kernel returned E2BIG)", .. verdict.Reason] };

        // 5.15 replaces whatever it refused with ENOSPC when its log fills up, and the log holds the start of the walk, not why it
        // stopped. For a program refused after a log that filled, the likeliest cause is a walk too long to log: a loop.
        else if (exception is BpfVerifierException { Errno: 28 })
            verdict = verdict with { Reason = ["the verifier's log filled up before it said why (ENOSPC): the program was refused after a very long walk", .. verdict.Reason] };
        var advice = VerifierAdvice.Explain(verdict, context);

        var insn = advice.Insn ?? verdict.Insn;
        var location = insn is { } at && segments.Count > 0 ? new LineMap(objectFile).Find(segments, at) : null;
        var where = location is null && program is not null ? $"In program '{program}': " : "";
        return new Diagnostic(DiagnosticSeverity.Error, advice.Code, where + advice.Message, location);
    }

    /// <summary>The release of the kernel this process runs on, or null off Linux.</summary>
    internal static string? RunningRelease() =>
        OperatingSystem.IsLinux() && File.Exists("/proc/sys/kernel/osrelease") ? File.ReadAllText("/proc/sys/kernel/osrelease").Trim() : null;
}
