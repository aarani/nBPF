using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What the kernel says of an attachment (<see cref="BpfAttachment.QueryState"/>).</summary>
public enum BpfAttachmentState
{
    /// <summary>The kernel has the program where the attachment put it.</summary>
    Attached,

    /// <summary>It has not: it was detached, or what it was attached to is gone, or another program has its place.</summary>
    Detached,

    /// <summary>The kernel has no way to be asked about this kind of attachment.</summary>
    Unknown,
}

/// <summary>What records the program an attachment was made with, and where its later fallbacks are reported.</summary>
internal static class AttachmentOrigin
{
    internal static T Of<T>(this T attachment, BpfProgram program) where T : BpfAttachment
    {
        attachment.ProgramId = IdOf(program);
        attachment.OnFallback = program.OnFallback;
        return attachment;
    }

    /// <summary>
    /// The program's id, or 0 where the kernel will not say: before Linux 5.19, with unprivileged BPF disabled, it refuses every <c>bpf(2)</c> command to a
    /// process without <c>CAP_BPF</c>, which may still attach a program to a socket of its own. Asking must not fail an attachment that was made.
    /// </summary>
    internal static uint IdOf(BpfProgram program)
    {
        try
        {
            return BpfSyscall.GetProgramId(program.Handle);
        }
        catch (BpfException)
        {
            return 0;
        }
    }
}

public abstract partial class BpfAttachment
{
    /// <summary>
    /// Asks the kernel whether the program is still where this attachment put it, whoever may have taken it off: <c>ip link set dev … xdp off</c>,
    /// <c>bpftool link detach</c>, a removed cgroup or interface. It is the kernel that is asked, not what this object remembers of attaching.
    /// </summary>
    /// <remarks>
    /// A bpf_link is asked what it holds (Linux 5.8). The attachments that are no link are looked for where they are: on the interface, on the cgroup's
    /// hook (which needs <c>CAP_NET_ADMIN</c>), on the route. A program on a perf event with an ioctl, which nothing outside this process can take off, is
    /// <see cref="BpfAttachmentState.Attached"/>; a program on a socket, which the kernel gives no way to ask about, is <see cref="BpfAttachmentState.Unknown"/>,
    /// as is one attached with <c>BPF_PROG_ATTACH</c> to a sockmap before Linux 5.18.
    /// </remarks>
    /// <exception cref="BpfException">The kernel refused to be asked, as for lack of a capability.</exception>
    public virtual BpfAttachmentState QueryState() =>
        LinkHandle is { } link ? LinkState(link) : BpfAttachmentState.Unknown;

    /// <summary>What the kernel says the link holds.</summary>
    private protected BpfAttachmentState LinkState(BpfLinkHandle link)
    {
        if (link.IsClosed)
            return BpfAttachmentState.Detached;

        BpfLinkInfo info;
        try
        {
            info = BpfLink.Describe(link);
        }
        catch (BpfFeatureUnsupportedException)
        {
            // A kernel that cannot describe a link (before 5.8): what it can detach behind the holder's back is a cgroup's, which CgroupAttachment looks for.
            return BpfAttachmentState.Attached;
        }

        var there = info switch
        {
            BpfCgroupLinkInfo cgroup => cgroup.CgroupId != 0,
            BpfNetnsLinkInfo netns => netns.NetnsInode != 0,
            BpfSockMapLinkInfo sockMap => sockMap.MapId != 0,
            BpfStructOpsLinkInfo structOps => structOps.MapId != 0,
            // The interface of an XDP, tc or netkit link is 0 once it is gone or the link was detached.
            { Type: BpfLinkType.Xdp or BpfLinkType.Tcx or BpfLinkType.Netkit } => info.InterfaceIndex is > 0,
            _ => true,
        };
        // A struct_ops link runs a map, not one program.
        var ours = ProgramId == 0 || info.ProgramId == 0 || info.ProgramId == ProgramId;
        return there && ours ? BpfAttachmentState.Attached : BpfAttachmentState.Detached;
    }

    /// <summary>The state of several attachments that together are one: detached when one is, unknown when one cannot be asked.</summary>
    private protected static BpfAttachmentState StateOfAll(IEnumerable<BpfAttachment> parts)
    {
        var state = BpfAttachmentState.Attached;
        foreach (var part in parts)
        {
            switch (part.QueryState())
            {
                case BpfAttachmentState.Detached: return BpfAttachmentState.Detached;
                case BpfAttachmentState.Unknown: state = BpfAttachmentState.Unknown; break;
            }
        }
        return state;
    }
}
