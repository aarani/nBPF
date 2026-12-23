using System.Runtime.InteropServices;
using System.Text;

namespace Nbpf.Core.Native;

/// <summary>Attr for BPF_OBJ_PIN and BPF_OBJ_GET.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ObjAttr
{
    public ulong Pathname;  // user-space pointer to a NUL-terminated path
    public uint BpfFd;      // pin: the object; get: 0
    public uint FileFlags;  // get: BPF_F_RDONLY / BPF_F_WRONLY for a map
}

/// <summary>Attr for BPF_LINK_DETACH.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkDetachAttr
{
    public uint LinkFd;
}

internal static unsafe partial class BpfSyscall
{
    /// <summary>BPF_OBJ_PIN: 0, or the negated errno.</summary>
    internal static int TryObjPin(BpfFdHandle handle, string path)
    {
        fixed (byte* pathPtr = NulTerminated(path))
        {
            var attr = new ObjAttr { Pathname = (ulong)pathPtr, BpfFd = (uint)handle.Fd };
            return Invoke(BpfCmd.ObjPin, ref attr);
        }
    }

    /// <summary>BPF_OBJ_GET: the new fd, or the negated errno.</summary>
    internal static int TryObjGet(string path, uint fileFlags)
    {
        fixed (byte* pathPtr = NulTerminated(path))
        {
            var attr = new ObjAttr { Pathname = (ulong)pathPtr, FileFlags = fileFlags };
            return Invoke(BpfCmd.ObjGet, ref attr);
        }
    }

    /// <summary>BPF_OBJ_GET_INFO_BY_FD without error interpretation: 0, or the negated errno. What the kernel does not fill stays zero.</summary>
    internal static int TryGetInfo(BpfFdHandle handle, Span<byte> info)
    {
        fixed (byte* infoPtr = info)
        {
            var attr = new ObjInfoByFdAttr { BpfFd = (uint)handle.Fd, InfoLen = (uint)info.Length, Info = (ulong)infoPtr };
            return Invoke(BpfCmd.ObjGetInfoByFd, ref attr);
        }
    }

    /// <summary>BPF_LINK_DETACH: 0, or the negated errno.</summary>
    internal static int TryLinkDetach(BpfLinkHandle link)
    {
        var attr = new LinkDetachAttr { LinkFd = (uint)link.Fd };
        return Invoke(BpfCmd.LinkDetach, ref attr);
    }

    private static byte[] NulTerminated(string text)
    {
        var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
        Encoding.UTF8.GetBytes(text, bytes);
        return bytes;
    }
}
