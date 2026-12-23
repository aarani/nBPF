using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// The descriptors that name, to a storage map, what a value belongs to: a socket's handle for socket storage, a file's (<see cref="File.OpenHandle"/>)
/// for inode storage, a pidfd for task storage and a cgroup directory for cgroup storage.
/// </summary>
public static partial class BpfStorageKey
{
    private const long PidfdOpen = 434; // the same number on x86-64 and arm64

    /// <summary>The pidfd (5.3) of a process, the key of its storage in a task storage map.</summary>
    public static SafeHandle Process(int processId)
    {
        var fd = Syscall(PidfdOpen, processId, 0);
        if (fd < 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            throw new BpfException($"pidfd_open({processId}) failed with errno {errno}.", errno);
        }

        return new SafeFileHandle((nint)fd, ownsHandle: true);
    }

    /// <summary>An open cgroup directory, the key of the cgroup's storage and what a cgroup array takes.</summary>
    public static unsafe SafeHandle Cgroup(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var fd = Libc.open(path, Libc.O_RDONLY | Libc.O_CLOEXEC);
        if (fd < 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            throw new BpfException($"Opening the cgroup directory '{path}' failed with errno {errno}.", errno);
        }

        return new SafeFileHandle(fd, ownsHandle: true);
    }

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static partial long Syscall(long number, int pid, uint flags);
}

/// <summary>
/// A storage map (socket storage 5.2, inode 5.10, task 5.11, cgroup 6.2): values that belong to kernel objects and go when they do. A program gets an
/// object's value with the matching <c>bpf_*_storage_get</c>; the host names the object by a descriptor of it (<see cref="BpfStorageKey"/>).
/// </summary>
public sealed unsafe class BpfStorageMap<TValue> where TValue : unmanaged
{
    public BpfMapHandle Handle { get; }
    public BpfMapType Type { get; }

    internal BpfStorageMap(BpfMapHandle handle, BpfMapType type)
    {
        Handle = handle;
        Type = type;
    }

    /// <summary>The value of the object <paramref name="owner"/> is a descriptor of; false when it has none.</summary>
    public bool TryGetValue(SafeHandle owner, out TValue value)
    {
        using var fd = new BpfFd(owner);
        var key = fd.Value;
        fixed (TValue* into = &value)
            return BpfSyscall.LookupElem(Handle, &key, into);
    }

    /// <summary>Gives the object <paramref name="owner"/> is a descriptor of a value.</summary>
    public void Update(SafeHandle owner, in TValue value, MapUpdateFlags flags = MapUpdateFlags.Any)
    {
        using var fd = new BpfFd(owner);
        var key = fd.Value;
        fixed (TValue* from = &value)
            BpfSyscall.UpdateElem(Handle, &key, from, flags);
    }

    /// <summary>Removes the object's value; false when it had none.</summary>
    public bool Delete(SafeHandle owner)
    {
        using var fd = new BpfFd(owner);
        var key = fd.Value;
        return BpfSyscall.DeleteElem(Handle, &key);
    }
}
