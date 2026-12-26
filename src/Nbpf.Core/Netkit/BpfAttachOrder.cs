using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// Where a program goes among those of a TCX or netkit hook, which run one after another until one decides (Linux 6.6). Without one it goes last.
/// <c>BpfAttachOrder.Before(other) with { ExpectedRevision = n }</c> also refuses the attach if the hook has changed since it was looked at.
/// </summary>
public sealed record BpfAttachOrder
{
    private readonly uint _flags;
    private readonly uint _id;
    // The program or link next to which, when it was given as an object: its descriptor is read as the attach is made.
    private readonly SafeHandle? _relative;

    private BpfAttachOrder(uint flags, uint id = 0, SafeHandle? relative = null)
    {
        _flags = flags;
        _id = id;
        _relative = relative;
    }

    /// <summary>
    /// Attach only while the hook's revision is this one (<see cref="BpfProgramQueryResult.Revision"/>), which every change of the hook raises; 0 for
    /// whatever it is.
    /// </summary>
    public ulong ExpectedRevision { get; init; }

    /// <summary>After every program that is there. It is what happens without an order.</summary>
    public static BpfAttachOrder Last { get; } = new(0);

    /// <summary>Before every program that is there.</summary>
    public static BpfAttachOrder First { get; } = new(NetUapi.BPF_F_BEFORE);

    /// <summary>Just before <paramref name="program"/>, which is on the hook.</summary>
    public static BpfAttachOrder Before(BpfProgram program) => Next(NetUapi.BPF_F_BEFORE, program);

    /// <summary>Just after <paramref name="program"/>, which is on the hook.</summary>
    public static BpfAttachOrder After(BpfProgram program) => Next(NetUapi.BPF_F_AFTER, program);

    /// <summary>Just before the program of <paramref name="attachment"/>, a link on the hook.</summary>
    public static BpfAttachOrder Before(BpfAttachment attachment) => Next(NetUapi.BPF_F_BEFORE, attachment);

    /// <summary>Just after the program of <paramref name="attachment"/>, a link on the hook.</summary>
    public static BpfAttachOrder After(BpfAttachment attachment) => Next(NetUapi.BPF_F_AFTER, attachment);

    /// <summary>Just before the program of <paramref name="link"/>, one opened from a pin or by id.</summary>
    public static BpfAttachOrder Before(BpfLink link) => Next(NetUapi.BPF_F_BEFORE, link);

    /// <summary>Just after the program of <paramref name="link"/>, one opened from a pin or by id.</summary>
    public static BpfAttachOrder After(BpfLink link) => Next(NetUapi.BPF_F_AFTER, link);

    /// <summary>Just before the program with id <paramref name="programId"/>, which is on the hook (a query names them: <see cref="BpfQuery"/>).</summary>
    public static BpfAttachOrder BeforeProgramId(uint programId) => new(NetUapi.BPF_F_BEFORE | NetUapi.BPF_F_ID, programId);

    /// <summary>Just after the program with id <paramref name="programId"/>.</summary>
    public static BpfAttachOrder AfterProgramId(uint programId) => new(NetUapi.BPF_F_AFTER | NetUapi.BPF_F_ID, programId);

    /// <summary>Just before the program of the link with id <paramref name="linkId"/>.</summary>
    public static BpfAttachOrder BeforeLinkId(uint linkId) => new(NetUapi.BPF_F_BEFORE | NetUapi.BPF_F_ID | NetUapi.BPF_F_LINK, linkId);

    /// <summary>Just after the program of the link with id <paramref name="linkId"/>.</summary>
    public static BpfAttachOrder AfterLinkId(uint linkId) => new(NetUapi.BPF_F_AFTER | NetUapi.BPF_F_ID | NetUapi.BPF_F_LINK, linkId);

    private static BpfAttachOrder Next(uint flags, BpfProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new(flags, relative: program.Handle);
    }

    private static BpfAttachOrder Next(uint flags, BpfAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        var link = attachment.LinkHandle
            ?? throw new ArgumentException("This attachment is not a bpf_link, so nothing is ordered next to it by it; name its program.", nameof(attachment));
        return new(flags | NetUapi.BPF_F_LINK, relative: link);
    }

    private static BpfAttachOrder Next(uint flags, BpfLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return new(flags | NetUapi.BPF_F_LINK, relative: link.Handle);
    }

    /// <summary>
    /// BPF_LINK_CREATE of <paramref name="program"/> on a TCX or netkit hook of an interface, in this place: the new link's fd, or the negated errno.
    /// </summary>
    internal static int TryCreateLink(BpfProgHandle program, int interfaceIndex, BpfAttachType attachType, BpfAttachOrder? order)
    {
        order ??= Last;
        bool added = false;
        try
        {
            order._relative?.DangerousAddRef(ref added);
            uint relative = order._relative is BpfFdHandle handle ? (uint)handle.Fd : order._id;
            return BpfSyscall.TryCreateOrderedLink(program, interfaceIndex, attachType, order._flags, relative, order.ExpectedRevision);
        }
        finally
        {
            if (added)
                order._relative!.DangerousRelease();
        }
    }

    /// <summary>Why the kernel refused a place: what an errno of attaching with an order says, or null for one that says nothing of it.</summary>
    internal static string? Refusal(int errno)
    {
        const int ENOENT = 2, EEXIST = 17, ERANGE = 34, ESTALE = 116;
        return errno switch
        {
            ESTALE => "the hook has changed: its revision is not the expected one.",
            ENOENT => "the program or link to attach next to is not on this hook.",
            EEXIST => "the program is on this hook already.",
            ERANGE => "the hook has as many programs as it takes (64), or the place asked for contradicts itself.",
            _ => null,
        };
    }
}
