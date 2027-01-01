using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// Where a batched read of a map is up to: <see cref="BpfMap{TKey,TValue}.LookupBatch"/> and the other batched reads start from a new one, move it on with every
/// call and set <see cref="IsComplete"/> when they have given the last element. What it holds is the kernel's and means nothing outside it. A cursor belongs to the
/// map it is first used with; make a new one to read again from the start.
/// </summary>
public sealed class BpfBatchCursor
{
    internal BpfMapHandle? Map;

    // The kernel's in/out batch (a bucket number of a hash map, a key of any other), or, walking key by key, the next key to read.
    internal byte[] Token = [];
    internal bool HasToken;

    /// <summary>True when the map is read key by key: the kernel has no batch command for it.</summary>
    internal bool KeyByKey;

    /// <summary>True when everything has been read: further reads give nothing.</summary>
    public bool IsComplete { get; internal set; }
}

/// <summary>
/// The batch commands (5.6) on a map's keys and values as the kernel lays them out, and the same through the per-key commands where the kernel has no batch command for
/// the map (<c>ENOTSUPP</c>) or has none at all (<see cref="IKernelFeatures.HasMapBatchOperations"/>). Values are <c>valueSize</c> bytes each: the size the kernel
/// exchanges, which for a per-CPU map is one copy for each possible CPU.
/// </summary>
internal static unsafe class MapBatch
{
    private const int ENOENT = 2, EINTR = 4, ENOSPC = 28, ENOTSUPP = 524;

    /// <summary>The batch size the convenience forms start with.</summary>
    internal const int DefaultBatchSize = 256;

    /// <summary>
    /// Reads up to <paramref name="capacity"/> elements from where <paramref name="cursor"/> is, removing them from the map when <paramref name="delete"/> is set.
    /// <paramref name="tooSmall"/> is set, and nothing read or removed, when a hash bucket holds more elements than <paramref name="capacity"/>.
    /// </summary>
    internal static int Read(
        BpfMapHandle map, IKernelFeatures features, BpfBatchCursor cursor, bool delete, void* keys, void* values, int capacity, int keySize, int valueSize, out bool tooSmall,
        Action? oneByOne = null)
    {
        tooSmall = false;
        if (cursor.Map is null)
        {
            cursor.Map = map;
            cursor.Token = new byte[Math.Max(keySize, sizeof(ulong))]; // a hash map's cursor is 4 bytes, whatever its keys are
        }
        else if (!ReferenceEquals(cursor.Map, map))
        {
            throw new ArgumentException("The cursor is another map's: make a new one for each map.", nameof(cursor));
        }

        if (cursor.IsComplete)
            return 0;
        if (!cursor.KeyByKey && !features.HasMapBatchOperations)
        {
            oneByOne?.Invoke();
            StartKeyByKey(map, cursor, keySize);
        }

        if (!cursor.KeyByKey)
        {
            var command = delete ? BpfCmd.MapLookupAndDeleteBatch : BpfCmd.MapLookupBatch;
            uint count = (uint)capacity;
            int result;
            fixed (byte* token = cursor.Token)
                result = BpfSyscall.MapBatch(command, map, cursor.HasToken ? token : null, token, keys, values, ref count);

            switch (result)
            {
                case 0:
                    cursor.HasToken = true;
                    return (int)count;
                case -ENOENT: // the end, with what was left
                    cursor.IsComplete = true;
                    return (int)count;
                case -ENOSPC: // a hash map says which bucket, and nothing of it was read
                    cursor.HasToken = true;
                    tooSmall = true;
                    return 0;
                case -EINTR when count > 0:
                    cursor.HasToken = true;
                    return (int)count;
                // Older kernels end a batch with EINTR at an empty slot of an array of maps, and would end every batch after it there: the rest is read key by key.
                case -EINTR:
                case -ENOTSUPP:
                    oneByOne?.Invoke();
                    StartKeyByKey(map, cursor, keySize);
                    break;
                default:
                    throw BpfSyscall.TranslateMapError(map, -result, delete ? "BPF_MAP_LOOKUP_AND_DELETE_BATCH" : "BPF_MAP_LOOKUP_BATCH");
            }
        }

        return ReadKeyByKey(map, cursor, delete, (byte*)keys, (byte*)values, capacity, keySize, valueSize);
    }

    /// <summary>Turns a cursor to the per-key path, from the key after the last one a batch gave, or from the first.</summary>
    private static void StartKeyByKey(BpfMapHandle map, BpfBatchCursor cursor, int keySize)
    {
        var last = cursor.HasToken ? cursor.Token.AsSpan(0, keySize).ToArray() : null;
        fixed (byte* previous = last)
        fixed (byte* next = cursor.Token)
            cursor.HasToken = BpfSyscall.GetNextKey(map, previous, next);

        cursor.KeyByKey = true;
        cursor.IsComplete = !cursor.HasToken;
    }

    private static int ReadKeyByKey(
        BpfMapHandle map, BpfBatchCursor cursor, bool delete, byte* keys, byte* values, int capacity, int keySize, int valueSize)
    {
        var current = new byte[keySize];
        var read = 0;
        fixed (byte* key = current)
        fixed (byte* next = cursor.Token)
        {
            while (cursor.HasToken && read < capacity)
            {
                Buffer.MemoryCopy(next, key, keySize, keySize);
                // The key after it is taken before this one is removed: GET_NEXT_KEY of a key a hash map no longer has starts again from the first.
                cursor.HasToken = BpfSyscall.GetNextKey(map, key, next);
                var value = values + (nint)read * valueSize;
                // A key a program or another process removed in between is not this read's.
                if (!BpfSyscall.LookupElem(map, key, value) || (delete && !BpfSyscall.DeleteElem(map, key)))
                    continue;
                Buffer.MemoryCopy(key, keys + (nint)read * keySize, keySize, keySize);
                read++;
            }
        }

        cursor.IsComplete = !cursor.HasToken;
        return read;
    }

