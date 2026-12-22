using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// A typed BPF map: create, element CRUD and key enumeration. A per-CPU map has its own
/// type, <see cref="BpfPerCpuMap{TKey, TValue}"/>, and a queue or stack <see cref="BpfSequenceMap{TValue}"/>;
/// batch operations are not built (issue #52).
/// </summary>
public sealed unsafe class BpfMap<TKey, TValue> : IDisposable
    where TKey : unmanaged
    where TValue : unmanaged
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }
    public uint MaxEntries { get; }

    private readonly bool _ownsHandle;

    internal BpfMap(BpfMapHandle handle, BpfMapType type, uint maxEntries, bool ownsHandle)
    {
        _ownsHandle = ownsHandle;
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
    /// Walks the map with GET_NEXT_KEY. Two syscalls per entry — fine for small
    /// maps; batch lookup will replace this for bulk reads.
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

    /// <summary>Closes the map's fd if this instance created it; on a view of a <see cref="ObjectFile.BpfObject"/>'s map it does nothing.</summary>
    public void Dispose()
    {
        if (_ownsHandle)
            Handle.Dispose();
    }
}

/// <summary>Which map types need a wrapper other than <see cref="BpfMap{TKey,TValue}"/>.</summary>
internal static class BpfMapTypes
{
    internal static bool IsSequence(BpfMapType type) => type is BpfMapType.Queue or BpfMapType.Stack;

    // 21 is BPF_MAP_TYPE_PERCPU_CGROUP_STORAGE, which BpfMapType does not name but a cast can pass.
    internal static bool IsPerCpu(BpfMapType type) =>
        type is BpfMapType.PerCpuHash or BpfMapType.PerCpuArray or BpfMapType.LruPerCpuHash or (BpfMapType)21;
}
