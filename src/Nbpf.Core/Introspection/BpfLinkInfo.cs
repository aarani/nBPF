using System.Text;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// What the kernel says of a bpf_link (<c>struct bpf_link_info</c>, Linux 5.8, what <c>bpftool link show</c> prints): which program it runs and, in the
/// record of its kind, where. A link of a kind this library has no record for is this base type. A field the kernel does not have yet is zero or empty.
/// </summary>
public record BpfLinkInfo
{
    /// <summary>The link's id.</summary>
    public required uint Id { get; init; }

    public required BpfLinkType Type { get; init; }

    /// <summary>The id of the program the link runs.</summary>
    public required uint ProgramId { get; init; }

    /// <summary>
    /// Where the program is attached, for the links whose kernel says it: TCX, netkit, XDP, cgroup, network namespace, sockmap, netfilter, struct_ops
    /// and tracing links. Null for the rest.
    /// </summary>
    public BpfAttachType? AttachType { get; init; }

    /// <summary>
    /// The index of the interface an XDP, TCX or netkit link is on; 0 once the interface is gone. For a netkit link it is the device of the end the
    /// program is on, so for <see cref="BpfAttachType.NetkitPeer"/> the peer's, an index of the network namespace the peer is in.
    /// </summary>
    public int? InterfaceIndex { get; init; }
}

/// <summary>A link to a cgroup.</summary>
public sealed record BpfCgroupLinkInfo : BpfLinkInfo
{
    /// <summary>The cgroup's id, the inode number of its directory.</summary>
    public required ulong CgroupId { get; init; }
}

/// <summary>A link to a network namespace (a flow dissector or an sk_lookup program).</summary>
public sealed record BpfNetnsLinkInfo : BpfLinkInfo
{
    /// <summary>The namespace's inode number, what <c>ls -Li /proc/self/ns/net</c> shows.</summary>
    public required ulong NetnsInode { get; init; }
}

/// <summary>An fentry, fexit, fmod_ret, LSM or freplace link.</summary>
public sealed record BpfTracingLinkInfo : BpfLinkInfo
{
    /// <summary>The id of the BTF or program the target function is in (5.13).</summary>
    public required uint TargetObjectId { get; init; }

    /// <summary>The function's type id in it.</summary>
    public required uint TargetBtfId { get; init; }

    /// <summary>The value the program reads with <c>bpf_get_attach_cookie</c> (6.17), 0 for none.</summary>
    public required ulong Cookie { get; init; }
}

/// <summary>A link to a raw tracepoint.</summary>
public sealed record BpfRawTracepointLinkInfo : BpfLinkInfo
{
    public required string TracepointName { get; init; }

    public required ulong Cookie { get; init; }
}

/// <summary>An iterator link: its target, and what of it the iterator walks, for the targets that are over something.</summary>
public sealed record BpfIteratorLinkInfo : BpfLinkInfo
{
    /// <summary>"task", "bpf_map_elem", "cgroup", "tcp" and so on.</summary>
    public required string TargetName { get; init; }

    /// <summary>The map a <c>bpf_map_elem</c>, socket storage or sockmap iterator walks.</summary>
    public uint? MapId { get; init; }

    /// <summary>The cgroup a cgroup iterator starts at.</summary>
    public ulong? CgroupId { get; init; }

    /// <summary>Which way a cgroup iterator walks.</summary>
    public CgroupIteratorOrder? Order { get; init; }

    /// <summary>The one thread a task iterator is over, 0 for all.</summary>
    public uint? ThreadId { get; init; }

    /// <summary>The one process a task iterator is over, 0 for all.</summary>
    public uint? ProcessId { get; init; }
}

/// <summary>A struct_ops link.</summary>
public sealed record BpfStructOpsLinkInfo : BpfLinkInfo
{
    public required uint MapId { get; init; }
}

/// <summary>A netfilter link.</summary>
public sealed record BpfNetfilterLinkInfo : BpfLinkInfo
{
    public required NetfilterFamily Family { get; init; }

    public required NetfilterHook Hook { get; init; }

    /// <summary>Lower runs first.</summary>
    public required int Priority { get; init; }

    /// <summary><c>BPF_F_NETFILTER_*</c>.</summary>
    public required uint Flags { get; init; }
}

/// <summary>A kprobe_multi link, described from Linux 6.6.</summary>
public sealed record BpfKprobeMultiLinkInfo : BpfLinkInfo
{
    public required uint Count { get; init; }

    public required uint Flags { get; init; }

    /// <summary>How often the program did not run because it was running already.</summary>
    public required ulong Missed { get; init; }

    /// <summary>The addresses of the functions; zeros where this process may not see kernel addresses (<c>kernel.kptr_restrict</c>).</summary>
    public required IReadOnlyList<ulong> Addresses { get; init; }

    /// <summary>Each function's cookie, in the order of <see cref="Addresses"/>; zeros for none.</summary>
    public required IReadOnlyList<ulong> Cookies { get; init; }
}

/// <summary>A uprobe_multi link, described from Linux 6.8.</summary>
public sealed record BpfUprobeMultiLinkInfo : BpfLinkInfo
{
    /// <summary>The binary the probes are in.</summary>
    public required string Path { get; init; }

    public required uint Flags { get; init; }

    /// <summary>The one process the probes are for, 0 for all.</summary>
    public required int ProcessId { get; init; }

    /// <summary>The offsets of the probes in the file.</summary>
    public required IReadOnlyList<ulong> Offsets { get; init; }

    public required IReadOnlyList<ulong> ReferenceCounterOffsets { get; init; }

    public required IReadOnlyList<ulong> Cookies { get; init; }
}

/// <summary>A perf-event link: a kprobe, uprobe or tracepoint program, or a perf_event one. Its event is described from Linux 6.6.</summary>
public sealed record BpfPerfEventLinkInfo : BpfLinkInfo
{
    /// <summary>What the event is; null where the kernel does not say.</summary>
    public BpfLinkPerfEventKind? Kind { get; init; }

    /// <summary>The kernel function of a kprobe, the binary of a uprobe, or the tracepoint's name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The offset in the function or the file.</summary>
    public uint Offset { get; init; }

    /// <summary>A kprobe's address; 0 where this process may not see kernel addresses.</summary>
    public ulong Address { get; init; }

    /// <summary>A uprobe's reference counter offset.</summary>
    public ulong ReferenceCounterOffset { get; init; }

    /// <summary>For a perf_event program's event, <c>perf_event_attr.type</c> and <c>config</c>.</summary>
    public uint EventType { get; init; }

    public ulong EventConfig { get; init; }

    public ulong Cookie { get; init; }
}

/// <summary>A link to a sockmap or sockhash (6.10).</summary>
public sealed record BpfSockMapLinkInfo : BpfLinkInfo
{
    public required uint MapId { get; init; }
}
