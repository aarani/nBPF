using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What BPF_OBJ_GET_INFO_BY_FD says of a map (the start of <c>struct bpf_map_info</c>).</summary>
internal readonly record struct BpfMapInfo(BpfMapType Type, uint Id, uint KeySize, uint ValueSize, uint MaxEntries, uint Flags, string Name)
{
    private const int Size = 88;

    /// <summary><c>map_extra</c> (5.16); 0 on a kernel that has none to report.</summary>
    internal ulong MapExtra { get; init; }

    internal static BpfMapInfo Read(BpfMapHandle handle)
    {
        Span<byte> info = stackalloc byte[Size];
        BpfSyscall.GetInfo(handle, info);
        return new BpfMapInfo(
            (BpfMapType)U32(info, 0), U32(info, 4), U32(info, 8), U32(info, 12), U32(info, 16), U32(info, 20), ObjectInfo.Name(info.Slice(24, 16)))
        {
            MapExtra = BinaryPrimitives.ReadUInt64LittleEndian(info[80..]),
        };
    }

    private static uint U32(ReadOnlySpan<byte> info, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(info[offset..]);
}

/// <summary>What BPF_OBJ_GET_INFO_BY_FD says of a program (the start of <c>struct bpf_prog_info</c>).</summary>
internal readonly record struct BpfProgInfo(BpfProgType Type, uint Id, string Name)
{
    private const int Size = 80;

    internal static BpfProgInfo Read(BpfProgHandle handle)
    {
        Span<byte> info = stackalloc byte[Size];
        BpfSyscall.GetInfo(handle, info);
        return new BpfProgInfo(
            (BpfProgType)BinaryPrimitives.ReadUInt32LittleEndian(info), BinaryPrimitives.ReadUInt32LittleEndian(info[4..]),
            ObjectInfo.Name(info.Slice(64, 16)));
    }
}

/// <summary>What BPF_OBJ_GET_INFO_BY_FD says of a link (the start of <c>struct bpf_link_info</c>, 5.8).</summary>
internal readonly record struct BpfLinkInfo(BpfLinkType Type, uint Id, uint ProgramId)
{
    private const int Size = 16;

    /// <summary>Null on a kernel that pins links (5.7) and cannot yet describe them.</summary>
    internal static BpfLinkInfo? TryRead(BpfLinkHandle handle)
    {
        Span<byte> info = stackalloc byte[Size];
        if (BpfSyscall.TryGetInfo(handle, info) < 0)
            return null;
        return new BpfLinkInfo(
            (BpfLinkType)BinaryPrimitives.ReadUInt32LittleEndian(info), BinaryPrimitives.ReadUInt32LittleEndian(info[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(info[8..]));
    }
}

internal static class ObjectInfo
{
    /// <summary>A NUL-padded name field of the kernel's.</summary>
    internal static string Name(ReadOnlySpan<byte> field)
    {
        int nul = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(nul < 0 ? field : field[..nul]);
    }
}
