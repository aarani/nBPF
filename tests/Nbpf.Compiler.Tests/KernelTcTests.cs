using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The second program type, a traffic control classifier (<c>[Tc]</c>, section <c>tc</c>): its context is a <c>struct __sk_buff *</c>, whose data and data_end
/// are at offsets 76 and 80 where an XDP program's are at 0 and 4, and it returns a <c>TC_ACT_*</c> value.
/// </summary>
public class KernelTcTests
{
    private const uint Ok = 0, Shot = 2;

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void The_packet_is_read_from_the_sk_buffs_data_and_data_end_and_the_section_is_tc()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "TcClassifier", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("*(u32 *)(r6 + 0x4c)", output); // __sk_buff.data, offset 76
        Assert.Contains("*(u32 *)(r6 + 0x50)", output); // __sk_buff.data_end, offset 80
        var (_, ir, _) = Run("ir", IlCorpus.FixturesPath, "--type", "TcClassifier");
        Assert.Contains("[tc, section tc]", ir);
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls)]
    public void The_kernel_accepts_the_object_and_the_program_returns_the_action_for_each_packet()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcClassifier"));
        var program = obj.Programs["Classify"];
        Assert.Equal("tc", program.SectionName);
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        var frame = new byte[64];
        Assert.Equal(Ok, program.TestRun(frame));
        frame[0] = 0xFF;
        Assert.Equal(Shot, program.TestRun(frame));
        frame[0] = 0x01;
        Assert.Equal(Ok, program.TestRun(frame));
        Assert.Equal(3ul, seen[0u]);
    }
}
