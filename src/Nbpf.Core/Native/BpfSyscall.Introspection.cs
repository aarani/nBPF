using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

internal static unsafe partial class BpfSyscall
{
    /// <summary>BPF_{PROG,MAP,BTF,LINK}_GET_NEXT_ID: the first id above <paramref name="after"/>, in <paramref name="next"/>. 0, or the negated errno.</summary>
    internal static int TryGetNextId(BpfCmd command, uint after, out uint next)
    {
        var attr = new KernelObjIdAttr { StartId = after };
        int result = Invoke(command, ref attr);
        next = attr.NextId;
        return result;
    }

    /// <summary>BPF_{PROG,MAP,BTF,LINK}_GET_FD_BY_ID: the new fd, or the negated errno.</summary>
    internal static int TryGetFdById(BpfCmd command, uint id, uint openFlags = 0)
    {
        var attr = new KernelObjIdAttr { ProgId = id, OpenFlags = openFlags };
        return Invoke(command, ref attr);
    }

    /// <summary>
    /// BPF_OBJ_GET_INFO_BY_FD that says how much the kernel knows: 0, or the negated errno, with the length of the kernel's own structure (at most
    /// <paramref name="info"/>'s) in <paramref name="filled"/>. A later request with pointers in it must be no longer than that.
    /// </summary>
    internal static int TryGetInfo(BpfFdHandle handle, Span<byte> info, out int filled)
    {
        fixed (byte* infoPtr = info)
        {
            var attr = new ObjInfoByFdAttr { BpfFd = (uint)handle.Fd, InfoLen = (uint)info.Length, Info = (ulong)infoPtr };
            int result = Invoke(BpfCmd.ObjGetInfoByFd, ref attr);
            filled = result < 0 ? 0 : (int)Math.Min(attr.InfoLen, (uint)info.Length);
            return result;
        }
    }

    /// <summary>BPF_PROG_QUERY: 0, or the negated errno. The kernel writes its answer back into <paramref name="attr"/> and where its pointers lead.</summary>
    internal static int TryProgQuery(ref KernelProgQueryAttr attr) => Invoke(BpfCmd.ProgQuery, ref attr);

    /// <summary>
    /// BPF_LINK_CREATE of a TCX or netkit link, which have a place among the programs of their hook: the new fd, or the negated errno.
    /// <paramref name="relative"/> is the descriptor or id <paramref name="flags"/> say it is, and <paramref name="expectedRevision"/> 0 for any.
    /// </summary>
    internal static int TryCreateOrderedLink(
        BpfProgHandle program, int interfaceIndex, BpfAttachType attachType, uint flags, uint relative, ulong expectedRevision)
    {
        var attr = new KernelLinkCreateAttr
        {
            ProgFd = (uint)program.Fd,
            TargetIfindex = (uint)interfaceIndex,
            AttachType = (uint)attachType,
            Flags = flags,
        };
        // tcx and netkit are the same two members of the union; each is written under its own name.
        if (attachType is BpfAttachType.TcxIngress or BpfAttachType.TcxEgress)
        {
            attr.Tcx.RelativeFd = relative;
            attr.Tcx.ExpectedRevision = expectedRevision;
        }
        else
        {
            attr.Netkit.RelativeFd = relative;
            attr.Netkit.ExpectedRevision = expectedRevision;
        }

        return Invoke(BpfCmd.LinkCreate, ref attr);
    }

    /// <summary>BPF_LINK_CREATE naming descriptor <paramref name="progFd"/> as the program, for the probe of the command itself: the new fd, or the negated errno.</summary>
    internal static int TryCreateLinkOfFd(int progFd)
    {
        var attr = new LinkCreateAttr { ProgFd = unchecked((uint)progFd) };
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }
}
