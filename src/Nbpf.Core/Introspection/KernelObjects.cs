using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What listing and opening the kernel's programs, maps, links and BTF by id have in common.</summary>
internal static class KernelObjects
{
    private const int EPERM = 1, ENOENT = 2, EINVAL = 22;

    /// <summary>The kind of object a listing is of: its two commands, and since which release the kernel has them.</summary>
    internal readonly record struct Kind(string Name, BpfCmd NextId, BpfCmd FdById, string Since);

    internal static readonly Kind Programs = new("program", BpfCmd.ProgGetNextId, BpfCmd.ProgGetFdById, "4.13");
    internal static readonly Kind Maps = new("map", BpfCmd.MapGetNextId, BpfCmd.MapGetFdById, "4.13");
    internal static readonly Kind Btf = new("BTF", BpfCmd.BtfGetNextId, BpfCmd.BtfGetFdById, "5.4");
    internal static readonly Kind Links = new("link", BpfCmd.LinkGetNextId, BpfCmd.LinkGetFdById, "5.8");

    /// <summary>The ids there are now, ascending.</summary>
    internal static IReadOnlyList<uint> ListIds(Kind kind)
    {
        var ids = new List<uint>();
        uint last = 0;
        while (true)
        {
            int result = BpfSyscall.TryGetNextId(kind.NextId, last, out uint next);
            if (result == -ENOENT)
                return ids;
            if (result < 0)
                throw Error(kind, kind.NextId, -result);
            ids.Add(last = next);
        }
    }

    /// <summary>An fd of the object with id <paramref name="id"/>, in <paramref name="handle"/>.</summary>
    internal static THandle Open<THandle>(Kind kind, uint id, THandle handle, uint openFlags = 0)
        where THandle : BpfFdHandle
    {
        int result = BpfSyscall.TryGetFdById(kind.FdById, id, openFlags);
        if (result == -ENOENT)
            throw new BpfException($"There is no BPF {kind.Name} with id {id}.", -result);
        if (result < 0)
            throw Error(kind, kind.FdById, -result);
        handle.SetFd(result);
        return handle;
    }

    /// <summary>
    /// What <paramref name="read"/> says of every object of the kind there is, in the order of the ids. One that is freed while they are read is left out.
    /// </summary>
    internal static IReadOnlyList<TInfo> List<THandle, TInfo>(Kind kind, Func<THandle> create, Func<THandle, TInfo?> read)
        where THandle : BpfFdHandle where TInfo : class
    {
        var found = new List<TInfo>();
        foreach (var id in ListIds(kind))
        {
            int result = BpfSyscall.TryGetFdById(kind.FdById, id);
            if (result == -ENOENT)
                continue;
            if (result < 0)
                throw Error(kind, kind.FdById, -result);
            using var handle = create();
            handle.SetFd(result);
            if (read(handle) is { } info)
                found.Add(info);
        }

        return found;
    }

    /// <summary>Fills <paramref name="info"/> with what the kernel says of the object, and returns how long the kernel's own structure is.</summary>
    internal static int ReadInfo<TInfo>(BpfFdHandle handle, ref TInfo info) where TInfo : unmanaged
    {
        int result = BpfSyscall.TryGetInfo(handle, AsBytes(ref info), out int filled);
        if (result < 0)
            throw BpfSyscall.TranslateError(-result, "BPF_OBJ_GET_INFO_BY_FD");
        return filled;
    }

    /// <summary>
    /// Asks again, with the structure no longer than the kernel's own (<paramref name="filled"/>), for what the pointers in <paramref name="request"/>
    /// are given room for.
    /// </summary>
    internal static void ReadInfoInto<TInfo>(BpfFdHandle handle, ref TInfo request, int filled) where TInfo : unmanaged
    {
        int result = BpfSyscall.TryGetInfo(handle, AsBytes(ref request)[..filled], out _);
        if (result < 0)
            throw BpfSyscall.TranslateError(-result, "BPF_OBJ_GET_INFO_BY_FD");
    }

    private static Span<byte> AsBytes<TInfo>(ref TInfo info) where TInfo : unmanaged => MemoryMarshal.AsBytes(new Span<TInfo>(ref info));

    private static BpfException Error(Kind kind, BpfCmd command, int errno) => errno switch
    {
        EPERM => new BpfPermissionException($"{command} (BPF {kind.Name}s by id)", errno, "Listing and opening objects by id needs CAP_SYS_ADMIN."),
        EINVAL => new BpfFeatureUnsupportedException($"BPF {kind.Name} ids", kind.Since, errno),
        _ => BpfSyscall.TranslateError(errno, $"{command}"),
    };
}
