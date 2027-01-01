using System.Text.RegularExpressions;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// Kernel names and first upstream release for the map types, program types and
/// helpers this library knows, so a probe that comes back negative turns into
/// "your kernel is too old for X, minimum is Y" (docs/loader/kernel-feature-probes.md) instead of an errno.
/// </summary>
internal static partial class KernelFeatureCatalog
{
    private static readonly Dictionary<BpfMapType, (string Name, string Since)> Maps = new()
    {
        [BpfMapType.Hash] = ("BPF_MAP_TYPE_HASH", "3.19"),
        [BpfMapType.Array] = ("BPF_MAP_TYPE_ARRAY", "3.19"),
        [BpfMapType.ProgArray] = ("BPF_MAP_TYPE_PROG_ARRAY", "4.2"),
        [BpfMapType.PerfEventArray] = ("BPF_MAP_TYPE_PERF_EVENT_ARRAY", "4.3"),
        [BpfMapType.PerCpuHash] = ("BPF_MAP_TYPE_PERCPU_HASH", "4.6"),
        [BpfMapType.PerCpuArray] = ("BPF_MAP_TYPE_PERCPU_ARRAY", "4.6"),
        [BpfMapType.StackTrace] = ("BPF_MAP_TYPE_STACK_TRACE", "4.6"),
        [BpfMapType.CgroupArray] = ("BPF_MAP_TYPE_CGROUP_ARRAY", "4.8"),
        [BpfMapType.LruHash] = ("BPF_MAP_TYPE_LRU_HASH", "4.10"),
        [BpfMapType.LruPerCpuHash] = ("BPF_MAP_TYPE_LRU_PERCPU_HASH", "4.10"),
        [BpfMapType.LpmTrie] = ("BPF_MAP_TYPE_LPM_TRIE", "4.11"),
        [BpfMapType.ArrayOfMaps] = ("BPF_MAP_TYPE_ARRAY_OF_MAPS", "4.12"),
        [BpfMapType.HashOfMaps] = ("BPF_MAP_TYPE_HASH_OF_MAPS", "4.12"),
        [BpfMapType.DevMap] = ("BPF_MAP_TYPE_DEVMAP", "4.14"),
        [BpfMapType.SockMap] = ("BPF_MAP_TYPE_SOCKMAP", "4.14"),
        [BpfMapType.CpuMap] = ("BPF_MAP_TYPE_CPUMAP", "4.15"),
        [BpfMapType.XskMap] = ("BPF_MAP_TYPE_XSKMAP", "4.18"),
        [BpfMapType.SockHash] = ("BPF_MAP_TYPE_SOCKHASH", "4.18"),
        [BpfMapType.CgroupStorage] = ("BPF_MAP_TYPE_CGROUP_STORAGE", "4.19"),
        [BpfMapType.ReusePortSockArray] = ("BPF_MAP_TYPE_REUSEPORT_SOCKARRAY", "4.19"),
        [BpfMapType.PerCpuCgroupStorage] = ("BPF_MAP_TYPE_PERCPU_CGROUP_STORAGE", "4.20"),
        [BpfMapType.Queue] = ("BPF_MAP_TYPE_QUEUE", "4.20"),
        [BpfMapType.Stack] = ("BPF_MAP_TYPE_STACK", "4.20"),
        [BpfMapType.SkStorage] = ("BPF_MAP_TYPE_SK_STORAGE", "5.2"),
        [BpfMapType.DevMapHash] = ("BPF_MAP_TYPE_DEVMAP_HASH", "5.4"),
        [BpfMapType.StructOps] = ("BPF_MAP_TYPE_STRUCT_OPS", "5.6"),
        [BpfMapType.RingBuf] = ("BPF_MAP_TYPE_RINGBUF", "5.8"),
        [BpfMapType.InodeStorage] = ("BPF_MAP_TYPE_INODE_STORAGE (which needs CONFIG_BPF_LSM)", "5.10"),
        [BpfMapType.TaskStorage] = ("BPF_MAP_TYPE_TASK_STORAGE", "5.11"),
        [BpfMapType.BloomFilter] = ("BPF_MAP_TYPE_BLOOM_FILTER", "5.16"),
        [BpfMapType.UserRingBuf] = ("BPF_MAP_TYPE_USER_RINGBUF", "6.1"),
        [BpfMapType.CgrpStorage] = ("BPF_MAP_TYPE_CGRP_STORAGE", "6.2"),
        [BpfMapType.Arena] = ("BPF_MAP_TYPE_ARENA", "6.9"),
    };

