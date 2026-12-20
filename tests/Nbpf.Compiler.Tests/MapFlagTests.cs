using Nbpf.Compiler.Fixtures;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The flags of a map update and of a ring buffer's output, taken from the program, in a real kernel.</summary>
public class MapFlagTests
{
    private const uint Drop = 1;

    private static byte[] Frame(byte which, byte value)
    {
        var frame = new byte[64];
        frame[0] = which;
        frame[1] = value;
        return frame;
    }

    [KernelFact]
    public void An_update_that_must_create_or_must_replace_does_only_that_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapFlags"));
        var store = obj.Programs["Store"];
        var table = obj.Maps["table"].AsTyped<uint, ulong>();

        Assert.Equal(Drop, store.TestRun(Frame(2, 5)));            // Exist: there is no key 7 to replace
        Assert.False(table.TryGetValue(7, out _));

        Assert.Equal(Drop, store.TestRun(Frame(1, 6)));            // NoExist: creates it
        Assert.Equal(6ul, table[7u]);

        Assert.Equal(Drop, store.TestRun(Frame(1, 7)));            // NoExist: it exists now, so this one does nothing
        Assert.Equal(6ul, table[7u]);

        Assert.Equal(Drop, store.TestRun(Frame(2, 8)));            // Exist: replaces it
        Assert.Equal(8ul, table[7u]);

        Assert.Equal(Drop, store.TestRun(Frame(0, 9)));            // Any: replaces it
        Assert.Equal(9ul, table[7u]);
    }

    [KernelFact]
    public void A_ring_buffer_flag_is_passed_and_a_bit_the_kernel_does_not_define_loses_the_event_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapFlags"));
        var emit = obj.Programs["Emit"];

        foreach (byte which in new byte[] { 0, 1, 2, 3 })
            Assert.Equal(Drop, emit.TestRun(Frame(which, 0)));

        var selectors = new List<uint>();
        using var ring = obj.Maps["events"].AsRingBuf<FlagEvent>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        ring.Consume((scoped ref readonly FlagEvent e) =>
        {
            selectors.Add(e.Selector);
            if (selectors.Count == 3)
                stop.Cancel();
        }, stop.Token);

        // The three sends the kernel accepts, in order; the fourth, with a flag it does not define, is refused and never arrives.
        Assert.Equal([0u, 1u, 2u], selectors);
    }
}
