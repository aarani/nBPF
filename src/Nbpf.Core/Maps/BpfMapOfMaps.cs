using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Maps;

/// <summary>
/// An array or hash of maps (<c>BPF_MAP_TYPE_ARRAY_OF_MAPS</c>, <c>HASH_OF_MAPS</c>, 4.12): programs look an inner map up in it and then use that. Only
/// the host changes which maps it holds, and a change is complete once every program that could see the old map has finished.
///
/// <para>The batch operations read the kernel's ids of the inner maps and take maps to put in; a kernel without the batch commands of these types (before 5.19) does
/// the same one key at a time.</para>
/// </summary>
public sealed unsafe class BpfMapOfMaps<TKey> where TKey : unmanaged
{
    private readonly BpfObjectMap _map;

    /// <summary>What says whether the kernel has the batch commands; tests give one that says it has not.</summary>
    internal IKernelFeatures Features { get; set; } = KernelFeatures.Running;

    /// <summary>Called when a batch operation is done one key at a time for want of the batch command.</summary>
    internal Action? OnOneByOne { get; init; }

    internal BpfMapOfMaps(BpfObjectMap map) => _map = map;

    public BpfMapHandle Handle => _map.Handle;
    public BpfMapType Type => _map.Type;
    public uint MaxEntries => _map.MaxEntries;

    /// <summary>
    /// A new, empty map of the shape this one's inner maps have, to fill and <see cref="Set(in TKey, BpfObjectMap, MapUpdateFlags)"/>. Dispose it when done
    /// with it: a map this one holds stays.
    /// </summary>
    public BpfObjectMap CreateInner(string name = "inner")
    {
        var template = _map.Inner ?? throw new InvalidOperationException($"Map '{_map.Name}' has no template for its inner maps.");
        var inner = BpfObject.CreateMap(template.Spec with { Name = name }, mmap: false, _map.Btf, btfError: null);
        inner.Own();
        return inner;
    }

    public void Set(in TKey key, BpfObjectMap inner, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        ArgumentNullException.ThrowIfNull(inner);
        Set(in key, inner.Handle, flags);
    }

    /// <summary>Puts the map <paramref name="inner"/> is a descriptor of at <paramref name="key"/>.</summary>
    public void Set(in TKey key, SafeHandle inner, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        using var fd = new BpfFd(inner);
        var value = fd.Value;
        fixed (TKey* k = &key)
            BpfSyscall.UpdateElem(Handle, k, &value, flags);
    }

    public bool Remove(in TKey key)
    {
        fixed (TKey* k = &key)
            return BpfSyscall.DeleteElem(Handle, k);
    }

    /// <summary>The kernel's id of the map at <paramref name="key"/>; false when there is none.</summary>
    public bool TryGetInnerId(in TKey key, out uint mapId)
    {
        uint id = 0;
        bool found;
        fixed (TKey* k = &key)
            found = BpfSyscall.LookupElem(Handle, k, &id);
        mapId = id;
        return found;
    }

