using System.Runtime.InteropServices;
using Nbpf.Core.Maps;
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
        return FromHandle(handle, Path.GetFullPath(path));
    }

    /// <summary>
    /// Opens the map <paramref name="map"/> is a descriptor of: one this process holds, or was passed, over a Unix socket (<c>SCM_RIGHTS</c>), say, by a process that
    /// made or opened the map. The result owns a descriptor of its own, a duplicate: <paramref name="map"/> stays the caller's, to close when it likes (a received
    /// descriptor is wrapped as <c>new SafeFileHandle(fd, ownsHandle: true)</c>). What the map may be used for is what the descriptor was opened for: a map opened
    /// read-only (<see cref="BpfMapAccess.ReadOnly"/>) stays so. Dispose the result to close its descriptor. Until Linux 5.19, <c>kernel.unprivileged_bpf_disabled</c>
    /// refuses a process without <c>CAP_BPF</c> every command on the map.
    /// </summary>
    /// <exception cref="BpfException">The descriptor is not of a map.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="map"/> is closed.</exception>
    public static BpfObjectMap Open(SafeHandle map)
    {
        var handle = Duplicate(map);
        try
        {
            BpfFs.RequireMap(handle.Fd);
            var flags = Libc.fcntl(handle.Fd, Libc.F_GETFL, 0);
            if (flags < 0)
                throw new BpfException($"fcntl(F_GETFL) of the descriptor failed with errno {Marshal.GetLastPInvokeError()}.", Marshal.GetLastPInvokeError());
            handle.Access = (flags & Libc.O_ACCMODE) switch
            {
                Libc.O_RDONLY => BpfMapAccess.ReadOnly,
                Libc.O_WRONLY => BpfMapAccess.WriteOnly,
                _ => BpfMapAccess.ReadWrite,
            };
        }
        catch
        {
            handle.Dispose();
            throw;
        }

        return FromHandle(handle, pinnedPath: null);
    }

    /// <summary>A descriptor of the map's own for what <paramref name="map"/> is one of.</summary>
    private static BpfMapHandle Duplicate(SafeHandle map)
    {
        using var source = new BpfFd(map);
        var fd = Libc.fcntl(source.Value, Libc.F_DUPFD_CLOEXEC, 3); // not where stdin, stdout or stderr belong
        if (fd < 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            throw new BpfException($"Duplicating the descriptor failed with errno {errno}.", errno);
        }

        var handle = new BpfMapHandle();
        handle.SetFd(fd);
        return handle;
    }

    /// <summary>The map of <paramref name="handle"/>, with its type and sizes as the kernel has them. Takes the handle, and closes it if that fails.</summary>
    private static BpfObjectMap FromHandle(BpfMapHandle handle, string? pinnedPath)
    {
        try
        {
            var info = BpfMapInfo.Read(handle);
            var spec = new BpfMapSpec(info.Name, info.Type, info.KeySize, info.ValueSize, info.MaxEntries, (BpfMapCreateFlags)info.Flags, InitialValue: null, Freeze: false) { MapExtra = info.MapExtra };
            return new BpfObjectMap(spec, handle) { _ownsHandle = true, PinnedPath = pinnedPath };
        }
        catch (BpfPermissionException e) when (pinnedPath is null)
        {
            handle.Dispose();
            // A pin says this when it is opened; a descriptor, at the first thing asked of it.
            throw new BpfPermissionException("BPF_OBJ_GET_INFO_BY_FD", e.Errno, BpfFs.PermissionHint());
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    internal void SetPinned(string path) => PinnedPath = path;

    /// <summary>Opens a map as <see cref="Open(string, BpfMapAccess)"/> does and gives the view of it <paramref name="view"/> makes the fd, so disposing the view closes it.</summary>
    internal static TView Open<TView>(string path, BpfMapAccess access, Func<BpfObjectMap, TView> view) => Give(Open(path, access), view);

    /// <summary>The same of a map opened from a descriptor, as <see cref="Open(SafeHandle)"/> does.</summary>
    internal static TView Open<TView>(SafeHandle descriptor, Func<BpfObjectMap, TView> view) => Give(Open(descriptor), view);

    private static TView Give<TView>(BpfObjectMap map, Func<BpfObjectMap, TView> view)
    {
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
    /// Closes a map the caller has to close: one opened with <see cref="Open(string, BpfMapAccess)"/> or <see cref="Open(SafeHandle)"/>, or made with <see cref="Maps.BpfMapOfMaps{TKey}.CreateInner"/> (which the kernel
    /// keeps for as long as a map of maps holds it). A map of a <see cref="BpfObject"/> is the object's to close, and this does nothing.
    /// </summary>
    public void Dispose()
    {
        if (_ownsHandle)
            Release();
    }
}
