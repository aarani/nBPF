using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Core;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The ring buffer reference check against the verifier itself: what it accepts has to load and what it reports has to be refused.</summary>
public class KernelRecordReferenceTests
{
    /// <summary>Compiles one program of the negative fixture <c>RingBufferMisuse</c>, whatever the analysis says of it.</summary>
    private static byte[] Compile(string program, out DiagnosticBag diagnostics)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location);
        diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith(".RingBufferMisuse", StringComparison.Ordinal)));
        model.Programs.RemoveAll(p => p.Method.Name != program);
        Assert.Single(model.Programs);
        var module = new IlToIr(model, diagnostics).BuildModule();
        return ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics)!;
    }

    [KernelTheory]
    [InlineData("SubmitsOnEveryPath")]
    [InlineData("DiscardsWhereItIsNotNull")]
    [InlineData("ReservesAgainWhenFull")]
    [InlineData("KeepsTheNewestRecord")]
    [InlineData("OneRecordPerIteration")]
    public void The_verifier_accepts_what_the_analysis_accepts(string program)
    {
        var bytes = Compile(program, out var diagnostics);
        Assert.Empty(diagnostics);

        using var obj = BpfObject.Load(bytes);
        obj.Programs[program].TestRun(new byte[64]);
    }

    [KernelTheory]
    [InlineData("NeverReleased")]
    [InlineData("ReleasedOnlyOnOnePath")]
    [InlineData("ReturnsForAnotherReasonOrNull")]
    [InlineData("NullOrAnotherReason")]
    [InlineData("ReleasesOneOfTwo")]
    public void The_verifier_refuses_what_the_analysis_reports(string program)
    {
        var bytes = Compile(program, out var diagnostics);
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticCodes.UnreleasedRecord, d.Code));
        Assert.NotEmpty(diagnostics);

        Assert.Throws<BpfVerifierException>(() => BpfObject.Load(bytes).Dispose());
    }
}
