using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A compiled <c>[Xdp(Frags = true)]</c> program on a packet larger than a page (Linux 5.18).</summary>
public class KernelXdpFragsTests
{
    [KernelFact(MinKernel = "5.18")]
    public void A_frags_program_reaches_the_whole_packet()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("XdpFragsLength"));
        var program = obj.Programs["Measure"];
        Assert.Equal("xdp.frags", program.SectionName);

        var packet = new byte[9000];
        packet[^1] = 0x5A;
        program.TestRun(packet);

        Assert.Equal(9000ul, obj.Global<ulong>("Length").Value);
        Assert.InRange(obj.Global<ulong>("FirstLength").Value, 1ul, 4096ul);
        Assert.Equal((byte)0x5A, obj.Global<byte>("Last").Value);
    }
}
