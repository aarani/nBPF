using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>Base SafeHandle over a BPF file descriptor.</summary>
public abstract partial class BpfFdHandle : SafeHandle
{
    protected BpfFdHandle() : base(invalidHandleValue: (nint)(-1), ownsHandle: true) { }

    public override bool IsInvalid => (int)handle < 0;

    /// <summary>The raw fd. Valid only while the handle is alive; do not close it yourself.</summary>
    /// <exception cref="ObjectDisposedException">The handle is closed, so its number may already be something else's, or it never held an fd.</exception>
    public int Fd
    {
        get
        {
            // IsClosed stays false after Dispose while a DangerousAddRef keeps the fd open.
            ObjectDisposedException.ThrowIf(IsClosed || IsInvalid, this);
            return (int)handle;
        }
    }

    internal void SetFd(int fd) => SetHandle(fd);

    protected override bool ReleaseHandle() => close((int)handle) == 0;

    /// <summary>Closes an fd nothing wraps, e.g. a feature probe's throwaway object.</summary>
    internal static void CloseFd(int fd) => close(fd);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int close(int fd);
}

public sealed class BpfMapHandle : BpfFdHandle
{
    /// <summary>What the fd may do with the map: less than reading and writing only for one opened so from a pin.</summary>
    internal BpfMapAccess Access { get; set; }
}
public sealed class BpfProgHandle : BpfFdHandle { }
public sealed class BpfLinkHandle : BpfFdHandle { }

/// <summary>BTF loaded into the kernel (BPF_BTF_LOAD): what maps, programs and, later, kfunc calls name types in.</summary>
public sealed class BpfBtfHandle : BpfFdHandle { }

/// <summary>An open cgroup directory, the target BPF_PROG_ATTACH and cgroup links name.</summary>
internal sealed class CgroupDirHandle : BpfFdHandle { }