    private static readonly Dictionary<BpfProgType, (string Name, string Since)> Programs = new()
    {
        [BpfProgType.SocketFilter] = ("BPF_PROG_TYPE_SOCKET_FILTER", "3.19"),
        [BpfProgType.Kprobe] = ("BPF_PROG_TYPE_KPROBE", "4.1"),
        [BpfProgType.SchedCls] = ("BPF_PROG_TYPE_SCHED_CLS", "4.1"),
        [BpfProgType.SchedAct] = ("BPF_PROG_TYPE_SCHED_ACT", "4.1"),
        [BpfProgType.Tracepoint] = ("BPF_PROG_TYPE_TRACEPOINT", "4.7"),
        [BpfProgType.Xdp] = ("BPF_PROG_TYPE_XDP", "4.8"),
        [BpfProgType.PerfEvent] = ("BPF_PROG_TYPE_PERF_EVENT", "4.9"),
        [BpfProgType.CgroupSkb] = ("BPF_PROG_TYPE_CGROUP_SKB", "4.10"),
        [BpfProgType.CgroupSock] = ("BPF_PROG_TYPE_CGROUP_SOCK", "4.10"),
        [BpfProgType.CgroupDevice] = ("BPF_PROG_TYPE_CGROUP_DEVICE", "4.15"),
        [BpfProgType.RawTracepoint] = ("BPF_PROG_TYPE_RAW_TRACEPOINT", "4.17"),
        [BpfProgType.CgroupSockAddr] = ("BPF_PROG_TYPE_CGROUP_SOCK_ADDR", "4.17"),
        [BpfProgType.CgroupSockopt] = ("BPF_PROG_TYPE_CGROUP_SOCKOPT", "5.3"),
        [BpfProgType.CgroupSysctl] = ("BPF_PROG_TYPE_CGROUP_SYSCTL", "5.2"),
        [BpfProgType.Tracing] = ("BPF_PROG_TYPE_TRACING", "5.5"),
        [BpfProgType.SockOps] = ("BPF_PROG_TYPE_SOCK_OPS", "4.13"),
        [BpfProgType.SkSkb] = ("BPF_PROG_TYPE_SK_SKB", "4.14"),
        [BpfProgType.SkMsg] = ("BPF_PROG_TYPE_SK_MSG", "4.17"),
        [BpfProgType.SkReuseport] = ("BPF_PROG_TYPE_SK_REUSEPORT", "4.19"),
        [BpfProgType.SkLookup] = ("BPF_PROG_TYPE_SK_LOOKUP", "5.9"),
        [BpfProgType.FlowDissector] = ("BPF_PROG_TYPE_FLOW_DISSECTOR", "4.20"),
        [BpfProgType.LwtIn] = ("BPF_PROG_TYPE_LWT_IN", "4.10"),
        [BpfProgType.LwtOut] = ("BPF_PROG_TYPE_LWT_OUT", "4.10"),
        [BpfProgType.LwtXmit] = ("BPF_PROG_TYPE_LWT_XMIT", "4.10"),
        [BpfProgType.LwtSeg6Local] = ("BPF_PROG_TYPE_LWT_SEG6LOCAL", "4.18"),
        [BpfProgType.LircMode2] = ("BPF_PROG_TYPE_LIRC_MODE2", "4.18"),
        [BpfProgType.Netfilter] = ("BPF_PROG_TYPE_NETFILTER", "6.4"),
        [BpfProgType.RawTracepointWritable] = ("BPF_PROG_TYPE_RAW_TRACEPOINT_WRITABLE", "5.2"),
        [BpfProgType.StructOps] = ("BPF_PROG_TYPE_STRUCT_OPS", "5.6"),
        [BpfProgType.Ext] = ("BPF_PROG_TYPE_EXT", "5.6"),
        [BpfProgType.Lsm] = ("BPF_PROG_TYPE_LSM", "5.7"),
        [BpfProgType.Syscall] = ("BPF_PROG_TYPE_SYSCALL", "5.14"),
    };

