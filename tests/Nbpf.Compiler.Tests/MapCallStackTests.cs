using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The stack a map call takes beyond the locals it is given.</summary>
public class MapCallStackTests
{
    [Fact]
    public void A_value_in_a_local_is_not_given_scratch_of_its_own()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".StackValues", StringComparison.Ordinal)));
        var function = Assert.Single(BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics).Functions);

        Assert.Empty(diagnostics);
        Assert.Equal(8, function.Source.TemporaryBytes); // the key
        Assert.Equal(320 + 8, function.FrameBytes);
    }

    [KernelFact]
    public void The_key_scratch_does_not_overlap_the_value()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("StackValues"));

        Assert.Equal(2u, obj.Programs["Store"].TestRun(new byte[64])); // XDP_PASS

        Assert.True(obj.Maps["values"].AsTyped<uint, StackValue>().TryGetValue(0u, out var after));
        Assert.Equal((41ul, 42ul), (after.First, after.Last));
    }
}
