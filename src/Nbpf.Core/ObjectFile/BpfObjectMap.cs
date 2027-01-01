using Nbpf.Core.Maps;
using Nbpf.Core.Native;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// One map created while loading a <see cref="BpfObject"/>. Untyped, because the
/// key/value shapes only exist in the object's BTF at this point; the generated
/// skeleton (or <see cref="AsTyped{TKey,TValue}"/>) supplies the C# view.
/// The owning <see cref="BpfObject"/> controls the fd's lifetime; an inner map made
/// by <see cref="Maps.BpfMapOfMaps{TKey}.CreateInner"/> is the caller's to dispose.
/// </summary>
public sealed partial class BpfObjectMap
{
    public string Name { get; }
    public BpfMapType Type { get; }
    public uint KeySize { get; }
    public uint ValueSize { get; }
    public uint MaxEntries { get; }
    public BpfMapHandle Handle { get; }

    /// <summary>The flags the map was created with (<c>BPF_F_NO_PREALLOC</c> and the rest: the kernel's <c>map_flags</c>), as the object asked for them.</summary>
    public uint Flags { get; }

    /// <summary>The memory of a global-data section (<c>.rodata*</c>, <c>.data*</c>, <c>.bss*</c>); null for any other map.</summary>
    internal GlobalSection? Section { get; set; }

    /// <summary>Where the fallbacks of this map's views are reported.</summary>
    internal Action<BpfFallback>? OnFallback { get; set; }

    private int _reportedOneByOne;

    /// <summary>Says, once for the map, that its batch operations are done one key at a time.</summary>
    internal void ReportOneByOne()
    {
        if (OnFallback is { } report && Interlocked.Exchange(ref _reportedOneByOne, 1) == 0)
            report(new BpfFallback(BpfFallbackKind.MapOperationsOneByOne, Name,
                $"Map '{Name}' is read and written one key at a time, as this kernel has no batch command for it (BPF_MAP_LOOKUP_BATCH and the others, Linux 5.6)."));
    }

    internal BpfObjectMap(in BpfMapSpec spec, BpfMapHandle handle)
    {
        Flags = (uint)spec.Flags;
        Inner = spec.Inner;
        MapExtra = spec.MapExtra;
        Name = spec.Name;
        Type = spec.Type;
        KeySize = spec.KeySize;
        ValueSize = spec.ValueSize;
        MaxEntries = spec.MaxEntries;
        Handle = handle;
    }

    /// <summary>
    /// A typed view over this map. The sizes of <typeparamref name="TKey"/> and
    /// <typeparamref name="TValue"/> must match the map's BTF-declared sizes —
    /// a mismatch would silently corrupt keys or values, so it throws instead.
    /// The view shares this map's fd, which stays the owning <see cref="BpfObject"/>'s:
    /// disposing the view does nothing.
    /// </summary>
    public unsafe BpfMap<TKey, TValue> AsTyped<TKey, TValue>()
        where TKey : unmanaged where TValue : unmanaged
    {
        if (Type is BpfMapType.BloomFilter)
            throw new InvalidOperationException($"Map '{Name}' is a bloom filter, which has no keys: use AsBloomFilter<TValue>().");
        // The kernel gives a per-CPU map's value for every CPU in one lookup, which a buffer of one value would not hold.
        if (BpfMapTypes.IsSequence(Type))
            throw new InvalidOperationException($"Map '{Name}' is a {Type} map, which has no keys: use AsSequence<TValue>().");
        if (Type == BpfMapType.RingBuf)
            throw new InvalidOperationException($"Map '{Name}' is a ring buffer, which has no keys: use AsRingBuf<TEvent>().");
        if (BpfMapTypes.IsPerCpu(Type))
            throw new InvalidOperationException($"Map '{Name}' is a {Type} map, which has a copy of each value for every CPU: use AsPerCpu<TKey, TValue>().");
        if (sizeof(TKey) != KeySize)
            throw new ArgumentException(
                $"Map '{Name}' has {KeySize}-byte keys, but {typeof(TKey).Name} is {sizeof(TKey)} bytes.");
        if (sizeof(TValue) != ValueSize)
            throw new ArgumentException(
                $"Map '{Name}' has {ValueSize}-byte values, but {typeof(TValue).Name} is {sizeof(TValue)} bytes.");

        return new BpfMap<TKey, TValue>(Handle, Type, MaxEntries, ownsHandle: false) { OnOneByOne = ReportOneByOne };
    }

