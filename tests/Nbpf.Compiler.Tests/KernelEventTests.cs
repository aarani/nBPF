using Nbpf.Compiler.Fixtures;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Events from compiled programs to the host through a ring buffer, and the configuration the host sets before
/// the object loads (docs/compiler/ring-buffer-events-and-constants.md), on a real kernel: the host's own consumer reads what the program wrote.
/// </summary>
public class KernelEventTests
{
    private const uint Drop = 1, Pass = 2;

    private static byte[] Frame(byte first, byte second)
    {
        var frame = new byte[64];
        frame[0] = first;
        frame[1] = second;
        return frame;
    }

    /// <summary>Everything the ring buffer holds right now, in order. The consumer blocks while it is empty, so it is told to stop after the last one.</summary>
    private static List<PacketEvent> Drain(BpfObject obj, int expected)
    {
        var events = new List<PacketEvent>();
        using var ring = obj.Maps["events"].AsRingBuf<PacketEvent>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        if (expected > 0)
            ring.Consume((scoped ref readonly PacketEvent e) =>
            {
                events.Add(e);
                if (events.Count == expected)
                    stop.Cancel();
            }, stop.Token);
        return events;
    }

    private static string Describe(IEnumerable<PacketEvent> events) =>
        string.Join(", ", events.Select(e => $"(seq {e.Sequence}, tag {e.Tag}, {e.First}, {e.Second})"));

    [KernelFact]
    public void An_event_is_a_struct_the_host_can_read_back_whole()
    {
        Assert.Equal(8, System.Runtime.CompilerServices.Unsafe.SizeOf<PacketEvent>());
    }

    [KernelFact]
    public void Without_constants_every_frame_makes_an_event_with_the_compiled_in_tag()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Events"));

        Assert.Equal(Drop, obj.Programs["Copies"].TestRun(Frame(5, 1)));
        Assert.Equal(Drop, obj.Programs["Reserves"].TestRun(Frame(6, 2)));

        var events = Drain(obj, 2);
        Assert.Equal(
            [new PacketEvent { Sequence = 1, Tag = 7, First = 5, Second = 1 }, new PacketEvent { Sequence = 2, Tag = 7, First = 6, Second = 2 }],
            events);
    }

    [KernelFact]
    public void The_host_sets_the_constants_before_the_verifier_sees_the_program()
    {
        var constants = new Dictionary<string, long> { ["MinFirst"] = 10, ["Tag"] = 300 };
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Events"), new BpfLoadOptions { Constants = constants });

        // Both programs look at `first < MinFirst`: a frame under it makes no event (sent back by Discard in one of them).
        Assert.Equal(Pass, obj.Programs["Copies"].TestRun(Frame(5, 1)));    // seq 1, filtered
        Assert.Equal(Drop, obj.Programs["Copies"].TestRun(Frame(20, 2)));   // seq 2
        Assert.Equal(Pass, obj.Programs["Reserves"].TestRun(Frame(5, 3)));  // seq 3, reserved and discarded
        Assert.Equal(Drop, obj.Programs["Reserves"].TestRun(Frame(40, 4))); // seq 4
        Assert.Equal(Drop, obj.Programs["Copies"].TestRun(Frame(30, 5)));   // seq 5

        var events = Drain(obj, 3);
        Assert.True(
            events.SequenceEqual([
                new PacketEvent { Sequence = 2, Tag = 300, First = 20, Second = 2 },
                new PacketEvent { Sequence = 4, Tag = 300, First = 40, Second = 4 },
                new PacketEvent { Sequence = 5, Tag = 300, First = 30, Second = 5 },
            ]),
            Describe(events));

        // The counter is ordinary global data: all five frames were looked at, filtered or not.
        Assert.Equal(5ul, obj.Maps[".bss"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelFact]
    public void The_constants_are_read_only_after_load()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Events"), new BpfLoadOptions { Constants = new Dictionary<string, long> { ["Tag"] = 9 } });

        // The kernel froze .rodata, so the host cannot change it behind the verifier's back.
        var rodata = obj.Maps[".rodata"];
        Assert.ThrowsAny<BpfException>(() => rodata.AsTyped<uint, uint>().Update(0u, 10u)); // MinFirst at 0, Tag at 2: four bytes
    }

    [KernelFact]
    public void A_constant_that_is_not_a_read_only_global_is_refused()
    {
        var bytes = ObjectWriterTests.WriteObject("Events");

        var unknown = Assert.Throws<ArgumentException>(() => BpfObject.Load(bytes, new BpfLoadOptions { Constants = new Dictionary<string, long> { ["Nope"] = 1 } }));
        Assert.Contains("no read-only global named 'Nope'", unknown.Message);

        // `seen` is writable global data, not a constant.
        Assert.Throws<ArgumentException>(() => BpfObject.Load(bytes, new BpfLoadOptions { Constants = new Dictionary<string, long> { ["seen"] = 1 } }));
    }

    [KernelTheory]
    [InlineData("Tag", 70000)]    // two bytes
    [InlineData("Tag", -40000)]
    [InlineData("MinFirst", 300)] // one byte
    public void A_value_that_does_not_fit_the_global_is_refused(string name, long value)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            BpfObject.Load(ObjectWriterTests.WriteObject("Events"), new BpfLoadOptions { Constants = new Dictionary<string, long> { [name] = value } }));
        Assert.Contains("does not fit", error.Message);
    }

    [KernelFact]
    public void A_ring_buffer_view_is_only_for_a_ring_buffer()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("Events"));
        Assert.Throws<InvalidOperationException>(() => obj.Maps[".bss"].AsRingBuf<PacketEvent>());
    }
}
