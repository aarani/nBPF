using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Stack pointers moved backwards, run on the interpreter against the host running the same method.</summary>
public class BackendStackArithmeticTests
{
    private static readonly Lazy<Dictionary<string, BpfCode>> Compiled = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".StackArithmetic", StringComparison.Ordinal)));
        var compiled = BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics);
        Assert.Empty(diagnostics);
        return compiled.Functions.ToDictionary(f => f.Name, Programs.FromCompiled);
    });

    /// <summary>Frames that move each program back by each distance it can.</summary>
    internal static IEnumerable<byte[]> Frames() => Enumerable.Range(0, 4).Select(back =>
    {
        var frame = new byte[14];
        frame[0] = (byte)back;
        return frame;
    });

    internal static uint OnTheHost(string program, byte[] frame) =>
        (uint)typeof(StackArithmetic).GetMethod(program)!.CreateDelegate<Func<XdpContext, XdpAction>>()(new XdpContext(frame));

    [Theory]
    [InlineData("ByAConstant")]
    [InlineData("ByAVariable")]
    [InlineData("InElements")]
    [InlineData("InACallee")]
    public void Moving_back_finds_what_the_host_finds(string program)
    {
        var environment = new XdpEnvironment();

        foreach (var frame in Frames())
            Assert.Equal(OnTheHost(program, frame), (uint)environment.Run(Compiled.Value["StackArithmetic." + program], frame, Compiled.Value));
    }
}