    /// <summary>Stores <paramref name="count"/> elements, in order, and stops at the first the kernel refuses, saying how many it had stored.</summary>
    internal static void Update(
        BpfMapHandle map, IKernelFeatures features, void* keys, void* values, int count, int keySize, int valueSize, MapUpdateFlags flags, Action? oneByOne = null)
    {
        if (count == 0)
            return;

        // The batch command takes no BPF_NOEXIST or BPF_EXIST (EINVAL): with them it is one element at a time, on any kernel.
        if (flags == MapUpdateFlags.Any && features.HasMapBatchOperations)
        {
            uint done = (uint)count;
            var result = BpfSyscall.MapBatch(BpfCmd.MapUpdateBatch, map, null, null, keys, values, ref done);
            if (result == 0)
                return;
            // Refused before the first element, the kernel may leave the count as it was given.
            if (result != -ENOTSUPP)
                throw Failed(map, -result, "BPF_MAP_UPDATE_BATCH", done == count ? 0 : (int)done, count);
        }

        if (flags == MapUpdateFlags.Any)
            oneByOne?.Invoke();
        for (var i = 0; i < count; i++)
        {
            var result = BpfSyscall.TryUpdateElem(map, (byte*)keys + (nint)i * keySize, (byte*)values + (nint)i * valueSize, flags);
            if (result < 0)
                throw Failed(map, -result, "BPF_MAP_UPDATE_BATCH", i, count);
        }
    }

    /// <summary>Removes the keys; one that is not in the map is skipped. How many were removed.</summary>
    internal static int Delete(BpfMapHandle map, IKernelFeatures features, void* keys, int count, int keySize, Action? oneByOne = null)
    {
        var start = 0;
        var removed = 0;
        var batch = features.HasMapBatchOperations;
        while (batch && start < count)
        {
            var remaining = count - start;
            uint done = (uint)remaining;
            var result = BpfSyscall.MapBatch(BpfCmd.MapDeleteBatch, map, null, null, (byte*)keys + (nint)start * keySize, null, ref done);
            if (result == -ENOTSUPP)
                break;
            var deleted = result == 0 || done != remaining ? (int)done : 0;
            removed += deleted;
            start += deleted;
            if (result == -ENOENT)
                start++; // the key that is not there: on to the next
            else if (result < 0)
                throw Failed(map, -result, "BPF_MAP_DELETE_BATCH", start, count);
        }

        if (start < count)
            oneByOne?.Invoke();
        for (var i = start; i < count; i++)
        {
            var result = BpfSyscall.TryDeleteElem(map, (byte*)keys + (nint)i * keySize);
            if (result == 0)
                removed++;
            else if (result != -ENOENT)
                throw Failed(map, -result, "BPF_MAP_DELETE_BATCH", i, count);
        }

        return removed;
    }

    private static BpfException Failed(BpfMapHandle map, int errno, string command, int done, int count)
    {
        var error = BpfSyscall.TranslateMapError(map, errno, $"{command}, after {done} of {count} elements,");
        error.ElementsDone = done;
        return error;
    }

    internal static BpfException BucketTooBig(int capacity)
        => new($"A bucket of the map holds more elements than the {capacity} there is room for: call again with a longer buffer and the same cursor.", ENOSPC);

    /// <summary>A batched read into the caller's buffers: what <see cref="ReadAll"/> drains.</summary>
    internal delegate int Reader<TKey, TValue>(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values, out bool tooSmall);

    /// <summary>
    /// Reads to the end through <paramref name="read"/>, with buffers of <paramref name="batchSize"/> elements, doubled when a bucket holds more. Each element of
    /// the result is made of its <paramref name="valuesPerElement"/> values.
    /// </summary>
    internal static List<KeyValuePair<TKey, TResult>> ReadAll<TKey, TValue, TResult>(
        int batchSize, uint maxEntries, int valuesPerElement, Reader<TKey, TValue> read, Func<TValue[], int, TResult> element)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        var size = (int)Math.Clamp(maxEntries, 1u, (uint)batchSize);
        var keys = new TKey[size];
        var values = new TValue[size * valuesPerElement];
        var all = new List<KeyValuePair<TKey, TResult>>();
        var cursor = new BpfBatchCursor();
        while (!cursor.IsComplete)
        {
            var count = read(cursor, keys, values, out var tooSmall);
            if (tooSmall)
            {
                size *= 2;
                keys = new TKey[size];
                values = new TValue[size * valuesPerElement];
                continue;
            }

            for (var i = 0; i < count; i++)
                all.Add(new KeyValuePair<TKey, TResult>(keys[i], element(values, i)));
        }

        return all;
    }

    /// <summary>The keys and values of <paramref name="entries"/> apart, as the batch commands take them.</summary>
    internal static (TKey[] Keys, TValue[] Values) Split<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var list = entries as IReadOnlyCollection<KeyValuePair<TKey, TValue>> ?? entries.ToList();
        var keys = new TKey[list.Count];
        var values = new TValue[list.Count];
        var i = 0;
        foreach (var (key, value) in list)
        {
            keys[i] = key;
            values[i++] = value;
        }

        return (keys, values);
    }
}
