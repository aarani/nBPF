namespace Nbpf.Core;

/// <summary>A program attached somewhere, as <see cref="BpfQuery"/> lists it.</summary>
/// <param name="ProgramId">The program's id; <see cref="BpfProgram.OpenById"/> and <see cref="BpfProgram.List"/> say what it is.</param>
/// <param name="LinkId">
/// The id of the bpf_link that holds it, or 0: the kernel says it for TCX and netkit only, where 0 means it was attached without a link
/// (<c>BPF_PROG_ATTACH</c>). <see cref="BpfLink.List"/> says which cgroup, namespace or sockmap a link is on.
/// </param>
/// <param name="AttachFlags">The program's own flags, which the kernel reports for <c>lsm_cgroup</c> programs only.</param>
public sealed record BpfAttachedProgram(uint ProgramId, uint LinkId, uint AttachFlags);

/// <summary>What <c>BPF_PROG_QUERY</c> says is attached at one hook.</summary>
/// <param name="AttachType">The hook that was asked about.</param>
/// <param name="Programs">The programs, in the order they run.</param>
/// <param name="AttachFlags">For a cgroup hook, <c>BPF_F_ALLOW_OVERRIDE</c> or <c>BPF_F_ALLOW_MULTI</c> as it was attached; 0 for an effective query.</param>
/// <param name="Revision">
/// A count that goes up with every change of the hook's programs, for TCX and netkit (from 1) and, from Linux 6.17, cgroup hooks; 0 where the
/// kernel has none. The kernel forgets a TCX hook that empties, whose count then starts at 1 again.
/// </param>
public sealed record BpfProgramQueryResult(BpfAttachType AttachType, IReadOnlyList<BpfAttachedProgram> Programs, uint AttachFlags, ulong Revision);

/// <summary>Which end of a netkit pair a program is on.</summary>
public enum NetkitAttachType
{
    /// <summary>What the primary device sends, toward its peer: the program runs as the primary device transmits.</summary>
    Primary,

    /// <summary>What the peer device sends, usually the end in a container or virtual machine: the program runs as the peer transmits.</summary>
    Peer,
}
