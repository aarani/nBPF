using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Maps;

/// <summary>
/// A typed per-CPU BPF map (<c>PERCPU_ARRAY</c>, <c>PERCPU_HASH</c>, <c>LRU_PERCPU_HASH</c>): every key has one copy of its value for each possible CPU, and a program that
/// counts keeps its own copy, with no atomic operation. The kernel's lookup gives the host all the copies at once, one per CPU in CPU order, each padded to a multiple of 8
/// bytes in the buffer; a value is an array here, <see cref="CpuCount"/> long, with the copy of CPU <c>n</c> at index <c>n</c>.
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

    /// <summary>Pins the map at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it and what it holds.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>Opens the per-CPU map pinned at <paramref name="path"/>; the sizes are checked as for <see cref="BpfMap{TKey,TValue}.Open"/>.</summary>
    public static BpfPerCpuMap<TKey, TValue> Open(string path, BpfMapAccess access = BpfMapAccess.ReadWrite) => BpfObjectMap.Open(path, access, map =>
    {
        var view = map.AsPerCpu<TKey, TValue>();
        view.OwnsHandle = true;
        return view;
    });

    /// <summary>Closes the map's fd, for a map opened by <see cref="Open"/>; a view of a map of an object leaves it to the object.</summary>
    public void Dispose()
    {
        if (OwnsHandle)
            Handle.Dispose();
    }
}
