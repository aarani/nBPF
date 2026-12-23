using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A failed <c>TryRead</c> sets its out value to <c>default</c>, run on the interpreter.</summary>
public class BackendFailedReadTests
{
    private static readonly Lazy<Dictionary<string, BpfCode>> Compiled = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".FailedReads", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        return compiled.Functions.ToDictionary(f => f.Name, Programs.FromCompiled);
    });

    [Theory]
    [InlineData("OverAnAssignedLocal")]
    [InlineData("IntoANewLocal")]
    [InlineData("IntoAStruct")]
    [InlineData("IntoAField")]
    [InlineData("IntoAMapValue")]
    public void A_failed_read_writes_default_to_the_destination(string program)
    {
        var environment = new XdpEnvironment();
        var map = environment.AddMap("kept", keySize: 4, valueSize: 15, maxEntries: 1);

        Assert.Equal(1, environment.Run(Compiled.Value["FailedReads." + program], new byte[14]));
        Assert.All(map.Bytes(0).ToArray(), b => Assert.Equal(0, b));
    }
}
