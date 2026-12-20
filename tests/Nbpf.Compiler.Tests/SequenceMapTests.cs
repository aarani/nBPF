using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The queue and the stack: values in an order, no keys, pushed and popped by programs and by the host alike.</summary>
public class SequenceMapTests
{
    private const uint Drop = 1, Empty = 0xFFFF;

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static byte[] Frame(byte which = 0, byte value = 0)
    {
        var frame = new byte[64];
        frame[0] = which;
        frame[1] = value;
        return frame;
    }

    [Fact]
    public void The_object_describes_a_queue_and_a_stack_with_values_and_no_keys()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "Sequences");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("map queue: queue<uint, uint>, max_entries 4", output);
        Assert.Contains("map stack: stack<uint, uint>, max_entries 4", output);
    }

    [KernelFact]
    public void A_queue_gives_the_oldest_value_and_a_stack_the_newest_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Sequences"));
        Assert.Equal(BpfMapType.Queue, obj.Maps["queue"].Type);
        Assert.Equal(BpfMapType.Stack, obj.Maps["stack"].Type);
        var push = obj.Programs["Push"];
        var seen = obj.Maps["seen"].AsTyped<uint, uint>();

        foreach (byte value in new byte[] { 10, 20, 30 })
        {
            Assert.Equal(Drop, push.TestRun(Frame(0, value)));
            Assert.Equal(1u, seen[0u]);
            Assert.Equal(1u, seen[1u]);
        }

        // Peeking takes nothing out.
        Assert.Equal(Drop, obj.Programs["Look"].TestRun(Frame()));
        Assert.Equal(10u, seen[4u]);
        Assert.Equal(30u, seen[5u]);
        Assert.Equal(Drop, obj.Programs["Look"].TestRun(Frame()));
        Assert.Equal(10u, seen[4u]);

        var expectedFromQueue = new uint[] { 10, 20, 30, Empty };
        var expectedFromStack = new uint[] { 30, 20, 10, Empty };
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(Drop, obj.Programs["Take"].TestRun(Frame()));
            Assert.Equal(expectedFromQueue[i], seen[2u]);
            Assert.Equal(expectedFromStack[i], seen[3u]);
        }
    }

    [KernelFact]
    public void A_full_queue_refuses_a_value_unless_the_push_may_drop_the_oldest_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Sequences"));
        var push = obj.Programs["Push"];
        var seen = obj.Maps["seen"].AsTyped<uint, uint>();
        var queue = obj.Maps["queue"].AsSequence<uint>();

        for (byte value = 1; value <= 4; value++)
            Assert.Equal(Drop, push.TestRun(Frame(0, value)));

        Assert.Equal(Drop, push.TestRun(Frame(0, 5)));
        Assert.Equal(0u, seen[0u]);                       // refused: it is full
        Assert.True(queue.TryPeek(out var oldest));
        Assert.Equal(1u, oldest);

        Assert.Equal(Drop, push.TestRun(Frame(1, 5)));    // BPF_EXIST: drops the oldest
        Assert.Equal(1u, seen[0u]);
        var taken = new List<uint>();
        while (queue.TryPop(out var value))
            taken.Add(value);
        Assert.Equal(new uint[] { 2, 3, 4, 5 }, taken);
    }

    [KernelFact]
    public void The_host_and_the_programs_push_to_and_take_from_the_same_queue_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Sequences"));
        var queue = obj.Maps["queue"].AsSequence<uint>();
        var stack = obj.Maps["stack"].AsSequence<uint>();
        var seen = obj.Maps["seen"].AsTyped<uint, uint>();

        queue.Push(7);
        queue.Push(8);
        stack.Push(7);
        stack.Push(8);
        Assert.Equal(Drop, obj.Programs["Push"].TestRun(Frame(0, 9)));    // the program adds a third

        Assert.Equal(Drop, obj.Programs["Take"].TestRun(Frame()));
        Assert.Equal(7u, seen[2u]);                                       // the program takes the host's oldest
        Assert.Equal(9u, seen[3u]);

        Assert.True(queue.TryPop(out var next));                          // and the host takes what is next
        Assert.Equal(8u, next);
        Assert.True(stack.TryPop(out var top));
        Assert.Equal(8u, top);

        Assert.Throws<InvalidOperationException>(() => obj.Maps["queue"].AsTyped<uint, uint>());
        Assert.Throws<InvalidOperationException>(() => obj.Maps["seen"].AsSequence<uint>());
    }
}
