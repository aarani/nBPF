using System.Runtime.InteropServices;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The batch operations of the maps that have them, against the running kernel. Every test runs twice: with the batch commands where the kernel has them, and with
/// <c>keyByKey</c>, which tells the map the kernel has none, so that the per-key path gives the same on every kernel. 100 elements in buffers of 16 or fewer, so
/// that every read and write takes more than one batch.
/// </summary>
public class MapBatchTests
{
    private const int ENOENT = 2, E2BIG = 7, EINVAL = 22, EEXIST = 17, ENOSPC = 28, EPERM = 1;

    private const int Entries = 100;

    /// <summary>The running kernel, but for having no batch commands.</summary>
    private sealed class WithoutBatch : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => KernelFeatures.Running.HasMapType(type);

        public bool HasProgramType(BpfProgType type) => KernelFeatures.Running.HasProgramType(type);

        public bool HasHelper(BpfProgType programType, int helperId) => KernelFeatures.Running.HasHelper(programType, helperId);

        public bool HasMapBatchOperations => false;
    }

    private static IKernelFeatures Features(bool keyByKey) => keyByKey ? new WithoutBatch() : KernelFeatures.Running;

    private static BpfMap<uint, ulong> Hash(bool keyByKey, BpfMapType type = BpfMapType.Hash, uint maxEntries = 4096)
    {
        var map = BpfMap<uint, ulong>.Create(type, maxEntries);
        map.Features = Features(keyByKey);
        return map;
    }

    private static Dictionary<uint, ulong> Numbers(int count = Entries) => Enumerable.Range(0, count).ToDictionary(i => (uint)i, i => (ulong)i * 1000 + 7);

    /// <summary>Reads to the end with the span-based core, into buffers of <paramref name="size"/>.</summary>
    private static List<KeyValuePair<uint, ulong>> Drain(BpfMap<uint, ulong> map, int size, bool delete, out BpfBatchCursor cursor)
    {
        cursor = new BpfBatchCursor();
        var keys = new uint[size];
        var values = new ulong[size];
        var all = new List<KeyValuePair<uint, ulong>>();
        while (!cursor.IsComplete)
        {
            var count = delete ? map.LookupAndDeleteBatch(cursor, keys, values) : map.LookupBatch(cursor, keys, values);
            Assert.InRange(count, 0, size);
            for (var i = 0; i < count; i++)
                all.Add(new(keys[i], values[i]));
        }

        Assert.Equal(0, delete ? map.LookupAndDeleteBatch(cursor, keys, values) : map.LookupBatch(cursor, keys, values));
        return all;
    }

    private static void AssertSame<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> expected, IReadOnlyCollection<KeyValuePair<TKey, TValue>> actual) where TKey : notnull
    {
        Assert.Equal(expected.Count, actual.Count); // no element twice
        var seen = actual.ToDictionary(p => p.Key, p => p.Value);
        foreach (var (key, value) in expected)
            Assert.Equal(value, seen[key]);
    }

    /// <summary>The batch path was taken when the kernel is new enough for the type to have it, and never when the map was told there is none.</summary>
    private static void AssertPath(BpfMapType type, bool keyByKey, BpfBatchCursor cursor)
    {
        if (keyByKey || !KernelFeatures.Running.HasMapBatchOperations)
            Assert.True(cursor.KeyByKey);
        else if (Environment.OSVersion.Version >= Version.Parse(KernelFeatureCatalog.MapBatchSince(type)!))
            Assert.False(cursor.KeyByKey);
    }

    [KernelFeatureFact(MapType = BpfMapType.Hash)]
    public void The_kernel_has_the_batch_commands_from_5_6()
    {
        Assert.Equal(Environment.OSVersion.Version >= new Version(5, 6), KernelFeatures.Running.HasMapBatchOperations);
        Assert.Equal(KernelFeatures.Running.HasMapBatchOperations, ((IKernelFeatures)KernelFeatures.Running).HasMapBatchOperations);
    }

    [KernelFeatureTheory(MapType = BpfMapType.LruHash)]
    [InlineData(BpfMapType.Hash, false)]
    [InlineData(BpfMapType.Hash, true)]
    [InlineData(BpfMapType.LruHash, false)]
    [InlineData(BpfMapType.LruHash, true)]
    public void Hash_maps_are_written_read_and_cleared_in_batches(BpfMapType type, bool keyByKey)
    {
        using var map = Hash(keyByKey, type, maxEntries: 8192);
        var expected = Numbers();
        map.UpdateBatch(expected.Keys.ToArray(), expected.Values.ToArray());
        AssertSame(expected, map.Enumerate().ToList());

        AssertSame(expected, Drain(map, 16, delete: false, out var cursor));
        AssertPath(type, keyByKey, cursor);
        AssertSame(expected, map.ReadAll(batchSize: 7));
        AssertSame(expected, map.ReadAll());

        AssertSame(expected, Drain(map, 16, delete: true, out cursor));
        AssertPath(type, keyByKey, cursor);
        Assert.Empty(map.Enumerate());

        map.UpdateMany(expected);
        AssertSame(expected, map.ReadAndClear(batchSize: 7));
        Assert.Empty(map.Enumerate());
        Assert.Empty(map.ReadAll());
        Assert.Empty(map.ReadAndClear());
    }

    [KernelFeatureTheory(MapType = BpfMapType.Hash)]
    [InlineData(false)]
    [InlineData(true)]
    public void Delete_skips_the_keys_that_are_not_there(bool keyByKey)
    {
        using var map = Hash(keyByKey);
        map.UpdateMany(Numbers());

        uint[] keys = [1000, 0, 1, 1001, 1002, 2, 3, 1003]; // absent ones first, between and last
        Assert.Equal(4, map.DeleteBatch(keys));
        Assert.Equal(Entries - 4, map.ReadAll().Count);
        Assert.Equal(0, map.DeleteBatch(keys));
        Assert.Equal(Entries - 4, map.DeleteMany(Numbers().Keys));
        Assert.Empty(map.ReadAll());

        Assert.Equal(0, map.DeleteBatch([]));
        map.UpdateBatch([], []);
    }

    [KernelFeatureTheory(MapType = BpfMapType.Hash)]
    [InlineData(false)]
    [InlineData(true)]
    public void An_update_that_fails_part_way_says_how_many_it_stored(bool keyByKey)
    {
        using var full = Hash(keyByKey, maxEntries: 4);
        var keys = Enumerable.Range(0, 6).Select(i => (uint)i).ToArray();
        var tooBig = Assert.Throws<BpfException>(() => full.UpdateBatch(keys, new ulong[6]));
        Assert.Equal(E2BIG, tooBig.Errno);
        Assert.Equal(4, tooBig.ElementsDone);
        Assert.Contains("after 4 of 6 elements", tooBig.Message);
        Assert.Equal(4, full.ReadAll().Count);

        using var map = Hash(keyByKey);
        map[2] = 9;
        var exists = Assert.Throws<BpfException>(() => map.UpdateBatch([0, 1, 2, 3], [1, 1, 1, 1], MapUpdateFlags.NoExist));
        Assert.Equal((EEXIST, 2), (exists.Errno, exists.ElementsDone));
        var missing = Assert.Throws<BpfException>(() => map.UpdateBatch([0, 1, 5], [2, 2, 2], MapUpdateFlags.Exist));
        Assert.Equal((ENOENT, 2), (missing.Errno, missing.ElementsDone));
        Assert.Equal([2ul, 2ul, 9ul], map.ReadAll().OrderBy(p => p.Key).Select(p => p.Value));

        Assert.Throws<ArgumentException>(() => map.UpdateBatch([0, 1], [1]));
    }

    [KernelFeatureTheory(MapType = BpfMapType.Array)]
    [InlineData(false)]
    [InlineData(true)]
    public void Arrays_are_written_and_read_in_batches_and_cannot_be_cleared(bool keyByKey)
    {
        using var map = Hash(keyByKey, BpfMapType.Array, maxEntries: Entries);
        var expected = Numbers();
        map.UpdateMany(expected);

        AssertSame(expected, Drain(map, 16, delete: false, out var cursor));
        AssertPath(BpfMapType.Array, keyByKey, cursor);
        AssertSame(expected, map.ReadAll(batchSize: 7));
        AssertSame(expected, map.ReadAll(batchSize: Entries)); // the last batch ends exactly at the end

        Assert.Throws<InvalidOperationException>(() => map.ReadAndClear());
        Assert.Throws<InvalidOperationException>(() => map.LookupAndDeleteBatch(new BpfBatchCursor(), new uint[1], new ulong[1]));
        var delete = Assert.Throws<BpfException>(() => map.DeleteBatch([1]));
        Assert.Equal((EINVAL, 0), (delete.Errno, delete.ElementsDone));
        var outside = Assert.Throws<BpfException>(() => map.UpdateBatch([0, Entries], [1, 1]));
        Assert.Equal((E2BIG, 1), (outside.Errno, outside.ElementsDone));
    }

    [StructLayout(LayoutKind.Sequential)]
    private record struct Prefix(uint Length, uint Address);

    private static BpfMap<Prefix, uint> Trie(bool keyByKey)
    {
        var handle = BpfSyscall.CreateMap(BpfMapType.LpmTrie, 8, 4, 1024, (uint)BpfMapCreateFlags.NoPrealloc);
        return new BpfMap<Prefix, uint>(handle, BpfMapType.LpmTrie, 1024, ownsHandle: true) { Features = Features(keyByKey) };
    }

    [KernelFeatureTheory(MapType = BpfMapType.LpmTrie)]
    [InlineData(false)]
    [InlineData(true)]
    public void Lpm_tries_are_written_read_and_cleared_in_batches(bool keyByKey)
    {
        using var map = Trie(keyByKey);
        var expected = Enumerable.Range(0, Entries).ToDictionary(i => new Prefix(24, (uint)i << 8 | 10), i => (uint)i);
        map.UpdateMany(expected);

        var cursor = new BpfBatchCursor();
        var keys = new Prefix[16];
        var values = new uint[16];
        var all = new List<KeyValuePair<Prefix, uint>>();
        while (!cursor.IsComplete)
        {
            var count = map.LookupBatch(cursor, keys, values);
            for (var i = 0; i < count; i++)
                all.Add(new(keys[i], values[i]));
        }

        AssertSame(expected, all);
        AssertPath(BpfMapType.LpmTrie, keyByKey, cursor);
        AssertSame(expected, map.ReadAll(batchSize: 7));
        AssertSame(expected, map.ReadAndClear(batchSize: 7)); // no kernel has a batch lookup-and-delete for a trie
        Assert.Empty(map.ReadAll());

        map.UpdateMany(expected);
        Assert.Equal(2, map.DeleteBatch([new(24, 10), new(24, 200 << 8 | 10), new(24, 1 << 8 | 10)]));
        Assert.Equal(Entries - 2, map.ReadAll().Count);

        // A prefix longer than the key has bits is refused, part way through.
        var update = Assert.Throws<BpfException>(() => map.UpdateBatch([new(8, 11), new(33, 12), new(8, 13)], [1, 2, 3]));
        Assert.Equal((EINVAL, 1), (update.Errno, update.ElementsDone));
        var delete = Assert.Throws<BpfException>(() => map.DeleteBatch([new(8, 11), new(33, 12)]));
        Assert.Equal((EINVAL, 1), (delete.Errno, delete.ElementsDone));
    }

    [KernelFeatureTheory(MapType = BpfMapType.Hash)]
    [InlineData(false)]
    [InlineData(true)]
    public void A_buffer_smaller_than_a_bucket_says_so_and_loses_nothing(bool keyByKey)
    {
        using var map = Hash(keyByKey, maxEntries: 1024);
        var expected = Numbers(1024); // 1024 elements in 1024 buckets: some bucket has more than one
        map.UpdateMany(expected);

        foreach (var delete in new[] { false, true })
        {
            var cursor = new BpfBatchCursor();
            var keys = new uint[1];
            var values = new ulong[1];
            var all = new List<KeyValuePair<uint, ulong>>();
            var tooSmall = 0;
            while (!cursor.IsComplete)
            {
                try
                {
                    var count = delete ? map.LookupAndDeleteBatch(cursor, keys, values) : map.LookupBatch(cursor, keys, values);
                    for (var i = 0; i < count; i++)
                        all.Add(new(keys[i], values[i]));
                }
                catch (BpfException e) when (e.Errno == ENOSPC)
                {
                    tooSmall++;
                    keys = new uint[keys.Length * 2];
                    values = new ulong[keys.Length];
                }
            }

            AssertSame(expected, all);
            Assert.Equal(cursor.KeyByKey, tooSmall == 0);
        }

        Assert.Empty(map.ReadAll());
        map.UpdateMany(expected);
        AssertSame(expected, map.ReadAll(batchSize: 1));
        AssertSame(expected, map.ReadAndClear(batchSize: 1));
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct LongKey
    {
        public fixed byte Bytes[40];
    }

    // A hash map's cursor is a bucket number whatever the key's size: smaller than it, and larger.
    [KernelFeatureTheory(MapType = BpfMapType.Hash)]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void Keys_of_any_size_are_read_in_batches(bool keyByKey)
    {
        using var small = BpfMap<byte, uint>.Create(BpfMapType.Hash, maxEntries: 256);
        small.Features = Features(keyByKey);
        small.UpdateMany(Enumerable.Range(0, Entries).Select(i => new KeyValuePair<byte, uint>((byte)i, (uint)i)));
        Assert.Equal(Enumerable.Range(0, Entries), small.ReadAll(batchSize: 9).Select(p => (int)p.Key).Order());
        Assert.Equal(Entries, small.ReadAndClear(batchSize: 9).Count);

        using var large = BpfMap<LongKey, uint>.Create(BpfMapType.Hash, maxEntries: 256);
        large.Features = Features(keyByKey);
        var keys = new LongKey[Entries];
        for (var i = 0; i < Entries; i++)
            keys[i].Bytes[39] = (byte)i;
        large.UpdateBatch(keys, Enumerable.Range(0, Entries).Select(i => (uint)i).ToArray());
        Assert.Equal(Enumerable.Range(0, Entries), large.ReadAll(batchSize: 9).Select(p => (int)p.Value).Order());
        Assert.Equal(Entries, large.DeleteBatch(keys));
    }

    [KernelFeatureFact(MapType = BpfMapType.Hash)]
    public void A_cursor_belongs_to_one_map_and_the_buffers_must_have_room()
    {
        using var map = Hash(keyByKey: false);
        using var other = Hash(keyByKey: false);
        map[1] = 1;

        var cursor = new BpfBatchCursor();
        map.LookupBatch(cursor, new uint[4], new ulong[4]);
        Assert.Throws<ArgumentException>(() => other.LookupBatch(cursor, new uint[4], new ulong[4]));
        Assert.Throws<ArgumentException>(() => map.LookupBatch(new BpfBatchCursor(), [], new ulong[4]));
        Assert.Throws<ArgumentException>(() => map.LookupBatch(new BpfBatchCursor(), new uint[4], new ulong[3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.ReadAll(batchSize: 0));
    }

    [KernelFeatureTheory(MapType = BpfMapType.Hash, Pinning = true)]
    [InlineData(false)]
    [InlineData(true)]
    public void A_map_opened_read_only_refuses_batched_writes(bool keyByKey)
    {
        using var pins = new PinDirectory();
        using (var made = Hash(keyByKey: false))
        {
            made.UpdateMany(Numbers());
            made.Pin(pins["numbers"]);
        }

        using var map = BpfMap<uint, ulong>.Open(pins["numbers"], BpfMapAccess.ReadOnly);
        map.Features = Features(keyByKey);
        AssertSame(Numbers(), map.ReadAll(batchSize: 7));

        var update = Assert.Throws<BpfPermissionException>(() => map.UpdateBatch([1], [1]));
        Assert.Equal((EPERM, 0), (update.Errno, update.ElementsDone));
        Assert.Contains("read-only", update.Message);
        Assert.Contains("read-only", Assert.Throws<BpfPermissionException>(() => map.DeleteBatch([1])).Message);
        Assert.Contains("read-only", Assert.Throws<BpfPermissionException>(() => map.ReadAndClear()).Message);
        AssertSame(Numbers(), map.ReadAll());
    }

    private static BpfPerCpuMap<uint, TValue> PerCpu<TValue>(BpfMapType type, bool keyByKey, uint maxEntries) where TValue : unmanaged
    {
        var handle = BpfSyscall.CreateMap(type, 4, (uint)System.Runtime.CompilerServices.Unsafe.SizeOf<TValue>(), maxEntries);
        return new BpfPerCpuMap<uint, TValue>(handle, type, maxEntries) { OwnsHandle = true, Features = Features(keyByKey) };
    }

    /// <summary>Copies that differ by element and by CPU.</summary>
    private static Dictionary<uint, TValue[]> Copies<TValue>(int cpus, Func<int, TValue> value) =>
        Enumerable.Range(0, Entries).ToDictionary(i => (uint)i, i => Enumerable.Range(0, cpus).Select(cpu => value(i * 100 + cpu)).ToArray());

    private static void AssertSameCopies<TValue>(Dictionary<uint, TValue[]> expected, IReadOnlyCollection<KeyValuePair<uint, TValue[]>> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        var seen = actual.ToDictionary(p => p.Key, p => p.Value);
        foreach (var (key, copies) in expected)
            Assert.Equal(copies, seen[key]);
    }

    /// <summary>Every operation of a per-CPU map with values of one size.</summary>
    private static void PerCpuOperations<TValue>(BpfMapType type, bool keyByKey, Func<int, TValue> value) where TValue : unmanaged
    {
        var array = type == BpfMapType.PerCpuArray;
        using var map = PerCpu<TValue>(type, keyByKey, array ? Entries : 8192u);
        var cpus = map.CpuCount;
        var expected = Copies(cpus, value);
        map.UpdateMany(expected);
        AssertSameCopies(expected, map.Enumerate().ToList());

        var cursor = new BpfBatchCursor();
        var keys = new uint[16];
        var values = new TValue[16 * cpus];
        var all = new List<KeyValuePair<uint, TValue[]>>();
        while (!cursor.IsComplete)
        {
            var count = map.LookupBatch(cursor, keys, values);
            for (var i = 0; i < count; i++)
                all.Add(new(keys[i], values.AsSpan(i * cpus, cpus).ToArray()));
        }

        AssertSameCopies(expected, all);
        AssertPath(type, keyByKey, cursor);
        AssertSameCopies(expected, map.ReadAll(batchSize: 7));

        // The span-based update, with other values.
        var changed = Copies(cpus, i => value(i + 1));
        map.UpdateBatch(changed.Keys.ToArray(), changed.Values.SelectMany(v => v).ToArray());
        AssertSameCopies(changed, map.ReadAll());

        Assert.Throws<ArgumentException>(() => map.UpdateBatch([0], new TValue[cpus + 1]));
        Assert.Throws<ArgumentException>(() => map.UpdateMany([new(0, new TValue[cpus + 1])]));
        Assert.Throws<ArgumentException>(() => map.LookupBatch(new BpfBatchCursor(), new uint[2], new TValue[2 * cpus - 1]));

        if (array)
        {
            Assert.Throws<InvalidOperationException>(() => map.ReadAndClear());
            Assert.Throws<InvalidOperationException>(() => map.LookupAndDeleteBatch(new BpfBatchCursor(), keys, values));
            Assert.Equal(EINVAL, Assert.Throws<BpfException>(() => map.DeleteBatch([0])).Errno);
            return;
        }

        cursor = new BpfBatchCursor();
        all.Clear();
        while (!cursor.IsComplete)
        {
            var count = map.LookupAndDeleteBatch(cursor, keys, values);
            for (var i = 0; i < count; i++)
                all.Add(new(keys[i], values.AsSpan(i * cpus, cpus).ToArray()));
        }

        AssertSameCopies(changed, all);
        AssertPath(type, keyByKey, cursor);
        Assert.Empty(map.Enumerate());

        map.UpdateMany(expected);
        AssertSameCopies(expected, map.ReadAndClear(batchSize: 7));
        Assert.Empty(map.ReadAll());

        map.UpdateMany(expected);
        Assert.Equal(2, map.DeleteBatch([0, 5000, 1]));
        Assert.Equal(Entries - 2, map.DeleteMany(expected.Keys));
        Assert.Empty(map.ReadAll());
    }

    [KernelFeatureTheory(MapType = BpfMapType.LruPerCpuHash)]
    [InlineData(BpfMapType.PerCpuHash, false)]
    [InlineData(BpfMapType.PerCpuHash, true)]
    [InlineData(BpfMapType.LruPerCpuHash, false)]
    [InlineData(BpfMapType.LruPerCpuHash, true)]
    [InlineData(BpfMapType.PerCpuArray, false)]
    [InlineData(BpfMapType.PerCpuArray, true)]
    public void Per_cpu_maps_work_in_batches(BpfMapType type, bool keyByKey)
    {
        PerCpuOperations<ulong>(type, keyByKey, i => (ulong)i << 32 | (uint)i); // 8 bytes: the kernel's layout is the array's
        PerCpuOperations<uint>(type, keyByKey, i => (uint)i);                   // 4 bytes: the kernel pads each copy to 8
    }

    [KernelFeatureTheory(MapType = BpfMapType.PerCpuHash)]
    [InlineData(false)]
    [InlineData(true)]
    public void A_per_cpu_update_that_fails_part_way_says_how_many_it_stored(bool keyByKey)
    {
        using var map = PerCpu<uint>(BpfMapType.PerCpuHash, keyByKey, maxEntries: 2);
        var e = Assert.Throws<BpfException>(() => map.UpdateBatch([0, 1, 2], new uint[3 * map.CpuCount]));
        Assert.Equal((E2BIG, 2), (e.Errno, e.ElementsDone));
    }

    /// <summary>An array or hash of <paramref name="slots"/> maps, each a one-element array.</summary>
    private static BpfObjectMap Outer(BpfMapType type, uint slots)
    {
        using var template = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);
        var handle = BpfSyscall.CreateMap(type, 4, 4, slots, innerMapFd: (uint)template.Handle.Fd);
        return new BpfObjectMap(new BpfMapSpec("t_outer", type, 4, 4, slots, 0, InitialValue: null, Freeze: false), handle);
    }

    private static uint Id(BpfMap<uint, ulong> map) => BpfMapInfo.Read(map.Handle).Id;

    [KernelFeatureTheory(MapType = BpfMapType.HashOfMaps)]
    [InlineData(BpfMapType.ArrayOfMaps, false)]
    [InlineData(BpfMapType.ArrayOfMaps, true)]
    [InlineData(BpfMapType.HashOfMaps, false)]
    [InlineData(BpfMapType.HashOfMaps, true)]
    public void Maps_of_maps_take_and_give_maps_in_batches(BpfMapType type, bool keyByKey)
    {
        const uint Slots = 64;
        var outer = Outer(type, Slots);
        using var owned = outer.Handle;
        var maps = outer.AsMapOfMaps<uint>();
        maps.Features = Features(keyByKey);
        using var first = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);
        using var second = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);

        // Every third slot: in an array of maps the rest, the first and the last among them, are empty, which a batch must get past.
        var keys = Enumerable.Range(0, (int)Slots).Where(i => i % 3 == 1).Select(i => (uint)i).ToArray();
        var inners = keys.Select(k => k % 2 == 0 ? (SafeHandle)first.Handle : second.Handle).ToArray();
        var expected = keys.ToDictionary(k => k, k => Id(k % 2 == 0 ? first : second));
        maps.SetBatch(keys, inners);

        AssertSame(expected, maps.ReadAll(batchSize: 4));
        var cursor = new BpfBatchCursor();
        var read = new uint[4];
        var ids = new uint[4];
        var all = new List<KeyValuePair<uint, uint>>();
        while (!cursor.IsComplete)
        {
            try
            {
                var count = maps.LookupBatch(cursor, read, ids);
                for (var i = 0; i < count; i++)
                    all.Add(new(read[i], ids[i]));
            }
            catch (BpfException full) when (full.Errno == ENOSPC)
            {
                // A hash map reads a bucket whole, and its hash is seeded at random: now and then five of the keys share one.
                read = new uint[read.Length * 2];
                ids = new uint[read.Length];
            }
        }

        AssertSame(expected, all);

        AssertSame(expected, maps.ReadAndClear(batchSize: 4));
        Assert.Empty(maps.ReadAll());
        Assert.False(maps.TryGetInnerId(keys[0], out _));

        cursor = new BpfBatchCursor();
        Assert.Equal(0, maps.LookupAndDeleteBatch(cursor, read, ids));

        maps.SetBatch(keys, inners);
        Assert.Equal(1, maps.RemoveBatch([keys[0], 2]));
        Assert.Equal(keys.Length - 1, maps.RemoveMany(keys));
        Assert.Empty(maps.ReadAll());

        // A descriptor that is no map is refused where it is.
        using var file = File.OpenHandle("/dev/null");
        var e = Assert.Throws<BpfException>(() => maps.SetBatch([1, 4], [first.Handle, file]));
        Assert.Equal(1, e.ElementsDone);
        Assert.Equal([1u], maps.ReadAll().Select(p => p.Key));
    }
}
