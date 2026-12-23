using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// A bloom filter (<c>BPF_MAP_TYPE_BLOOM_FILTER</c>, 5.16): a set that can say for certain that a value was never added, and otherwise that it probably was.
/// Nothing can be removed from it. <see cref="MaxEntries"/> is the number of values it was sized for.
/// </summary>
public sealed unsafe class BpfBloomFilter<TValue> where TValue : unmanaged
{
    public BpfMapHandle Handle { get; }
    public uint MaxEntries { get; }

    internal BpfBloomFilter(BpfMapHandle handle, uint maxEntries)
    {
        Handle = handle;
        MaxEntries = maxEntries;
    }

    public void Add(in TValue value)
    {
        fixed (TValue* v = &value)
            BpfSyscall.UpdateElem(Handle, null, v, MapUpdateFlags.Any);
    }

    /// <summary>False when <paramref name="value"/> was never added; true when it was, or, now and then, when it was not.</summary>
    public bool MayContain(in TValue value)
    {
        fixed (TValue* v = &value)
            return BpfSyscall.LookupElem(Handle, null, v);
    }
}