    /// <summary>
    /// A typed view over this queue or stack, to push values to it and take them from it. The size of <typeparamref name="TValue"/> must be the map's.
    /// </summary>
    public unsafe Maps.BpfSequenceMap<TValue> AsSequence<TValue>() where TValue : unmanaged
    {
        if (!BpfMapTypes.IsSequence(Type))
            throw new InvalidOperationException($"Map '{Name}' is a {Type} map, not a queue or a stack.");
        if (sizeof(TValue) != ValueSize)
            throw new ArgumentException(
                $"Map '{Name}' has {ValueSize}-byte values, but {typeof(TValue).Name} is {sizeof(TValue)} bytes.");

        return new Maps.BpfSequenceMap<TValue>(Handle, Type, MaxEntries);
    }

    /// <summary>
    /// A typed view over this per-CPU map (a per-CPU array or hash, or a per-CPU LRU hash), whose values come as one copy for each CPU. The sizes are checked as
    /// they are for <see cref="AsTyped{TKey,TValue}"/>.
    /// </summary>
    public unsafe Maps.BpfPerCpuMap<TKey, TValue> AsPerCpu<TKey, TValue>()
        where TKey : unmanaged where TValue : unmanaged
    {
        if (!BpfMapTypes.IsPerCpu(Type))
            throw new InvalidOperationException($"Map '{Name}' is a {Type} map, not a per-CPU one: use AsTyped<TKey, TValue>().");
        if (sizeof(TKey) != KeySize)
            throw new ArgumentException(
                $"Map '{Name}' has {KeySize}-byte keys, but {typeof(TKey).Name} is {sizeof(TKey)} bytes.");
        if (sizeof(TValue) != ValueSize)
            throw new ArgumentException(
                $"Map '{Name}' has {ValueSize}-byte values, but {typeof(TValue).Name} is {sizeof(TValue)} bytes.");

        return new Maps.BpfPerCpuMap<TKey, TValue>(Handle, Type, MaxEntries) { OnOneByOne = ReportOneByOne };
    }

    /// <summary>
    /// The consumer of this ring buffer map, for the events the object's programs write into it. It shares this
    /// map's fd, so it must not outlive the owning <see cref="BpfObject"/>. It is the caller's to dispose, which
    /// releases its own mappings only, and there is one at a time.
    /// </summary>
    /// <exception cref="InvalidOperationException">The consumer this map gave before is not disposed.</exception>
    public BpfRingBuf<TEvent> AsRingBuf<TEvent>() where TEvent : unmanaged => AsRingBuf<TEvent>(ownsHandle: false);

    internal BpfRingBuf<TEvent> AsRingBuf<TEvent>(bool ownsHandle) where TEvent : unmanaged
    {
        if (Type != BpfMapType.RingBuf)
            throw new InvalidOperationException($"Map '{Name}' is a {Type} map, not a ring buffer.");
        return Take("a ring buffer consumer", released => BpfRingBuf<TEvent>.Wrap(Handle, MaxEntries, ownsHandle, released));
    }

    // Set while a consumer or producer this map gave (AsRingBuf, AsPerfBuffer, AsUserRingBuf) is not disposed. A map is of one type, so of one of them.
    private int _taken;

    /// <summary>
    /// Gives what <paramref name="open"/> makes the map to itself: two consumers would each take the other's records (and a second perf buffer the
    /// first's entries), and two producers would write over each other. <paramref name="open"/> is handed what gives the map back.
    /// </summary>
    private T Take<T>(string what, Func<Action, T> open)
    {
        if (Interlocked.Exchange(ref _taken, 1) != 0)
            throw new InvalidOperationException($"Map '{Name}' has {what} that is not disposed: there is one at a time. Use that one, or dispose it first.");
        try
        {
            return open(() => Volatile.Write(ref _taken, 0));
        }
        catch
        {
            Volatile.Write(ref _taken, 0);
            throw;
        }
    }
}
