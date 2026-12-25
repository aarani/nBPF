using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The verifier refuses a subtraction from a stack pointer, so what is compiled for one has to be something it loads.</summary>
public class KernelStackArithmeticTests
{
    [KernelTheory]
    [InlineData("ByAConstant")]
    [InlineData("ByAVariable")]
    [InlineData("InElements")]
    [InlineData("InACallee")]
    public void Moving_back_in_the_stack_loads_and_finds_what_the_host_finds(string program)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("StackArithmetic"));

        foreach (var frame in BackendStackArithmeticTests.Frames())
            Assert.Equal(BackendStackArithmeticTests.OnTheHost(program, frame), obj.Programs[program].TestRun(frame));
    }
}
