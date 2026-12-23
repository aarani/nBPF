using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The other compiled fixtures in the running kernel: each object must pass the verifier, and each program
/// must do what a plain C# model of it says when BPF_PROG_TEST_RUN feeds it frames. There is no clang
/// oracle for these; the model is the oracle, and the interpreter tests derived the same expectations.
/// </summary>
public class KernelProgramTests
{
    private const uint Drop = 1, Pass = 2, Aborted = 0;

    /// <summary>The kernel refuses test-run input shorter than an Ethernet header; these programs ignore the bytes.</summary>
    private static readonly byte[] Blank = new byte[64];

    private static BpfObject Load(string name) => BpfObject.Load(ObjectWriterTests.WriteObject(name));

    // ------------------------------------------------------------ LookupOrInit

    [Fact]
    public void A_pointer_checked_on_every_way_to_a_join_can_be_used_after_it() => ObjectWriterTests.WriteObject("LookupOrInit");

    [KernelFact]
    public void Looking_up_or_making_an_entry_passes_the_verifier_and_counts()
    {
        using var obj = Load("LookupOrInit");
        for (var run = 0; run < 2; run++)
        {
            Assert.Equal(Drop, obj.Programs["Count"].TestRun(Blank));
            Assert.Equal(Drop, obj.Programs["CountBoth"].TestRun(Blank));
        }

        Assert.Equal(2ul, obj.Maps["counts"].AsTyped<uint, ulong>()[0u]);
        var tally = obj.Maps["tallies"].AsTyped<uint, Fixtures.LookupOrInit.Tally>();
        Assert.Equal((2ul, 4ul), (tally[0u].Packets, tally[0u].Twice));
    }

    // ------------------------------------------------------------ PackedFields

