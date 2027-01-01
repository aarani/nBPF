using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Maps;

/// <summary>
/// A typed BPF map: create, element CRUD, key enumeration and batch operations. A per-CPU map has its own
/// type, <see cref="BpfPerCpuMap{TKey, TValue}"/>, and a queue or stack <see cref="BpfSequenceMap{TValue}"/>.
///
/// <para>The batch operations do many elements in one syscall on a kernel with them (5.6 for hash maps and arrays, 5.13 for LPM tries, 5.19 for maps of maps), and the
/// same one key at a time on a map or a kernel without them. None of them is atomic: programs can change the map while it is read, cleared or written.</para>
/// </summary>
public sealed unsafe class BpfMap<TKey, TValue> : IDisposable
    where TKey : unmanaged
    where TValue : unmanaged
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }
    public uint MaxEntries { get; }

    /// <summary>True for a map this view made or opened, which disposing it closes; a view of a map of an object leaves it to the object.</summary>
    internal bool OwnsHandle { get; private set; }

    /// <summary>What says whether the kernel has the batch commands; tests give one that says it has not.</summary>
    internal IKernelFeatures Features { get; set; } = KernelFeatures.Running;

    /// <summary>Called when a batch operation is done one key at a time for want of the batch command.</summary>
    internal Action? OnOneByOne { get; init; }

    internal BpfMap(BpfMapHandle handle, BpfMapType type, uint maxEntries, bool ownsHandle)
    {
        OwnsHandle = ownsHandle;
        Handle = handle;
        Type = type;
        MaxEntries = maxEntries;
    }

    /// <summary>Creates a map that the result owns: disposing it closes the fd.</summary>
    /// <exception cref="ArgumentException"><paramref name="type"/> is per-CPU, a queue or a stack.</exception>
    public static BpfMap<TKey, TValue> Create(BpfMapType type, uint maxEntries, string? name = null)
    {
        if (BpfMapTypes.IsSequence(type))
            throw new ArgumentException(
                $"A {type} map has no keys: declare it in a BPF object and use AsSequence<TValue>().", nameof(type));
        if (BpfMapTypes.IsPerCpu(type))
            throw new ArgumentException(
                $"A {type} map has a copy of each value for every CPU: declare it in a BPF object and use AsPerCpu<TKey, TValue>().", nameof(type));

        var handle = BpfSyscall.CreateMap(
            type, (uint)sizeof(TKey), (uint)sizeof(TValue), maxEntries, flags: 0, name);
        return new BpfMap<TKey, TValue>(handle, type, maxEntries, ownsHandle: true);
    }

    public bool TryGetValue(in TKey key, out TValue value)
    {
        fixed (TKey* k = &key)
        fixed (TValue* v = &value)
        {
            return BpfSyscall.LookupElem(Handle, k, v);
        }
    }

    public TValue this[in TKey key]
    {
        get => TryGetValue(in key, out var value)
            ? value
            : throw new KeyNotFoundException($"Key not present in BPF map.");
        set => Update(in key, in value, MapUpdateFlags.Any);
    }

    public void Update(in TKey key, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        fixed (TKey* k = &key)
        fixed (TValue* v = &value)
        {
            BpfSyscall.UpdateElem(Handle, k, v, flags);
        }
    }

    public bool Delete(in TKey key)
    {
        fixed (TKey* k = &key)
        {
            return BpfSyscall.DeleteElem(Handle, k);
        }
    }

    /// <summary>
    /// Walks the map with GET_NEXT_KEY. Two syscalls per entry — fine for small maps; <see cref="ReadAll"/> reads a large one in far fewer.
    /// </summary>
    public IEnumerable<KeyValuePair<TKey, TValue>> Enumerate()
    {
        TKey current = default;
        bool hasCurrent = TryGetFirstKey(out current);
        while (hasCurrent)
        {
            if (TryGetValue(in current, out var value))
                yield return new KeyValuePair<TKey, TValue>(current, value);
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

    private bool TryGetNextKey(in TKey prev, out TKey next)
    {
        TKey prevCopy = prev; // kernel writes next before we stop reading prev; keep them distinct
        fixed (TKey* n = &next)
        {
            return BpfSyscall.GetNextKey(Handle, &prevCopy, n);
        }
    }

    /// <summary>
    /// Reads the next elements, as many as <paramref name="keys"/> and <paramref name="values"/> have room for at most, from where <paramref name="cursor"/> is:
    /// element <c>i</c> is <c>keys[i]</c> and <c>values[i]</c>. Call until <see cref="BpfBatchCursor.IsComplete"/>; a call can give fewer than there is room for
    /// before that, and the last may give none.
    /// </summary>
    /// <returns>How many elements were written.</returns>
    /// <exception cref="ArgumentException"><paramref name="keys"/> is empty, <paramref name="values"/> is shorter than it, or the cursor is another map's.</exception>
    /// <exception cref="BpfException">With <see cref="BpfException.Errno"/> 28 (ENOSPC), a bucket of the hash map holds more elements than there is room for:
    /// call again with longer buffers and the same cursor.</exception>
    public int LookupBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values) => Batch(cursor, keys, values, delete: false);

    /// <summary>
    /// <see cref="LookupBatch"/> that also removes what it reads. A hash map does it in one step for each bucket; a map or a kernel without the batch command reads
    /// an element and then removes it, so that a change a program makes in between is lost with the element.
    /// </summary>
    /// <exception cref="InvalidOperationException">The map is an array, whose elements cannot be removed.</exception>
    /// <inheritdoc cref="LookupBatch" path="/exception"/>
    public int LookupAndDeleteBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<TValue> values)
    {
        RequireRemovable();
        return Batch(cursor, keys, values, delete: true);
    }

    /// <summary>Stores <c>values[i]</c> at <c>keys[i]</c>, in order.</summary>
    /// <remarks><c>flags</c> is as for <see cref="Update"/>, of every element; anything but <see cref="MapUpdateFlags.Any"/> is stored one element at a time, as the batch command takes no other.</remarks>
    /// <exception cref="BpfException">An element was refused. The ones before it are stored, and <see cref="BpfException.ElementsDone"/> says how many they are.</exception>
    public void UpdateBatch(ReadOnlySpan<TKey> keys, ReadOnlySpan<TValue> values, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        if (values.Length != keys.Length)
            throw new ArgumentException($"There are {keys.Length} keys and {values.Length} values.", nameof(values));
        fixed (TKey* k = keys)
        fixed (TValue* v = values)
            MapBatch.Update(Handle, Features, k, v, keys.Length, sizeof(TKey), sizeof(TValue), flags, OnOneByOne);
    }

    /// <summary>Removes <paramref name="keys"/>; one that is not in the map is skipped, as <see cref="Delete"/> says false of it.</summary>
    /// <returns>How many elements were removed.</returns>
    /// <exception cref="BpfException">A key was refused. <see cref="BpfException.ElementsDone"/> says how many keys before it were dealt with.</exception>
    public int DeleteBatch(ReadOnlySpan<TKey> keys)
    {
        fixed (TKey* k = keys)
            return MapBatch.Delete(Handle, Features, k, keys.Length, sizeof(TKey), OnOneByOne);
    }

    /// <summary>Every element of the map, read <paramref name="batchSize"/> at a time (more where a hash bucket holds more).</summary>
    public List<KeyValuePair<TKey, TValue>> ReadAll(int batchSize = MapBatch.DefaultBatchSize)
        => MapBatch.ReadAll<TKey, TValue, TValue>(batchSize, MaxEntries, 1, (BpfBatchCursor c, Span<TKey> k, Span<TValue> v, out bool full) => TryBatch(c, k, v, false, out full), (v, i) => v[i]);

    /// <summary>
    /// Every element of the map, removing each as it is read (see <see cref="LookupAndDeleteBatch"/>): what a program adds meanwhile may be read or may stay.
    /// When it throws part way, the elements removed before are lost with it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The map is an array, whose elements cannot be removed.</exception>
    public List<KeyValuePair<TKey, TValue>> ReadAndClear(int batchSize = MapBatch.DefaultBatchSize)
    {
        RequireRemovable();
        return MapBatch.ReadAll<TKey, TValue, TValue>(batchSize, MaxEntries, 1, (BpfBatchCursor c, Span<TKey> k, Span<TValue> v, out bool full) => TryBatch(c, k, v, true, out full), (v, i) => v[i]);
    }

    /// <summary>Stores all of <paramref name="entries"/>, such as a dictionary's, as <see cref="UpdateBatch"/> does.</summary>
    /// <inheritdoc cref="UpdateBatch" path="/exception"/>
    public void UpdateMany(IEnumerable<KeyValuePair<TKey, TValue>> entries, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        var (keys, values) = MapBatch.Split(entries);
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
        if (values.Length < keys.Length)
            throw new ArgumentException($"There is room for {keys.Length} keys and only {values.Length} values.", nameof(values));
        fixed (TKey* k = keys)
        fixed (TValue* v = values)
            return MapBatch.Read(Handle, Features, cursor, delete, k, v, keys.Length, sizeof(TKey), sizeof(TValue), out tooSmall, OnOneByOne);
    }

    private void RequireRemovable()
    {
        if (BpfMapTypes.IsArray(Type))
            throw new InvalidOperationException($"The elements of a {Type} map cannot be removed: read it with LookupBatch or ReadAll.");
    }

    /// <summary>Pins the map at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it and what it holds.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>
    /// Opens the map pinned at <paramref name="path"/>. Its type has to be one with keys and values (not a per-CPU one, which is
    /// <see cref="BpfPerCpuMap{TKey,TValue}"/>), and <typeparamref name="TKey"/> and <typeparamref name="TValue"/> the size of its keys and values.
    /// </summary>
    public static BpfMap<TKey, TValue> Open(string path, BpfMapAccess access = BpfMapAccess.ReadWrite) => BpfObjectMap.Open(path, access, map =>
    {
        var view = map.AsTyped<TKey, TValue>();
        view.OwnsHandle = true;
        return view;
    });

    /// <summary>
    /// Opens the map <paramref name="map"/> is a descriptor of, as <see cref="BpfObjectMap.Open(SafeHandle)"/> does: the result owns a duplicate of it, and the
    /// caller keeps <paramref name="map"/>. The type and sizes are checked as for <see cref="Open(string, BpfMapAccess)"/>.
    /// </summary>
    public static BpfMap<TKey, TValue> Open(SafeHandle map) => BpfObjectMap.Open(map, opened =>
    {
        var view = opened.AsTyped<TKey, TValue>();
        view.OwnsHandle = true;
        return view;
    });

    /// <summary>
    /// Closes the map's fd, for a map made by <see cref="Create"/> or opened by <see cref="Open(string, BpfMapAccess)"/> or <see cref="Open(SafeHandle)"/>; on a
    /// view of a <see cref="BpfObject"/>'s map it does nothing. A pin or a program that uses the map keeps it.
    /// </summary>
    public void Dispose()
    {
        if (OwnsHandle)
            Handle.Dispose();
    }
}

/// <summary>Which map types need a wrapper other than <see cref="BpfMap{TKey,TValue}"/>.</summary>
internal static class BpfMapTypes
{
    internal static bool IsSequence(BpfMapType type) => type is BpfMapType.Queue or BpfMapType.Stack;

    /// <summary>The arrays of values, whose elements are all there from the start and cannot be removed.</summary>
    internal static bool IsArray(BpfMapType type) => type is BpfMapType.Array or BpfMapType.PerCpuArray;

    internal static bool IsPerCpu(BpfMapType type) =>
        type is BpfMapType.PerCpuHash or BpfMapType.PerCpuArray or BpfMapType.LruPerCpuHash or BpfMapType.PerCpuCgroupStorage;
}
