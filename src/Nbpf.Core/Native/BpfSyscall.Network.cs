using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>Attr for BPF_LINK_CREATE of a netfilter program: the hook is in the per-type union after the common fields.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NetfilterLinkCreateAttr
{
    public uint ProgFd;
    public uint TargetFd;
    public uint AttachType;
    public uint Flags;
    public uint Family;   // NFPROTO_*
    public uint Hook;     // NF_INET_*
    public int Priority;
    public uint NetfilterFlags;
}

internal static unsafe partial class BpfSyscall
{
    /// <summary>BPF_LINK_CREATE of a netfilter program (6.4+): the new link fd, or the negated errno.</summary>
    internal static int TryCreateNetfilterLink(BpfProgHandle program, uint family, uint hook, int priority, uint flags)
    {
        var attr = new NetfilterLinkCreateAttr
        {
            ProgFd = (uint)program.Fd,
            AttachType = (uint)BpfAttachType.Netfilter,
            Family = family,
            Hook = hook,
            Priority = priority,
            NetfilterFlags = flags,
        };
        return Invoke(BpfCmd.LinkCreate, ref attr);
    }
}
