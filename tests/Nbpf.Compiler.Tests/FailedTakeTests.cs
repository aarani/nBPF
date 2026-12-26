using System.Buffers.Binary;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A failed <c>Pop</c> or <c>Peek</c> sets its out value to <c>default</c>, whether or not the kernel wrote anything there.</summary>
public class FailedTakeTests
{
    private const long Drop = 1, Pass = 2;

    /// <summary><c>-EBUSY</c>, which the queue and stack give from 6.6 when their lock cannot be had, without writing to the value.</summary>
    private const ulong Busy = unchecked((ulong)-16L);

    private static readonly Lazy<Dictionary<string, BpfCode>> Compiled = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".FailedTakes", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        return compiled.Functions.ToDictionary(f => f.Name, Programs.FromCompiled);
    });

    /// <summary>An environment whose pops and peeks all answer <paramref name="result"/> and write nothing.</summary>
    private static XdpEnvironment Environment(ulong result)
    {
        var environment = new XdpEnvironment();
        environment.AddMap("queue", keySize: 4, valueSize: 4, maxEntries: 4);
        environment.AddMap("stack", keySize: 4, valueSize: 15, maxEntries: 4);
        environment.AddMap("kept", keySize: 4, valueSize: 4, maxEntries: 1);
        environment.ScalarHelpers[HelperTable.FindByKernelName("bpf_map_pop_elem")!.Id] = _ => result;
        environment.ScalarHelpers[HelperTable.FindByKernelName("bpf_map_peek_elem")!.Id] = _ => result;
        return environment;
    }

    [Theory]
    [InlineData("OverAnAssignedLocal")]
    [InlineData("IntoAStruct")]
    [InlineData("IntoAField")]
    [InlineData("IntoAMapValue")]
    [InlineData("Drain")]
    public void A_failed_take_writes_default_to_the_destination(string program)
    {
        Assert.Equal(Drop, Environment(Busy).Run(Compiled.Value["FailedTakes." + program], new byte[14]));
    }

    [Theory]
    [InlineData("OverAnAssignedLocal")]
    [InlineData("IntoAStruct")]
    [InlineData("IntoAField")]
    [InlineData("IntoAMapValue")]
    public void A_take_that_works_keeps_what_the_kernel_put_there(string program)
    {
        // The helper here writes nothing, so what was there stands for what a successful one copies.
        Assert.Equal(Pass, Environment(0).Run(Compiled.Value["FailedTakes." + program], new byte[14]));
    }

    [KernelFact]
    public void Every_destination_is_accepted_and_is_default_when_there_is_nothing_to_take_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("FailedTakes"));
        foreach (var program in new[] { "OverAnAssignedLocal", "IntoAStruct", "IntoAField", "IntoAMapValue", "AcrossAPop", "Drain" })
            Assert.Equal((uint)Drop, obj.Programs[program].TestRun(new byte[64]));
    }
}
