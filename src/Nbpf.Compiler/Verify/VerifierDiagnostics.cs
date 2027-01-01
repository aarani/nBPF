using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Verifier;

namespace Nbpf.Compiler.Verify;

/// <summary>
/// Turns the loader's exception for a program the kernel refused into a compiler diagnostic: the verifier's reason,
/// explained, at the C# line it came from (docs/compiler/verifier-messages.md). The rules are <c>Nbpf.Core</c>'s (<see cref="VerifierRefusals"/>),
/// which the loader explains its own exception with.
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

        var refusal = VerifierRefusals.Explain((BpfException)exception, log, segments, objectFile, kernelRelease);
        var location = refusal.Location is { } line ? new SourceLocation(line.File, line.Line, line.Column) : (SourceLocation?)null;
        var where = location is null && program is not null ? $"In program '{program}': " : "";
        return new Diagnostic(DiagnosticSeverity.Error, refusal.Code, where + refusal.Message, location);
    }

    /// <summary>The release of the kernel this process runs on, or null off Linux.</summary>
    internal static string? RunningRelease() => VerifierRefusals.RunningRelease();
}
