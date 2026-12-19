using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The front end is pointed at code it was never meant for: every method of five real
/// assemblies. Nearly all of it is rejected, with a diagnostic. None of it may crash the
/// compiler, and whatever is accepted must be well-formed SSA (the verifier runs on every
/// function the builder returns, and throws on a malformed one).
/// </summary>
public class BuilderRobustnessTests(Xunit.Abstractions.ITestOutputHelper output)
{
    public static TheoryData<string> Assemblies => new(IlCorpus.OraclePaths);

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void Every_method_is_accepted_or_rejected_with_a_diagnostic_and_never_crashes(string path)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(path);

        int accepted = 0, rejected = 0;
        foreach (var method in assembly.Types.SelectMany(t => t.Methods).Where(m => m.Body is not null))
        {
            var diagnostics = new DiagnosticBag();
            IrFunction? function;
            try
            {
                function = new IlToIr(null, diagnostics).BuildFunction(method);
            }
            catch (Exception e)
            {
                Assert.Fail($"{method}: the compiler crashed: {e}");
                return;
            }

            if (function is null)
            {
                Assert.True(diagnostics.HasErrors, $"{method} was rejected without saying why");
                rejected++;
            }
            else
            {
                Assert.Empty(IrVerifier.Verify(function));
                accepted++;
            }
        }

        output.WriteLine($"{Path.GetFileName(path)}: {accepted} accepted, {rejected} rejected");
        Assert.True(accepted + rejected > 0);
        // Not a count to be proud of or ashamed of; it shows the corpus does reach the builder's accept path.
        Assert.True(accepted > 0 || path == IlCorpus.KernelPath || path == IlCorpus.FixturesPath, $"{path}: nothing was accepted ({rejected} rejected)");
    }
}
