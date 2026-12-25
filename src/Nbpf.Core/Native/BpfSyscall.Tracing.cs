using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Nbpf.Core.Native;

/// <summary>union bpf_iter_link_info: what an iterator link is to walk. Which member is read depends on the iterator.</summary>
[StructLayout(LayoutKind.Explicit, Size = 16)]
internal struct IterLinkInfo
{
    [FieldOffset(0)] public uint MapFd;      // map.map_fd (bpf_map_elem, bpf_sk_storage_map, sockmap)

    [FieldOffset(0)] public uint CgroupOrder; // cgroup.order
    [FieldOffset(4)] public uint CgroupFd;
    [FieldOffset(8)] public ulong CgroupId;

    [FieldOffset(0)] public uint Tid;        // task.tid (task, task_file, task_vma; 6.1)
    [FieldOffset(4)] public uint Pid;
    [FieldOffset(8)] public uint PidFd;
}

/// <summary>Attr for BPF_LINK_CREATE of an iterator: <see cref="LinkCreateAttr"/> with its iter_info.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkCreateIterAttr
{
    public uint ProgFd;
    public uint TargetFd;
    public uint AttachType;
    public uint Flags;
    public ulong IterInfo;    // user-space pointer to the union bpf_iter_link_info; 0 = none
    public uint IterInfoLen;
}

/// <summary>Attr for BPF_ITER_CREATE.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct IterCreateAttr
{
    public uint LinkFd;
    public uint Flags;
}

internal static unsafe partial class BpfSyscall
{
    /// <summary>BPF_RAW_TRACEPOINT_OPEN of a raw tracepoint program on the tracepoint <paramref name="name"/>: the new link fd, or the negated errno.</summary>
    internal static int TryRawTracepointOpen(BpfProgHandle prog, string name)
    {
        var bytes = new byte[Encoding.UTF8.GetByteCount(name) + 1];
        Encoding.UTF8.GetBytes(name, bytes);
        fixed (byte* namePtr = bytes)
        {
            var attr = new RawTracepointOpenAttr { ProgFd = (uint)prog.Fd, Name = (ulong)namePtr };
            return Invoke(BpfCmd.RawTracepointOpen, ref attr);
        }
    }

    /// <summary>
    /// BPF_PROG_TEST_RUN with a context and no data, which is how a syscall program is run. The kernel writes the context back over
    /// <paramref name="context"/>. Returns the program's return value, or the negated errno through <paramref name="error"/>.
    /// </summary>
    internal static uint TryProgRunContext(BpfProgHandle prog, void* context, uint size, out int error)
    {
        var attr = new ProgTestRunAttr { ProgFd = (uint)prog.Fd, CtxSizeIn = size, CtxIn = (ulong)context };
        int result = Invoke(BpfCmd.ProgTestRun, ref attr);
        error = result < 0 ? -result : 0;
        return attr.Retval;
    }

    /// <summary>BPF_LINK_CREATE of an iterator, walking what <paramref name="info"/> says (null for the iterator's default): the new link fd, or the negated errno.</summary>
    internal static int TryCreateIterLink(BpfProgHandle prog, IterLinkInfo? info)
    {
        var value = info.GetValueOrDefault();
        var attr = new LinkCreateIterAttr { ProgFd = (uint)prog.Fd, AttachType = (uint)BpfAttachType.TraceIter };
        if (info is not null)
        {
            attr.IterInfo = (ulong)(&value);
            attr.IterInfoLen = (uint)sizeof(IterLinkInfo);
        }
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }

    /// <summary>BPF_ITER_CREATE: a new fd to read one walk of an iterator link from, or the negated errno.</summary>
    internal static int TryCreateIterator(BpfLinkHandle link)
    {
        var attr = new IterCreateAttr { LinkFd = (uint)link.Fd };
        return Invoke(BpfCmd.IterCreate, ref attr);
    }

    /// <summary>BPF_F_VTYPE_BTF_OBJ_FD: the value type is of the module whose BTF the attr names.</summary>
    private const uint ValueTypeBtfObjFdFlag = 1u << 15;

