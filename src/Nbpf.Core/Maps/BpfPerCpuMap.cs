using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Maps;

/// <summary>
/// A typed per-CPU BPF map (<c>PERCPU_ARRAY</c>, <c>PERCPU_HASH</c>, <c>LRU_PERCPU_HASH</c>): every key has one copy of its value for each possible CPU, and a program that
/// counts keeps its own copy, with no atomic operation. The kernel's lookup gives the host all the copies at once, one per CPU in CPU order, each padded to a multiple of 8
/// bytes in the buffer; a value is an array here, <see cref="CpuCount"/> long, with the copy of CPU <c>n</c> at index <c>n</c>.
///
/// <para>The batch operations (5.6 for per-CPU hash maps, 5.13 for per-CPU arrays, one key at a time on a kernel without them) hold the copies of all their elements
/// in one span: those of element <c>i</c> start at <c>i * <see cref="CpuCount"/></c>. None of them is atomic.</para>
/// </summary>
public sealed unsafe class BpfPerCpuMap<TKey, TValue> : IDisposable
    where TKey : unmanaged
    where TValue : unmanaged
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }
    public uint MaxEntries { get; }

    /// <summary>True for a map this view made or opened, which disposing it closes; a view of a map of an object leaves it to the object.</summary>
    internal bool OwnsHandle { get; set; }

    /// <summary>How many copies each key has: the kernel's count of possible CPUs (<c>/sys/devices/system/cpu/possible</c>), which can be more than are online.</summary>
    public int CpuCount { get; }

    /// <summary>The bytes the kernel uses for one CPU's copy in the buffer it exchanges with the host: the value's size rounded up to 8.</summary>
    private static int Stride => (sizeof(TValue) + 7) / 8 * 8;

    /// <summary>What says whether the kernel has the batch commands; tests give one that says it has not.</summary>
    internal IKernelFeatures Features { get; set; } = KernelFeatures.Running;

    /// <summary>Called when a batch operation is done one key at a time for want of the batch command.</summary>
    internal Action? OnOneByOne { get; init; }

    internal BpfPerCpuMap(BpfMapHandle handle, BpfMapType type, uint maxEntries)
    {
        Handle = handle;
        Type = type;
        MaxEntries = maxEntries;
        CpuCount = PossibleCpus();
    }

    /// <summary>The copies of the value at <paramref name="key"/>, one for each CPU, or false when the key is not in the map.</summary>
    public bool TryGetValue(in TKey key, out TValue[] values)
    {
        var buffer = new byte[Stride * CpuCount];
        bool found;
        fixed (TKey* k = &key)
        fixed (byte* b = buffer)
        {
            found = BpfSyscall.LookupElem(Handle, k, b);
        }

        values = new TValue[CpuCount];
        if (!found)
            return false;
        for (var cpu = 0; cpu < CpuCount; cpu++)
            fixed (byte* source = &buffer[cpu * Stride])
                values[cpu] = *(TValue*)source;
        return true;
    }

    /// <summary>The copies of the value at <paramref name="key"/>; setting it stores one value for each CPU.</summary>
    public TValue[] this[in TKey key]
    {
        get => TryGetValue(in key, out var values) ? values : throw new KeyNotFoundException("Key not present in BPF map.");
        set => Update(in key, value);
    }

    /// <summary>Stores <paramref name="values"/>, one for each CPU in CPU order, as the copies of <paramref name="key"/>.</summary>
    public void Update(in TKey key, ReadOnlySpan<TValue> values, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        if (values.Length != CpuCount)
            throw new ArgumentException($"The map has {CpuCount} copies of each value (one for each possible CPU), not {values.Length}.", nameof(values));

        var buffer = new byte[Stride * CpuCount];
        for (var cpu = 0; cpu < CpuCount; cpu++)
            fixed (byte* destination = &buffer[cpu * Stride])
                *(TValue*)destination = values[cpu];

        fixed (TKey* k = &key)
        fixed (byte* b = buffer)
        {
            BpfSyscall.UpdateElem(Handle, k, b, flags);
        }
    }

    /// <summary>Stores <paramref name="value"/> as the copy of <paramref name="key"/> of every CPU.</summary>
    public void UpdateAll(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        var values = new TValue[CpuCount];
        Array.Fill(values, value);
        Update(in key, values, flags);
    }

    public bool Delete(in TKey key)
    {
        fixed (TKey* k = &key)
        {
            return BpfSyscall.DeleteElem(Handle, k);
        }
    }

    /// <summary>Walks the map with GET_NEXT_KEY, as <see cref="BpfMap{TKey,TValue}.Enumerate"/> does, giving each key's copies.</summary>
    public IEnumerable<KeyValuePair<TKey, TValue[]>> Enumerate()
    {
        var hasCurrent = TryGetFirstKey(out var current);
        while (hasCurrent)
        {
            if (TryGetValue(in current, out var values))
                yield return new KeyValuePair<TKey, TValue[]>(current, values);
            hasCurrent = TryGetNextKey(in current, out current);
        }
    }

    private bool TryGetFirstKey(out TKey first)
    {
        fixed (TKey* next = &first)
        {
            return BpfSyscall.GetNextKey(Handle, null, next);
        }
    }

    private bool TryGetNextKey(in TKey previous, out TKey next)
    {
        TKey previousCopy = previous; // the kernel writes next before it stops reading the previous key
        fixed (TKey* n = &next)
        {
            return BpfSyscall.GetNextKey(Handle, &previousCopy, n);
        }
    }

    /// <summary>The kernel's possible CPUs, as <c>0-3</c> or <c>0-1,4-5</c>: how many of them there are.</summary>
    internal static int PossibleCpus()
    {
        var count = 0;
        foreach (var range in File.ReadAllText("/sys/devices/system/cpu/possible").Trim().Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var ends = range.Split('-');
            count += ends.Length == 2 ? int.Parse(ends[1]) - int.Parse(ends[0]) + 1 : 1;
        }

        return Math.Max(count, 1);
    }

    /// <summary>
    /// Reads the next elements, as many as <paramref name="keys"/> has room for at most, from where <paramref name="cursor"/> is: element <c>i</c> is
    /// <c>keys[i]</c>, and its <see cref="CpuCount"/> copies start at <c>values[i * CpuCount]</c>. Call until <see cref="BpfBatchCursor.IsComplete"/>; a call can
    /// give fewer than there is room for before that, and the last may give none.
    /// </summary>
    /// <returns>How many elements were written.</returns>
    /// <exception cref="ArgumentException"><paramref name="keys"/> is empty, <paramref name="values"/> is shorter than <see cref="CpuCount"/> for each key, or
    /// the cursor is another map's.</exception>
    /// <exception cref="BpfException">With <see cref="BpfException.Errno"/> 28 (ENOSPC), a bucket of the hash map holds more elements than there is room for:
    /// call again with longer buffers and the same cursor.</exception>
    public int LookupBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values) => Batch(cursor, keys, values, delete: false);

    /// <summary>
    /// <see cref="LookupBatch"/> that also removes what it reads. A hash map does it in one step for each bucket; a kernel without the batch command reads an
    /// element and then removes it, so that a change a program makes in between is lost with the element.
    /// </summary>
    /// <exception cref="InvalidOperationException">The map is an array, whose elements cannot be removed.</exception>
    /// <inheritdoc cref="LookupBatch" path="/exception"/>
    public int LookupAndDeleteBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values)
    {
        RequireRemovable();
        return Batch(cursor, keys, values, delete: true);
    }

    /// <summary>Stores elements in order: <c>keys[i]</c> gets the <see cref="CpuCount"/> copies that start at <c>values[i * CpuCount]</c>.</summary>
    /// <remarks><c>flags</c> is as for <see cref="Update"/>, of every element; anything but <see cref="MapUpdateFlags.Any"/> is stored one element at a time, as the batch command takes no other.</remarks>
    /// <exception cref="ArgumentException"><paramref name="values"/> does not hold <see cref="CpuCount"/> copies for each key.</exception>
    /// <exception cref="BpfException">An element was refused. The ones before it are stored, and <see cref="BpfException.ElementsDone"/> says how many they are.</exception>
    public void UpdateBatch(ReadOnlySpan<TKey> keys, ReadOnlySpan<TValue> values, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        if (values.Length != (long)keys.Length * CpuCount)
            throw new ArgumentException($"{keys.Length} keys need {CpuCount} values each (one for each possible CPU), not {values.Length} in all.", nameof(values));

        var buffer = Stride == sizeof(TValue) ? null : Pad(values);
        fixed (TKey* k = keys)
        fixed (TValue* v = values)
        fixed (byte* padded = buffer)
            MapBatch.Update(Handle, Features, k, buffer is null ? v : padded, keys.Length, sizeof(TKey), Stride * CpuCount, flags, OnOneByOne);
    }

    /// <summary>Removes <paramref name="keys"/>; one that is not in the map is skipped, as <see cref="Delete"/> says false of it.</summary>
    /// <returns>How many elements were removed.</returns>
    /// <exception cref="BpfException">A key was refused. <see cref="BpfException.ElementsDone"/> says how many keys before it were dealt with.</exception>
    public int DeleteBatch(ReadOnlySpan<TKey> keys)
    {
        fixed (TKey* k = keys)
            return MapBatch.Delete(Handle, Features, k, keys.Length, sizeof(TKey), OnOneByOne);
    }

    /// <summary>Every element of the map with its copies, read <paramref name="batchSize"/> at a time (more where a hash bucket holds more).</summary>
    public List<KeyValuePair<TKey, TValue[]>> ReadAll(int batchSize = MapBatch.DefaultBatchSize)
        => MapBatch.ReadAll<TKey, TValue, TValue[]>(batchSize, MaxEntries, CpuCount, (BpfBatchCursor c, Span<TKey> k, Span<TValue> v, out bool full) => TryBatch(c, k, v, false, out full), Copies);

    /// <summary>
    /// Every element of the map with its copies, removing each as it is read (see <see cref="LookupAndDeleteBatch"/>): what a program adds meanwhile may be read or
    /// may stay. When it throws part way, the elements removed before are lost with it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The map is an array, whose elements cannot be removed.</exception>
    public List<KeyValuePair<TKey, TValue[]>> ReadAndClear(int batchSize = MapBatch.DefaultBatchSize)
    {
        RequireRemovable();
        return MapBatch.ReadAll<TKey, TValue, TValue[]>(batchSize, MaxEntries, CpuCount, (BpfBatchCursor c, Span<TKey> k, Span<TValue> v, out bool full) => TryBatch(c, k, v, true, out full), Copies);
    }

    /// <summary>Stores all of <paramref name="entries"/>, each with <see cref="CpuCount"/> copies, as <see cref="UpdateBatch"/> does.</summary>
    /// <inheritdoc cref="UpdateBatch" path="/exception"/>
    public void UpdateMany(IEnumerable<KeyValuePair<TKey, TValue[]>> entries, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        var (keys, copies) = MapBatch.Split(entries);
        var values = new TValue[keys.Length * CpuCount];
        for (var i = 0; i < keys.Length; i++)
        {
            if (copies[i].Length != CpuCount)
                throw new ArgumentException($"The map has {CpuCount} copies of each value (one for each possible CPU), not {copies[i].Length}.", nameof(entries));
            copies[i].CopyTo(values, i * CpuCount);
        }

        UpdateBatch(keys, values, flags);
    }

    /// <summary>Removes all of <paramref name="keys"/>, as <see cref="DeleteBatch"/> does.</summary>
    /// <returns>How many elements were removed.</returns>
    /// <inheritdoc cref="DeleteBatch" path="/exception"/>
    public int DeleteMany(IEnumerable<TKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return DeleteBatch(keys.ToArray());
    }

    private TValue[] Copies(TValue[] values, int element) => values.AsSpan(element * CpuCount, CpuCount).ToArray();

    /// <summary>The copies as the kernel takes them, each at a multiple of 8 bytes.</summary>
    private byte[] Pad(ReadOnlySpan<TValue> values)
    {
        var buffer = new byte[checked(Stride * values.Length)];
        for (var i = 0; i < values.Length; i++)
            fixed (byte* destination = &buffer[i * Stride])
                *(TValue*)destination = values[i];
        return buffer;
    }

    private int Batch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values, bool delete)
    {
        var count = TryBatch(cursor, keys, values, delete, out var tooSmall);
        return tooSmall ? throw MapBatch.BucketTooBig(keys.Length) : count;
    }

    private int TryBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values, bool delete, out bool tooSmall)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        if (keys.IsEmpty)
            throw new ArgumentException("There is no room for a key.", nameof(keys));
        if (values.Length < (long)keys.Length * CpuCount)
            throw new ArgumentException($"{keys.Length} keys need room for {CpuCount} values each (one for each possible CPU), not {values.Length} in all.", nameof(values));

        // Values of a multiple of 8 bytes lie in the span as the kernel lays them out; others it writes with padding, which is taken out.
        var buffer = Stride == sizeof(TValue) ? null : new byte[checked(Stride * CpuCount * keys.Length)];
        int count;
        fixed (TKey* k = keys)
        fixed (TValue* v = values)
        fixed (byte* padded = buffer)
            count = MapBatch.Read(Handle, Features, cursor, delete, k, buffer is null ? v : padded, keys.Length, sizeof(TKey), Stride * CpuCount, out tooSmall, OnOneByOne);

        if (buffer is not null)
        {
            for (var i = 0; i < count * CpuCount; i++)
                fixed (byte* source = &buffer[i * Stride])
                    values[i] = *(TValue*)source;
        }

        return count;
    }

    private void RequireRemovable()
    {
        if (BpfMapTypes.IsArray(Type))
            throw new InvalidOperationException($"The elements of a {Type} map cannot be removed: read it with LookupBatch or ReadAll.");
    }

    /// <summary>Pins the map at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it and what it holds.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>Opens the per-CPU map pinned at <paramref name="path"/>; the sizes are checked as for <see cref="BpfMap{TKey,TValue}.Open(string, BpfMapAccess)"/>.</summary>
    public static BpfPerCpuMap<TKey, TValue> Open(string path, BpfMapAccess access = BpfMapAccess.ReadWrite) => BpfObjectMap.Open(path, access, map =>
    {
        var view = map.AsPerCpu<TKey, TValue>();
        view.OwnsHandle = true;
        return view;
    });

    /// <summary>
    /// Opens the per-CPU map <paramref name="map"/> is a descriptor of, as <see cref="BpfObjectMap.Open(SafeHandle)"/> does: the result owns a duplicate of it,
    /// and the caller keeps <paramref name="map"/>. The type and sizes are checked as for <see cref="Open(string, BpfMapAccess)"/>.
    /// </summary>
    public static BpfPerCpuMap<TKey, TValue> Open(SafeHandle map) => BpfObjectMap.Open(map, opened =>
    {
        var view = opened.AsPerCpu<TKey, TValue>();
        view.OwnsHandle = true;
        return view;
    });

    /// <summary>Closes the map's fd, for a map opened by <c>Open</c>; a view of a map of an object leaves it to the object.</summary>
    public void Dispose()
    {
        if (OwnsHandle)
            Handle.Dispose();
    }
}
