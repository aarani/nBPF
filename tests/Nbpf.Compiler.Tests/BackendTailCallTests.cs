using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The compiled tail calls, on the interpreter: what is passed to <c>bpf_tail_call</c>, and the code after it
/// that runs when the call fails. A successful tail call replaces the program, which the interpreter does not
/// model; the kernel tests (<see cref="KernelProgramTests"/>) cover that.
/// </summary>
public class BackendTailCallTests
{
    private const long Drop = 1, Pass = 2;
    private const ulong ContextBase = 0x2000_0000; // the interpreter's XdpEnvironment context address

    private static readonly Lazy<Dictionary<string, BpfCode>> Functions = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("TailCalls", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        return compiled.Functions.ToDictionary(f => f.Name, Programs.FromCompiled);
    });

    private static XdpEnvironment Environment(List<ulong[]> calls, long result)
    {
        var environment = new XdpEnvironment();
        environment.AddMap("next", 4, 4, 4);
        environment.AddMap("ran", 4, 8, 4);
        environment.ScalarHelpers[12] = args => { calls.Add([.. args]); return unchecked((ulong)result); };
        return environment;
    }

    [Fact]
    public void The_tail_call_gets_the_context_the_map_and_the_slot()
    {
        var calls = new List<ulong[]>();
        var environment = Environment(calls, -2); // -ENOENT: the slot is empty
        var next = environment.Map("next");

        Assert.Equal(Pass, environment.Run(Functions.Value["TailCalls.Entry"], new byte[64], Functions.Value));

        var call = Assert.Single(calls);
        Assert.Equal(ContextBase, call[0]);   // the original context pointer, as the verifier insists
        Assert.Equal(next.Handle, call[1]);   // the program array
        Assert.Equal(1ul, call[2]);           // the slot Entry names
    }

    [Fact]
    public void When_the_tail_call_fails_the_program_carries_on_with_its_fallback()
    {
        var environment = Environment([], -2);

        Assert.Equal(Pass, environment.Run(Functions.Value["TailCalls.Entry"], new byte[64], Functions.Value));

        // Entry counted itself in slot 0 before jumping, then the fallback in slot 3.
        Assert.Equal([1ul, 0ul, 0ul, 1ul], Enumerable.Range(0, 4).Select(i => environment.Map("ran").Value(i)));
    }

    [Fact]
    public void The_second_program_names_the_next_slot()
    {
        var calls = new List<ulong[]>();
        var environment = Environment(calls, -2);

        Assert.Equal(Pass, environment.Run(Functions.Value["TailCalls.Second"], new byte[64], Functions.Value));
        Assert.Equal(2ul, Assert.Single(calls)[2]);
        Assert.Equal([0ul, 1ul, 0ul, 1ul], Enumerable.Range(0, 4).Select(i => environment.Map("ran").Value(i)));
    }

    [Fact]
    public void The_last_program_in_the_chain_does_not_jump()
    {
        var calls = new List<ulong[]>();
        var environment = Environment(calls, -2);

        Assert.Equal(Drop, environment.Run(Functions.Value["TailCalls.Third"], new byte[64], Functions.Value));
        Assert.Empty(calls);
        Assert.Equal(1ul, environment.Map("ran").Value(2));
    }
}