    /// <summary>The batch commands of maps (<see cref="IKernelFeatures.HasMapBatchOperations"/>): hash maps and arrays got them first.</summary>
    internal static readonly (string Name, string Since) MapBatchOperations = ("the batch map commands (BPF_MAP_LOOKUP_BATCH and the rest)", "5.6");

    /// <summary>The release a map type's batch commands arrived in (the <c>map_*_batch</c> entries of its <c>bpf_map_ops</c>); null for a type without them.</summary>
    internal static string? MapBatchSince(BpfMapType type) => type switch
    {
        BpfMapType.Hash or BpfMapType.LruHash or BpfMapType.PerCpuHash or BpfMapType.LruPerCpuHash or BpfMapType.Array => MapBatchOperations.Since,
        BpfMapType.PerCpuArray or BpfMapType.LpmTrie => "5.13",
        BpfMapType.ArrayOfMaps or BpfMapType.HashOfMaps => "5.19",
        _ => null,
    };

    private static readonly Dictionary<BpfAttachFeature, (string Name, string Since)> AttachFeatures = new()
    {
        [BpfAttachFeature.BpfLink] = ("bpf_link (BPF_LINK_CREATE)", "5.7"),
        [BpfAttachFeature.PerfLinkCookie] = ("a cookie on a perf-event bpf_link (bpf_get_attach_cookie)", "5.15"),
        [BpfAttachFeature.KprobeMulti] = ("kprobe_multi links (CONFIG_FPROBE)", "5.18"),
        [BpfAttachFeature.XdpFrags] = ("XDP programs that take packets in several buffers (xdp.frags)", "5.18"),
        [BpfAttachFeature.UprobeMulti] = ("uprobe_multi links", "6.6"),
        [BpfAttachFeature.Tcx] = ("TCX (BPF_LINK_CREATE with BPF_TCX_INGRESS/EGRESS)", "6.6"),
        [BpfAttachFeature.Netkit] = ("netkit (BPF_LINK_CREATE with BPF_NETKIT_PRIMARY/PEER, CONFIG_NETKIT)", "6.7"),
        [BpfAttachFeature.KprobeSession] = ("kprobe.session programs", "6.12"),
        [BpfAttachFeature.UprobeSession] = ("uprobe.session programs", "6.13"),
        [BpfAttachFeature.ModuleBtf] = ("the BTF of kernel modules", "5.11"),
        [BpfAttachFeature.ModuleKfunc] = ("calls of a kernel module's kfuncs", "5.16"),
        [BpfAttachFeature.ModuleStructOps] = ("struct_ops of a kernel module's structures", "6.9"),
    };

    internal static string Describe(BpfAttachFeature feature) => AttachFeatures[feature].Name;

    internal static string Since(BpfAttachFeature feature) => AttachFeatures[feature].Since;

    internal static BpfFeatureUnsupportedException Unsupported(BpfAttachFeature feature, int errno) =>
        new(Describe(feature), Since(feature), errno);

