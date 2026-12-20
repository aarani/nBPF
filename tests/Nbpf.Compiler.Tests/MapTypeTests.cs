using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The other maps a program indexes by key: per-CPU arrays and hashes, and LRU hashes, in the compiled object and in a real kernel.</summary>
public class MapTypeTests
{
    private const uint Drop = 1;

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static byte[] Frame(byte key)
    {
        var frame = new byte[64];
        frame[0] = key;
        return frame;
    }

    [Fact]
    public void The_object_describes_each_map_with_its_kernel_type()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "MapTypes");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("map perCpuArray: percpuarray<uint, ulong>, max_entries 4", output);
        Assert.Contains("map plain: hash<uint, ulong>, max_entries 4", output);
        Assert.Contains("map lru: lruhash<uint, ulong>, max_entries 4", output);
        Assert.Contains("map perCpuHash: percpuhash<uint, ulong>, max_entries 8", output);
        Assert.Contains("map lruPerCpu: lrupercpuhash<uint, ulong>, max_entries 4", output);
    }

    [KernelFact]
    public void The_maps_have_the_types_the_program_declared_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapTypes"));

        Assert.Equal(BpfMapType.PerCpuArray, obj.Maps["perCpuArray"].Type);
        Assert.Equal(BpfMapType.Hash, obj.Maps["plain"].Type);
        Assert.Equal(BpfMapType.LruHash, obj.Maps["lru"].Type);
        Assert.Equal(BpfMapType.PerCpuHash, obj.Maps["perCpuHash"].Type);
        Assert.Equal(BpfMapType.LruPerCpuHash, obj.Maps["lruPerCpu"].Type);
    }

    [KernelFact]
    public void A_per_CPU_counter_adds_up_over_the_CPUs_the_program_ran_on_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapTypes"));
        var program = obj.Programs["Count"];

        const int Packets = 50;
        for (var i = 0; i < Packets; i++)
            Assert.Equal(Drop, program.TestRun(Frame(3)));

        var array = obj.Maps["perCpuArray"].AsPerCpu<uint, ulong>();
        Assert.True(array.CpuCount >= 1);
        var copies = array[0u];
        Assert.Equal(array.CpuCount, copies.Length);
        Assert.Equal((ulong)Packets, copies.Aggregate(0ul, (sum, c) => sum + c));

        // A hash map's key had a 1 stored on its first packet, by the CPU that ran it, and 1 added by every other.
        Assert.Equal((ulong)Packets, obj.Maps["perCpuHash"].AsPerCpu<uint, ulong>()[3u].Aggregate(0ul, (sum, c) => sum + c));
        Assert.Equal((ulong)Packets, obj.Maps["lruPerCpu"].AsPerCpu<uint, ulong>()[3u].Aggregate(0ul, (sum, c) => sum + c));
    }

    [KernelFact]
    public void The_host_sets_every_CPUs_copy_and_the_program_adds_to_its_own_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapTypes"));
        var array = obj.Maps["perCpuArray"].AsPerCpu<uint, ulong>();

        array.UpdateAll(0, 100);
        Assert.All(array[0u], copy => Assert.Equal(100ul, copy));

        Assert.Equal(Drop, obj.Programs["Count"].TestRun(Frame(1)));

        Assert.Equal(100ul * (ulong)array.CpuCount + 1, array[0u].Aggregate(0ul, (sum, c) => sum + c));

        // One value for each CPU, in CPU order.
        var values = Enumerable.Range(0, array.CpuCount).Select(cpu => (ulong)cpu).ToArray();
        array.Update(0, values);
        Assert.Equal(values, array[0u]);
        Assert.Throws<ArgumentException>(() => array.Update(0, new ulong[array.CpuCount + 1]));
    }

    [KernelFact]
    public void An_LRU_hash_makes_room_where_a_plain_hash_refuses_a_new_key_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapTypes"));
        var program = obj.Programs["Count"];

        // Twenty different keys through maps that hold four.
        for (byte key = 1; key <= 20; key++)
            Assert.Equal(Drop, program.TestRun(Frame(key)));

        var plain = obj.Maps["plain"].AsTyped<uint, ulong>();
        var lru = obj.Maps["lru"].AsTyped<uint, ulong>();

        Assert.Equal(4, plain.Enumerate().Count());
        Assert.False(plain.TryGetValue(20, out _));  // the plain hash was full from the fourth key on

        Assert.True(lru.Enumerate().Count() <= 4);
        Assert.True(lru.TryGetValue(20, out _));     // the newest key is in the LRU map
    }

    [KernelFact]
    public void A_view_that_would_not_hold_a_per_CPU_values_is_refused_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("MapTypes"));

        // A per-CPU lookup writes a copy for every CPU: a single value's buffer would be overrun.
        Assert.Throws<InvalidOperationException>(() => obj.Maps["perCpuArray"].AsTyped<uint, ulong>());
        Assert.Throws<InvalidOperationException>(() => obj.Maps["plain"].AsPerCpu<uint, ulong>());
        Assert.Throws<ArgumentException>(() => obj.Maps["perCpuHash"].AsPerCpu<uint, uint>());
    }
}
