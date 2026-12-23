using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core.Maps;

/// <summary>
/// The cgroups of a cgroup array (<c>BPF_MAP_TYPE_CGROUP_ARRAY</c>), which programs test a task or a packet against (<c>bpf_current_task_under_cgroup</c>,
/// <c>bpf_skb_under_cgroup</c>). Cgroup v2 only. An entry cannot be read back.
/// </summary>
public sealed unsafe class BpfCgroupArray
{
    public BpfMapHandle Handle { get; }
    public uint MaxEntries { get; }

    internal BpfCgroupArray(BpfMapHandle handle, uint maxEntries)
    {
        Handle = handle;
        MaxEntries = maxEntries;
    }

    /// <summary>Puts the cgroup whose directory is <paramref name="cgroupPath"/> at <paramref name="index"/>.</summary>
    public void Set(uint index, string cgroupPath)
    {
        using var directory = BpfStorageKey.Cgroup(cgroupPath);
        Set(index, directory);
    }

    /// <summary>Puts the cgroup <paramref name="directory"/> is an open descriptor of at <paramref name="index"/>.</summary>
    public void Set(uint index, SafeHandle directory)
    {
        using var fd = new BpfFd(directory);
        var value = fd.Value;
        BpfSyscall.UpdateElem(Handle, &index, &value, MapUpdateFlags.Any);
    }

    /// <summary>Empties <paramref name="index"/>; false when it was empty already.</summary>
    public bool Remove(uint index) => BpfSyscall.DeleteElem(Handle, &index);
}