    // Helper ids from the kernel's uapi helper list (include/uapi/linux/bpf.h).
    internal const int ProbeRead = 4, ProbeReadStr = 45,
                       ProbeReadUser = 112, ProbeReadKernel = 113,
                       ProbeReadUserStr = 114, ProbeReadKernelStr = 115;

    private static readonly Dictionary<int, (string Name, string Since)> Helpers = new()
    {
        [1] = ("bpf_map_lookup_elem", "3.19"),
        [2] = ("bpf_map_update_elem", "3.19"),
        [3] = ("bpf_map_delete_elem", "3.19"),
        [ProbeRead] = ("bpf_probe_read", "4.1"),
        [35] = ("bpf_get_current_task", "4.8"),
        [ProbeReadStr] = ("bpf_probe_read_str", "4.11"),
        [ProbeReadUser] = ("bpf_probe_read_user", "5.5"),
        [ProbeReadKernel] = ("bpf_probe_read_kernel", "5.5"),
        [ProbeReadUserStr] = ("bpf_probe_read_user_str", "5.5"),
        [ProbeReadKernelStr] = ("bpf_probe_read_kernel_str", "5.5"),
        [130] = ("bpf_ringbuf_output", "5.8"),
        [131] = ("bpf_ringbuf_reserve", "5.8"),
        [132] = ("bpf_ringbuf_submit", "5.8"),
        [133] = ("bpf_ringbuf_discard", "5.8"),
        [134] = ("bpf_ringbuf_query", "5.8"),
        [160] = ("bpf_ktime_get_coarse_ns", "5.11"),
    };

    internal static string Describe(BpfMapType type) =>
        Maps.TryGetValue(type, out var m) ? m.Name : $"BPF map type {(uint)type}";

    internal static string Describe(BpfProgType type) =>
        Programs.TryGetValue(type, out var p) ? p.Name : $"BPF program type {(uint)type}";

    internal static string DescribeHelper(int id) =>
        Helpers.TryGetValue(id, out var h) ? $"{h.Name} (#{id})" : $"helper #{id}";

    internal static string? Since(BpfMapType type) => Maps.TryGetValue(type, out var m) ? m.Since : null;
    internal static string? Since(BpfProgType type) => Programs.TryGetValue(type, out var p) ? p.Since : null;
    internal static string? HelperSince(int id) => Helpers.TryGetValue(id, out var h) ? h.Since : null;

    internal static BpfFeatureUnsupportedException Unsupported(BpfMapType type, int errno) =>
        new(Describe(type), Since(type), errno);

    /// <summary>A device, CPU or socket map with 8-byte values on a kernel that only makes it with 4.</summary>
    internal static BpfFeatureUnsupportedException UnsupportedWideValues(BpfMapType type, int errno) =>
        new($"8-byte values in a {Describe(type)} map", type == BpfMapType.CpuMap ? "5.9" : "5.8", errno);

    internal static BpfFeatureUnsupportedException Unsupported(BpfProgType type, int errno) =>
        new(Describe(type), Since(type), errno);

    internal static BpfFeatureUnsupportedException Unsupported(BpfProgType type, int helperId, int errno) =>
        new($"{DescribeHelper(helperId)} in {Describe(type)} programs", HelperSince(helperId), errno);

    /// <summary>
    /// The helper id the verifier refused as missing, or null if the log says
    /// nothing of the kind. Kernels have worded this three ways: "invalid func" for
    /// an id past the end of the helper list, and for a known helper the program type
    /// doesn't offer, "unknown func" (older kernels) or "program of this type cannot
    /// use helper" (newer ones).
    /// </summary>
    internal static int? RejectedHelper(string verifierLog) =>
        MissingHelper().Match(verifierLog) is { Success: true } m &&
        int.TryParse(m.Groups[1].ValueSpan, out int id)
            ? id
            : null;

    [GeneratedRegex(@"(?:invalid func|unknown func|program of this type cannot use helper) \S+#(-?\d+)")]
    private static partial Regex MissingHelper();
}