    [KernelFact]
    public void Fields_at_odd_offsets_are_read_correctly_in_the_kernel()
    {
        using var obj = Load("PackedFields");
        var program = obj.Programs["FoldsOddFields"];
        var folded = obj.Maps["folded"].AsTyped<uint, ulong>();

        var random = new Random(31);
        for (var run = 0; run < 200; run++)
        {
            var packet = new byte[random.Next(15, 80)];
            random.NextBytes(packet);

            Assert.Equal(Drop, program.TestRun(packet));

            // The model: a packed struct { byte A; ushort B; uint C; ulong D } at the start of the packet.
            ulong a = packet[0], b = BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(1));
            ulong c = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(3)), d = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(7));
            Assert.Equal((a + (b << 8)) ^ (c * 31 + d), folded[0u]);
        }

        // Shorter than the struct: the program passes and leaves the value alone.
        folded[0u] = 12345;
        Assert.Equal(Pass, program.TestRun(new byte[14]));
        Assert.Equal(12345ul, folded[0u]);
    }

    [KernelTheory]
    [InlineData(0ul, Pass)]
    [InlineData(5ul, Pass)] // old > 5 is false
    [InlineData(6ul, Drop)]
    [InlineData(ulong.MaxValue, Drop)]
    public void A_64_bit_fetch_add_returns_the_old_value_and_adds_in_the_kernel(ulong initial, uint expectedAction)
    {
        using var obj = Load("PackedFields");
        var tally = obj.Maps["tally"].AsTyped<uint, ulong>();
        tally[0u] = initial;

        Assert.Equal(expectedAction, obj.Programs["FetchesTheOldValue"].TestRun(Blank));
        Assert.Equal(unchecked(initial + 3), tally[0u]);
    }

    [KernelTheory]
    [InlineData(0u, 3u)]
    [InlineData(3u, 6u)]
    [InlineData(4u, 7u)]
    [InlineData(0xFFFFFFFEu, 1u)] // wraps at 32 bits
    public void A_32_bit_atomic_works_on_four_bytes_and_wraps_there_in_the_kernel(uint initial, uint expectedFinal)
    {
        using var obj = Load("PackedFields");
        var small = obj.Maps["small"].AsTyped<uint, uint>();
        small[0u] = initial;

        var action = obj.Programs["AddsToAThirtyTwoBitValue"].TestRun(Blank);

        // The program adds 1, then fetch-adds 2, and drops when the value before the second add is above 4.
        Assert.Equal(unchecked(initial + 1) > 4 ? Drop : Pass, action);
        Assert.Equal(expectedFinal, small[0u]);
    }

    [KernelFact]
    public void A_struct_assigned_field_by_field_is_handed_over_whole_in_the_kernel()
    {
        using var obj = Load("PackedFields");

        // Weigh = Source + Port * 3 + Flag = 7 + 240 + 1 = 248, over 100.
        Assert.Equal(Drop, obj.Programs["FillsAStructFieldByField"].TestRun(Blank));
    }

    // ------------------------------------------------------------ Subprograms

    private static uint Mix(uint a, uint b) => (a * 31) ^ (b + 7);

    [KernelFact]
    public void Values_held_across_calls_survive_them_in_the_kernel()
    {
        using var obj = Load("Subprograms");
        var program = obj.Programs["KeepsValuesAcrossCalls"];
        var result = obj.Maps["result"].AsTyped<uint, ulong>();

        var random = new Random(7);
        for (var run = 0; run < 200; run++)
        {
            var packet = new byte[random.Next(15, 60)];
            random.NextBytes(packet);

            Assert.Equal(Drop, program.TestRun(packet));

            uint z = packet[0], y = BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(1));
            var x = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(3));
            var m1 = Mix(x, y);
            var m2 = Mix(m1, z);
            var m3 = Mix(m2, x);
            Assert.Equal((((ulong)m1 << 32) | m2) ^ ((ulong)m3 * 7 + y + z), result[0u]);
        }
    }

    // ------------------------------------------------------------ Helpers

    [KernelFact]
    public void Helper_calls_return_what_the_kernel_says_in_the_kernel()
    {
        using var obj = Load("HelperCalls");
        var program = obj.Programs["Reads"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        // Level 0 is the root of the cgroup hierarchy, which always exists.
        var packet = new byte[64];
        Assert.Equal(Drop, program.TestRun(packet));

        var cpu = seen[0u];
        var mono = seen[1u];
        var boot = seen[2u];
        var jiffies = seen[3u];
        Assert.True(cpu < 1024, $"cpu {cpu:X}: the upper half of a 32-bit result must not leak in");
        Assert.True(mono > 0 && boot >= mono, $"mono {mono}, boot {boot}: the boot clock runs at least as far as the monotonic one read just before it");
        Assert.True(jiffies > 0);
        Assert.Equal(4ul, seen[4u]); // flags 0: bpf_redirect answers XDP_REDIRECT

        // Any other flags are not understood, so the verdict is XDP_ABORTED: the argument got there.
        packet[0] = 200;
        Assert.Equal(Drop, program.TestRun(packet));
        Assert.Equal(0ul, seen[4u]);
        Assert.True(seen[1u] >= mono, "time moves forward between runs");
    }

    // ------------------------------------------------------------ Tail calls

    [KernelFact]
    public void A_tail_call_hands_over_to_the_program_in_the_slot_in_the_kernel()
    {
        using var obj = Load("TailCalls");
        var ran = obj.Maps["ran"].AsTyped<uint, ulong>();
        var next = obj.Maps["next"].AsTyped<uint, int>();
        long[] Counts() => Enumerable.Range(0, 4).Select(i => (long)ran[(uint)i]).ToArray();

        // Nothing in the slots: every tail call fails and the fallback runs.
        Assert.Equal(Pass, obj.Programs["Entry"].TestRun(Blank));
        Assert.Equal([1L, 0, 0, 1], Counts());

        // Entry -> Second -> Third: each counted once, nothing fell through, and the last program's verdict is the result.
        next[1u] = obj.Programs["Second"].Handle.Fd;
        next[2u] = obj.Programs["Third"].Handle.Fd;
        Assert.Equal(Drop, obj.Programs["Entry"].TestRun(Blank));
        Assert.Equal([2L, 1, 1, 1], Counts());

        // Starting in the middle of the chain.
        Assert.Equal(Drop, obj.Programs["Second"].TestRun(Blank));
        Assert.Equal([2L, 2, 2, 1], Counts());

        // A slot taken out again makes the call fail again.
        next.Delete(2u);
        Assert.Equal(Pass, obj.Programs["Entry"].TestRun(Blank));
        Assert.Equal([3L, 3, 2, 2], Counts());
    }

    // ------------------------------------------------------------ Globals

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct DataSection { public uint Counter; public ushort Mixed; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BssSection { public ulong Total; public byte Spare; }

    [KernelFact]
    public void Each_global_section_is_loaded_patched_and_updated_in_the_kernel()
    {
        using var obj = Load("Globals");
        var program = obj.Programs["Count"];
        var data = obj.Maps[".data"].AsTyped<uint, DataSection>();
        var bss = obj.Maps[".bss"].AsTyped<uint, BssSection>();

        // .data starts at its initial values, .bss at zero.
        Assert.Equal((10u, (ushort)7), (data[0u].Counter, data[0u].Mixed));
        Assert.Equal((0ul, (byte)0), (bss[0u].Total, bss[0u].Spare));

        // counter starts at 10 and Threshold is 100: the program drops once the counter is above it.
        Assert.Equal(Pass, program.TestRun(Blank));
        Assert.Equal((11u, (ushort)10), (data[0u].Counter, data[0u].Mixed));
        Assert.Equal((100ul + 0x1122334455667788ul + 3, (byte)1), (bss[0u].Total, bss[0u].Spare));

        Assert.Equal(Pass, program.TestRun(Blank, repeat: 89)); // counter 100: not above
        Assert.Equal(Drop, program.TestRun(Blank));             // 101
        Assert.Equal((101u, (ushort)(7 + 91 * 3)), (data[0u].Counter, data[0u].Mixed));
        Assert.Equal((byte)91, bss[0u].Spare);
    }
}
