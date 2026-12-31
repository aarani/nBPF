using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Helpers that take a buffer on the stack and its size (<c>bpf_csum_diff</c>, <c>bpf_get_current_comm</c>): the size the compiler passes is the
/// buffer type's, the helper id is the table's, and the kernel's answer is what a plain C# model of the checksum, or the thread's own name, says.
/// </summary>
public class KernelStackBufferTests
{
    private const uint Drop = 1;

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void The_checksum_helper_is_called_with_the_size_of_each_buffer_and_the_seed()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "StackBufferHelpers", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        // One buffer: (NULL, 0, buffer, 8, seed). Two: (from, 4, to, 4, seed). Helper 28 both times.
        Assert.Equal(2, output.Split('\n').Count(l => l.Contains("call 0x1c")));
        Assert.Contains("r1 = 0x0", output);
        Assert.Contains("r4 = 0x8", output);
        Assert.Contains("r5 = 0x1234", output);
        Assert.Contains("r2 = 0x4", output);
        Assert.Contains("r4 = 0x4", output);
    }

    [Fact]
    public void The_name_helper_is_called_with_the_size_of_the_buffer()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "CurrentComm", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Single(output.Split('\n'), l => l.Contains("call 0x10"));
        Assert.Contains("r2 = 0x10", output);
    }

    /// <summary>The 32-bit sum folded to 16 bits, the form an Internet checksum has; 0 and 0xffff are the same value in ones' complement.</summary>
    private static uint Fold(ulong sum)
    {
        while (sum >> 16 != 0)
            sum = (sum & 0xffff) + (sum >> 16);
        return sum == 0xffff ? 0 : (uint)sum;
    }

    private static ulong Words(ReadOnlySpan<byte> bytes)
    {
        ulong sum = 0;
        for (var i = 0; i < bytes.Length; i += 2)
            sum += BinaryPrimitives.ReadUInt16LittleEndian(bytes[i..]);
        return sum;
    }

    [KernelFact]
    public void The_checksum_of_a_stack_buffer_and_the_update_from_one_word_to_another_are_what_the_model_says_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("StackBufferHelpers"));
        var program = obj.Programs["Checksums"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        var random = new Random(41);
        for (var run = 0; run < 100; run++)
        {
            var packet = new byte[random.Next(14, 80)];
            random.NextBytes(packet);
            Assert.Equal(Drop, program.TestRun(packet));

            var sum = Fold((seen[0u] & 0xffff_ffff));
            Assert.Equal(Fold(Words(packet.AsSpan(0, 8)) + 0x1234), sum);

            // The first word replaced by the second: the second's sum plus the complement of the first's.
            var from = Fold(Words(packet.AsSpan(0, 4)));
            var to = Fold(Words(packet.AsSpan(4, 4)));
            Assert.Equal(Fold(to + (~from & 0xffffu)), Fold(seen[1u] & 0xffff_ffff));
        }
    }

    [DllImport("libc")]
    private static extern int getpgid(int pid);

    /// <summary>Above any pid_max, so that getpgid of it only fails: the argument that marks this test's calls, the ones <c>CurrentComm</c> counts.</summary>
    private const int MarkerPid = 0x6E425068;

    /// <summary>This thread's <c>comm</c> as the two little-endian 64-bit words the program reads back: its bytes, then zeros to 16.</summary>
    private static (long Low, long High) ThreadComm()
    {
        var name = File.ReadAllBytes("/proc/thread-self/comm").TakeWhile(b => b != (byte)'\n').Take(15).ToArray();
        var padded = new byte[16];
        name.CopyTo(padded, 0);
        return (BitConverter.ToInt64(padded, 0), BitConverter.ToInt64(padded, 8));
    }

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void The_name_the_helper_writes_is_the_threads_own_in_the_kernel()
    {
        var (low, high) = ThreadComm();
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("CurrentComm"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = low, ["ExpectedHigh"] = high, ["MarkerPid"] = MarkerPid } });
        using var attachment = obj.Programs["Run"].AttachTracepoint();

        const int Calls = 5;
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var program = obj.Programs["Run"];
        ProbeRuns.Count(
            () =>
            {
                for (var i = 0; i < Calls; i++)
                    getpgid(MarkerPid);
            },
            ProbeCount.Exactly(program, "calls", () => counts[0u], Calls),
            ProbeCount.Exactly(program, "calls from a thread named like this one", () => counts[2u], Calls));

        var calls = counts[0u];
        // Only this thread's marked calls are counted. The helper answered 0 each time, and wrote this thread's name each time.
        Assert.True(calls >= Calls, $"the program counted {calls} calls, this thread made {Calls}");
        Assert.Equal(calls, counts[1u]);
        Assert.Equal(calls, counts[2u]);
    }
}