    /// <summary>
    /// Reads the next keys that hold a map, and the maps' ids, as many as <paramref name="keys"/> and <paramref name="mapIds"/> have room for at most, from where
    /// <paramref name="cursor"/> is. Call until <see cref="BpfBatchCursor.IsComplete"/>; a call can give fewer than there is room for before that, and the last
    /// may give none.
    /// </summary>
    /// <returns>How many elements were written.</returns>
    /// <exception cref="ArgumentException"><paramref name="keys"/> is empty, <paramref name="mapIds"/> is shorter than it, or the cursor is another map's.</exception>
    /// <exception cref="BpfException">With <see cref="BpfException.Errno"/> 28 (ENOSPC), a bucket of the hash of maps holds more elements than there is room for:
    /// call again with longer buffers and the same cursor.</exception>
    public int LookupBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<uint> mapIds) => Batch(cursor, keys, mapIds, delete: false);

    /// <summary><see cref="LookupBatch"/> that also takes the maps out of this one; in an array of maps their slots are then empty.</summary>
    /// <inheritdoc cref="LookupBatch" path="/exception"/>
    public int LookupAndDeleteBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<uint> mapIds) => Batch(cursor, keys, mapIds, delete: true);

    /// <summary>Puts the map <c>inners[i]</c> is a descriptor of at <c>keys[i]</c>, in order.</summary>
    /// <remarks><c>flags</c> is as for <see cref="Set(in TKey, BpfObjectMap, MapUpdateFlags)"/>, of every element; anything but <see cref="MapUpdateFlags.Any"/> is done one element at a time.</remarks>
    /// <exception cref="BpfException">An element was refused. The ones before it are stored, and <see cref="BpfException.ElementsDone"/> says how many they are.</exception>
    public void SetBatch(ReadOnlySpan<TKey> keys, ReadOnlySpan<SafeHandle> inners, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        if (inners.Length != keys.Length)
            throw new ArgumentException($"There are {keys.Length} keys and {inners.Length} maps.", nameof(inners));

        var fds = new int[inners.Length];
        var held = new SafeHandle?[inners.Length];
        try
        {
            for (var i = 0; i < inners.Length; i++)
            {
                var inner = inners[i] ?? throw new ArgumentException($"Map {i} is null.", nameof(inners));
                var added = false;
                inner.DangerousAddRef(ref added); // keeps the descriptor open for the call, as BpfFd does for one
                held[i] = inner;
                fds[i] = (int)inner.DangerousGetHandle();
            }

            fixed (TKey* k = keys)
            fixed (int* v = fds)
                MapBatch.Update(Handle, Features, k, v, keys.Length, sizeof(TKey), sizeof(int), flags, OnOneByOne);
        }
        finally
        {
            foreach (var handle in held)
                handle?.DangerousRelease();
        }
    }

    /// <summary>Takes out the maps at <paramref name="keys"/>; a key with none is skipped, as <see cref="Remove"/> says false of it.</summary>
    /// <returns>How many maps were taken out.</returns>
    /// <exception cref="BpfException">A key was refused. <see cref="BpfException.ElementsDone"/> says how many keys before it were dealt with.</exception>
    public int RemoveBatch(ReadOnlySpan<TKey> keys)
    {
        fixed (TKey* k = keys)
            return MapBatch.Delete(Handle, Features, k, keys.Length, sizeof(TKey), OnOneByOne);
    }

    /// <summary>Every key that holds a map, with the map's id, read <paramref name="batchSize"/> at a time (more where a hash bucket holds more).</summary>
    public List<KeyValuePair<TKey, uint>> ReadAll(int batchSize = MapBatch.DefaultBatchSize)
        => MapBatch.ReadAll<TKey, uint, uint>(batchSize, MaxEntries, 1, (BpfBatchCursor c, Span<TKey> k, Span<uint> v, out bool full) => TryBatch(c, k, v, false, out full), (v, i) => v[i]);

    /// <summary>Every key that holds a map, with the map's id, taking each map out as it is read. When it throws part way, what was read before is lost with it.</summary>
    public List<KeyValuePair<TKey, uint>> ReadAndClear(int batchSize = MapBatch.DefaultBatchSize)
        => MapBatch.ReadAll<TKey, uint, uint>(batchSize, MaxEntries, 1, (BpfBatchCursor c, Span<TKey> k, Span<uint> v, out bool full) => TryBatch(c, k, v, true, out full), (v, i) => v[i]);

    /// <summary>Puts all of <paramref name="entries"/> in, as <see cref="SetBatch"/> does.</summary>
    /// <inheritdoc cref="SetBatch" path="/exception"/>
    public void SetMany(IEnumerable<KeyValuePair<TKey, BpfObjectMap>> entries, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        var (keys, maps) = MapBatch.Split(entries);
        SetBatch(keys, Array.ConvertAll(maps, m => (SafeHandle)m.Handle), flags);
    }

    /// <summary>Takes out the maps at all of <paramref name="keys"/>, as <see cref="RemoveBatch"/> does.</summary>
    /// <returns>How many maps were taken out.</returns>
    /// <inheritdoc cref="RemoveBatch" path="/exception"/>
    public int RemoveMany(IEnumerable<TKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return RemoveBatch(keys.ToArray());
    }

    private int Batch(BpfBatchCursor cursor, Span<TKey> keys, Span<uint> mapIds, bool delete)
    {
        var count = TryBatch(cursor, keys, mapIds, delete, out var tooSmall);
        return tooSmall ? throw MapBatch.BucketTooBig(keys.Length) : count;
    }

    private int TryBatch(BpfBatchCursor cursor, Span<TKey> keys, Span<uint> mapIds, bool delete, out bool tooSmall)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        if (keys.IsEmpty)
            throw new ArgumentException("There is no room for a key.", nameof(keys));
        if (mapIds.Length < keys.Length)
            throw new ArgumentException($"There is room for {keys.Length} keys and only {mapIds.Length} ids.", nameof(mapIds));
        fixed (TKey* k = keys)
        fixed (uint* v = mapIds)
            return MapBatch.Read(Handle, Features, cursor, delete, k, v, keys.Length, sizeof(TKey), sizeof(uint), out tooSmall, OnOneByOne);
    }
}
