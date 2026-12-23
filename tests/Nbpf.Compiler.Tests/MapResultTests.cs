using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>A map's <c>Update</c> and <c>Delete</c> answer whether they worked.</summary>
public class MapResultTests
{
    private const uint Drop = 1;

    private static byte[] Frame(byte key, byte which = 0)
    {
        var frame = new byte[64];
        frame[0] = key;
        frame[1] = which;
        return frame;
    }

    [Fact]
    public void An_answer_that_is_used_is_compared_and_an_ignored_one_costs_nothing()
    {
        Assert.NotEmpty(ObjectWriterTests.WriteObject("MapResults"));

        var output = new StringWriter();
        Assert.Equal(0, Cli.Run(["asm", IlCorpus.FixturesPath, "--type", "MapResults"], output, new StringWriter()));
        var forget = output.ToString()[output.ToString().IndexOf("MapResults.Forget:", StringComparison.Ordinal)..];
        Assert.Contains("call", forget);
        Assert.DoesNotContain("if ", forget);
    }

    [KernelFact]
    public void Update_and_Delete_answer_whether_they_worked_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapResults"));
        var seen = obj.Maps["seen"].AsTyped<uint, uint>();

        uint Run(string program, byte key, byte which = 0)
        {
            Assert.Equal(Drop, obj.Programs[program].TestRun(Frame(key, which)));
            return seen[0u];
        }

        Assert.Equal(0u, Run("Remove", 7));      // there is no such key
        Assert.Equal(1u, Run("Insert", 7, 1));   // created
        Assert.Equal(0u, Run("Insert", 7, 1));   // NoExist, and it exists
        Assert.Equal(1u, Run("Insert", 7));      // replaced
        Assert.Equal(0u, Run("Insert", 8));      // the map is full
        Assert.Equal(1u, Run("Remove", 7));
        Assert.Equal(0u, Run("Remove", 7));
    }
}