    /// <summary>
    /// BPF_MAP_CREATE of a struct_ops map, whose one value is <paramref name="btfValueTypeId"/> of the kernel's BTF, or of the module's whose BTF is
    /// <paramref name="moduleFd"/> (0 for the kernel's): the new fd, or the negated errno.
    /// </summary>
    internal static int TryCreateStructOpsMap(uint valueSize, uint btfValueTypeId, uint flags, string? name, BpfBtfHandle? btf, int moduleFd = 0)
    {
        var attr = new MapCreateAttr
        {
            MapType = (uint)BpfMapType.StructOps,
            KeySize = sizeof(int),
            ValueSize = valueSize,
            MaxEntries = 1,
            MapFlags = flags,
            BtfVmlinuxValueTypeId = btfValueTypeId,
            BtfFd = btf is null ? 0 : (uint)btf.Fd,
        };
        if (moduleFd != 0)
        {
            attr.MapFlags |= ValueTypeBtfObjFdFlag;
            attr.ValueTypeBtfObjFd = moduleFd;
        }
        CopyName(name, attr.MapName);
        return Invoke(BpfCmd.MapCreate, ref attr);
    }

    /// <summary>BPF_MAP_UPDATE_ELEM without error interpretation: 0, or the negated errno.</summary>
    internal static int TryUpdateElem(BpfMapHandle map, ReadOnlySpan<byte> key, ReadOnlySpan<byte> value)
    {
        fixed (byte* k = key)
        fixed (byte* v = value)
        {
            var attr = new MapElemAttr { MapFd = (uint)map.Fd, Key = (ulong)k, Value = (ulong)v };
            return Invoke(BpfCmd.MapUpdateElem, ref attr);
        }
    }

    /// <summary>BPF_LINK_CREATE of an freplace program on the function <paramref name="targetBtfId"/> of the program <paramref name="targetFd"/>: the new link fd, or the negated errno.</summary>
    internal static int TryCreateFreplaceLink(BpfProgHandle prog, int targetFd, uint targetBtfId)
    {
        var attr = new LinkCreateTargetAttr { ProgFd = (uint)prog.Fd, TargetFd = unchecked((uint)targetFd), TargetBtfId = targetBtfId };
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }

    /// <summary>The BTF a program was loaded with, as the kernel has it, or null when it has none.</summary>
    internal static byte[]? GetProgramBtf(BpfProgHandle program)
    {
        // struct bpf_prog_info: btf_id is at byte 128.
        Span<byte> info = stackalloc byte[136];
        info.Clear();
        GetInfo(program, info);
        var id = BinaryPrimitives.ReadUInt32LittleEndian(info[128..]);
        if (id == 0)
            return null;

        var attr = new BtfGetFdByIdAttr { BtfId = id };
        int fd = Invoke(BpfCmd.BtfGetFdById, ref attr);
        if (fd < 0)
            throw TranslateError(-fd, "BPF_BTF_GET_FD_BY_ID");
        using var btf = new BpfBtfHandle();
        btf.SetFd(fd);

        // struct bpf_btf_info: a buffer and its size in, the data and the BTF's size out. Asked first with none, for the size.
        var size = ReadBtf(btf, []);
        var data = new byte[size];
        ReadBtf(btf, data);
        return data;
    }

    private static uint ReadBtf(BpfBtfHandle btf, byte[] data)
    {
        Span<byte> info = stackalloc byte[16];
        info.Clear();
        fixed (byte* to = data)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(info, (ulong)to);
            BinaryPrimitives.WriteUInt32LittleEndian(info[8..], (uint)data.Length);
            GetInfo(btf, info);
        }
        return BinaryPrimitives.ReadUInt32LittleEndian(info[8..]);
    }

    /// <summary>BPF_LINK_CREATE of a struct_ops map (BPF_F_LINK): the new link fd, or the negated errno.</summary>
    internal static int TryCreateStructOpsLink(BpfMapHandle map)
    {
        var attr = new LinkCreateAttr { ProgFd = (uint)map.Fd, AttachType = (uint)BpfAttachType.StructOps };
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }
}
