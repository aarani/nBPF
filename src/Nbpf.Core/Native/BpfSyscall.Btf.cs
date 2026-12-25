using System.Buffers.Binary;

namespace Nbpf.Core.Native;

internal static partial class BpfSyscall
{
    /// <summary>BPF_BTF_GET_NEXT_ID (5.4): 0 with the id of the next BTF object after <paramref name="after"/>, or the negated errno (-ENOENT after the last).</summary>
    internal static int TryGetNextBtfId(uint after, out uint next)
    {
        var attr = new BtfGetFdByIdAttr { BtfId = after };
        int result = Invoke(BpfCmd.BtfGetNextId, ref attr);
        next = attr.NextId;
        return result;
    }

    /// <summary>BPF_BTF_GET_FD_BY_ID: a new fd of the BTF object <paramref name="id"/>, or the negated errno.</summary>
    internal static int TryGetBtfFdById(uint id)
    {
        var attr = new BtfGetFdByIdAttr { BtfId = id };
        return Invoke(BpfCmd.BtfGetFdById, ref attr);
    }

    /// <summary>
    /// <c>struct bpf_btf_info</c> of a BTF object (BPF_OBJ_GET_INFO_BY_FD): as much of its data and its name as the buffers hold. <paramref name="size"/>
    /// is the whole data's size, and <paramref name="kernel"/> says whether it is the kernel's own BTF or a module's. The name needs Linux 5.11.
    /// </summary>
    internal static unsafe int TryGetBtfInfo(BpfFdHandle btf, Span<byte> data, Span<byte> name, out uint size, out bool kernel)
    {
        // struct bpf_btf_info: btf (0), btf_size (8), id (12), name (16), name_len (24), kernel_btf (28).
        Span<byte> info = stackalloc byte[32];
        info.Clear();
        int result;
        fixed (byte* to = data)
        fixed (byte* nameTo = name)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(info, (ulong)to);
            BinaryPrimitives.WriteUInt32LittleEndian(info[8..], (uint)data.Length);
            BinaryPrimitives.WriteUInt64LittleEndian(info[16..], (ulong)nameTo);
            BinaryPrimitives.WriteUInt32LittleEndian(info[24..], (uint)name.Length);
            result = TryGetInfo(btf, info);
        }

        size = BinaryPrimitives.ReadUInt32LittleEndian(info[8..]);
        kernel = BinaryPrimitives.ReadUInt32LittleEndian(info[28..]) != 0;
        return result;
    }
}
