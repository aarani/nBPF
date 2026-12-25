using Nbpf.Core.Native;

namespace Nbpf.Core.ObjectFile;

public sealed partial class BpfObjectMap : IDisposable
{
    private bool _ownsHandle;

    /// <summary>Where the map is pinned, when the loader or <see cref="Pin"/> pinned it or it was opened from a pin; null otherwise.</summary>
    public string? PinnedPath { get; private set; }

    /// <summary>True when the loader took the map that was pinned already instead of making one, with whatever it holds (see <see cref="BpfLoadOptions.PinRootPath"/>).</summary>
    public bool Reused { get; internal set; }

    /// <summary>Pins the map at <paramref name="path"/> on a BPF filesystem (see <see cref="BpfFs"/>), which keeps it and what it holds.</summary>
    public void Pin(string path) => PinnedPath = BpfFs.Pin(Handle, path);

    /// <summary>
    /// Opens the map pinned at <paramref name="path"/>, with its type and sizes as the kernel has them; <see cref="AsTyped{TKey,TValue}"/> and the other
    /// views give it C# types. Dispose it to close the map's fd (the pin keeps the map).
    /// </summary>
    public static BpfObjectMap Open(string path, BpfMapAccess access = BpfMapAccess.ReadWrite)
    {
        if (!Enum.IsDefined(access))
            throw new ArgumentOutOfRangeException(nameof(access), access, "Not a map access.");
        var handle = BpfFs.Get(path, BpfObjectKind.Map, new BpfMapHandle(), (uint)access);
        handle.Access = access;
        return Adopt(handle, Path.GetFullPath(path));
    }

    /// <summary>A map nBPF did not make, of which it asks the kernel the rest. Takes the handle over, and closes it with the map.</summary>
    private static BpfObjectMap Adopt(BpfMapHandle handle, string? pinnedPath)
    {
        try
        {
            var info = BpfMapInfo.Read(handle);
            var spec = new BpfMapSpec(info.Name, info.Type, info.KeySize, info.ValueSize, info.MaxEntries, (BpfMapCreateFlags)info.Flags, InitialValue: null, Freeze: false) { MapExtra = info.MapExtra };
            return new BpfObjectMap(spec, handle) { _ownsHandle = true, PinnedPath = pinnedPath };
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    internal void SetPinned(string path) => PinnedPath = path;

    /// <summary>Opens a map as <see cref="Open"/> does and gives the view of it <paramref name="view"/> makes the fd, so disposing the view closes it.</summary>
    internal static TView Open<TView>(string path, BpfMapAccess access, Func<BpfObjectMap, TView> view)
    {
        var map = Open(path, access);
        try
        {
            var made = view(map);
            map._ownsHandle = false;
            return made;
        }
        catch
        {
            map.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Closes a map the caller has to close: one opened with <see cref="Open"/>, or made with <see cref="Maps.BpfMapOfMaps{TKey}.CreateInner"/> (which the kernel
    /// keeps for as long as a map of maps holds it). A map of a <see cref="BpfObject"/> is the object's to close, and this does nothing.
    /// </summary>
    public void Dispose()
    {
        if (_ownsHandle)
            Release();
    }
}
