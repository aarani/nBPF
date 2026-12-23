using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Maps;

/// <summary>
/// An array or hash of maps (<c>BPF_MAP_TYPE_ARRAY_OF_MAPS</c>, <c>HASH_OF_MAPS</c>, 4.12): programs look an inner map up in it and then use that. Only
/// the host changes which maps it holds, and a change is complete once every program that could see the old map has finished.
/// </summary>
public sealed unsafe class BpfMapOfMaps<TKey> where TKey : unmanaged
{
    private readonly BpfObjectMap _map;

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
}
