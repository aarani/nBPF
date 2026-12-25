using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Maps;

/// <summary>
/// A queue or a stack map (<c>QUEUE</c>, <c>STACK</c>): values in an order, with no keys. A queue gives the oldest value first and a stack the newest; the host and the
/// programs push to it and take from it alike.
/// </summary>
public sealed unsafe class BpfSequenceMap<TValue> : IDisposable
    where TValue : unmanaged
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }
    public uint MaxEntries { get; }

    /// <summary>True for a map this view made or opened, which disposing it closes; a view of a map of an object leaves it to the object.</summary>
    internal bool OwnsHandle { get; set; }

    internal BpfSequenceMap(BpfMapHandle handle, BpfMapType type, uint maxEntries)
    {
        Handle = handle;
        Type = type;
        MaxEntries = maxEntries;
    }

    /// <summary>
    /// Adds <paramref name="value"/> (at the back of a queue, on top of a stack). When the map is full the kernel refuses it, which throws, unless <paramref name="flags"/> is
    /// <see cref="MapUpdateFlags.Exist"/>, which makes room by dropping the oldest value.
    /// </summary>
    public void Push(in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        fixed (TValue* v = &value)
        {
            BpfSyscall.UpdateElem(Handle, null, v, flags);
        }
    }

    /// <summary>Copies the value that <see cref="TryPop"/> would give, and leaves it in the map. False when the map is empty.</summary>
    public bool TryPeek(out TValue value)
    {
        fixed (TValue* v = &value)
        {
            return BpfSyscall.LookupElem(Handle, null, v);
        }
    }

    /// <summary>Takes the oldest value out of a queue, or the newest off a stack. False when the map is empty.</summary>
    public bool TryPop(out TValue value)
    {
        fixed (TValue* v = &value)
        {
            return BpfSyscall.LookupAndDeleteElem(Handle, null, v);
        }
    }

    /// <summary>Pins the map at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it and what it holds.</summary>
    public void Pin(string path) => BpfFs.Pin(Handle, path);

    /// <summary>Opens the queue or stack pinned at <paramref name="path"/>; <typeparamref name="TValue"/> must be the size of its values.</summary>
    public static BpfSequenceMap<TValue> Open(string path, BpfMapAccess access = BpfMapAccess.ReadWrite) => BpfObjectMap.Open(path, access, map =>
    {
        var view = map.AsSequence<TValue>();
        view.OwnsHandle = true;
        return view;
    });

    /// <summary>
    /// Opens the queue or stack <paramref name="map"/> is a descriptor of, as <see cref="BpfObjectMap.Open(SafeHandle)"/> does: the result owns a duplicate of it,
    /// and the caller keeps <paramref name="map"/>. <typeparamref name="TValue"/> must be the size of its values.
    /// </summary>
    public static BpfSequenceMap<TValue> Open(SafeHandle map) => BpfObjectMap.Open(map, opened =>
    {
        var view = opened.AsSequence<TValue>();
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
