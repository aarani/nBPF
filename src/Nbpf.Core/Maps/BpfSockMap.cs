using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// The sockets of a sockmap (<c>BPF_MAP_TYPE_SOCKMAP</c>, 4.14), a sockhash (<c>SOCKHASH</c>, 4.18) or a reuseport socket array
/// (<c>REUSEPORT_SOCKARRAY</c>, 4.19). With 8-byte values the kernel answers a lookup with the socket's cookie.
/// </summary>
public sealed unsafe class BpfSockMap<TKey> where TKey : unmanaged
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }
    public uint MaxEntries { get; }
    private readonly uint _valueSize;

    internal BpfSockMap(BpfMapHandle handle, BpfMapType type, uint valueSize, uint maxEntries)
    {
        Handle = handle;
        Type = type;
        MaxEntries = maxEntries;
        _valueSize = valueSize;
    }

    public void Set(in TKey key, Socket socket, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        ArgumentNullException.ThrowIfNull(socket);
        Set(in key, socket.SafeHandle, flags);
    }

    /// <summary>Puts the socket <paramref name="socket"/> is a descriptor of at <paramref name="key"/>.</summary>
    public void Set(in TKey key, SafeHandle socket, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        using var fd = new BpfFd(socket);
        ulong value = (uint)fd.Value; // the low four bytes are all a map with 4-byte values reads
        fixed (TKey* k = &key)
            BpfSyscall.UpdateElem(Handle, k, &value, flags);
    }

    public bool Remove(in TKey key)
    {
        fixed (TKey* k = &key)
            return BpfSyscall.DeleteElem(Handle, k);
    }

    /// <summary>The cookie of the socket at <paramref name="key"/>, for a map with 8-byte values; false when there is none.</summary>
    public bool TryGetCookie(in TKey key, out ulong cookie)
    {
        if (_valueSize != 8)
            throw new InvalidOperationException("Cookies are read from a socket map with 8-byte values.");
        ulong value = 0;
        bool found;
        fixed (TKey* k = &key)
            found = BpfSyscall.LookupElem(Handle, k, &value);
        cookie = value;
        return found && value != 0;
    }
}
