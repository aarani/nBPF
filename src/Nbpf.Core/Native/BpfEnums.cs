namespace Nbpf.Core.Native;

/// <summary>Commands for the bpf(2) syscall. Values from linux/bpf.h.</summary>
internal enum BpfCmd
{
    MapCreate = 0,
    MapLookupElem = 1,
    MapUpdateElem = 2,
    MapDeleteElem = 3,
    MapGetNextKey = 4,
    MapLookupAndDeleteElem = 21,
    ProgLoad = 5,
    ObjPin = 6,
    ObjGet = 7,
    ProgAttach = 8,
    ProgDetach = 9,
    ProgTestRun = 10,
    RawTracepointOpen = 17,
    ObjGetInfoByFd = 15,
    BtfLoad = 18,
    MapFreeze = 22,
    LinkCreate = 28,
    LinkDetach = 34,
    LinkUpdate = 29,
    MapLookupBatch = 24,
    MapUpdateBatch = 26,
}

/// <summary>BPF_MAP_CREATE map_flags bits. Values from linux/bpf.h.</summary>
[Flags]
internal enum BpfMapCreateFlags : uint
{
    None = 0,
    /// <summary>BPF_F_NO_PREALLOC — elements are allocated as they are added; the storage maps and tries take no other.</summary>
    NoPrealloc = 1u << 0,
    /// <summary>BPF_F_RDONLY_PROG — the program side may only read the map.</summary>
    RdonlyProg = 1u << 7,
    /// <summary>BPF_F_MMAPABLE (5.5) — the map's values can be mapped into the host's memory; what a writable global of a program is read and written through.</summary>
    Mmapable = 1u << 10,
}

public enum BpfMapType : uint
{
    Unspec = 0,
    Hash = 1,
    Array = 2,
    ProgArray = 3,
    PerfEventArray = 4,
    PerCpuHash = 5,
    PerCpuArray = 6,
    StackTrace = 7,
    CgroupArray = 8,
    LruHash = 9,
    LruPerCpuHash = 10,
    LpmTrie = 11,
    ArrayOfMaps = 12,
    HashOfMaps = 13,
    DevMap = 14,
    SockMap = 15,
    CpuMap = 16,
    XskMap = 17,
    SockHash = 18,
    CgroupStorage = 19,
    ReusePortSockArray = 20,
    PerCpuCgroupStorage = 21,
    Queue = 22,
    Stack = 23,
    SkStorage = 24,
    DevMapHash = 25,
    RingBuf = 27,
    InodeStorage = 28,
    TaskStorage = 29,
    BloomFilter = 30,
    UserRingBuf = 31,
    CgrpStorage = 32,
    Arena = 33,
}

public enum BpfProgType : uint
{
    Unspec = 0,
    SocketFilter = 1,
    Kprobe = 2,
    SchedCls = 3,
    SchedAct = 4,
    Tracepoint = 5,
    Xdp = 6,
    PerfEvent = 7,
    CgroupSkb = 8,
    CgroupSock = 9,
    CgroupDevice = 15,
    RawTracepoint = 17,
    CgroupSockAddr = 18,
    CgroupSysctl = 23,
    CgroupSockopt = 25,
    Tracing = 26,
}

/// <summary>enum bpf_attach_type values, from linux/bpf.h. Only the ones nBPF
/// attaches with are listed.</summary>
internal enum BpfAttachType : uint
{
    /// <summary>BPF_CGROUP_INET_INGRESS — a cgroup_skb program on packets a cgroup's sockets receive.</summary>
    CgroupInetIngress = 0,

    /// <summary>BPF_CGROUP_INET_EGRESS — a cgroup_skb program on packets a cgroup's sockets send.</summary>
    CgroupInetEgress = 1,

    /// <summary>BPF_XDP_DEVMAP — an XDP program in a device map's value (5.8+).</summary>
    XdpDevMap = 33,

    /// <summary>BPF_CGROUP_INET4_CONNECT — a cgroup sock_addr program on IPv4 connect(2).
    /// The other cgroup attach types are the values of <see cref="CgroupAttachType"/>.</summary>
    CgroupInet4Connect = 10,

    /// <summary>BPF_TRACE_FENTRY — a tracing program on a kernel function's entry (5.5+).</summary>
    TraceFentry = 24,

    /// <summary>BPF_TRACE_FEXIT — a tracing program on a kernel function's return (5.5+).</summary>
    TraceFexit = 25,

    /// <summary>BPF_XDP_CPUMAP — an XDP program in a CPU map's value (5.9+).</summary>
    XdpCpuMap = 35,

    /// <summary>BPF_XDP — an XDP program on a network interface, via a bpf_link (5.9+).</summary>
    Xdp = 37,

    /// <summary>BPF_PERF_EVENT — a program on a perf event (a tracepoint, kprobe,
    /// uprobe…), via a bpf_link (5.15+).</summary>
    PerfEvent = 41,

    /// <summary>BPF_TRACE_KPROBE_MULTI — a kprobe program on many kernel functions, via one link (5.18+).</summary>
    TraceKprobeMulti = 42,

    /// <summary>BPF_TRACE_UPROBE_MULTI — a kprobe program on many places in a binary, via one link (6.6+).</summary>
    TraceUprobeMulti = 48,

    /// <summary>BPF_TCX_INGRESS — a tc program on an interface's ingress, via a TCX link (6.6+).</summary>
    TcxIngress = 46,

    /// <summary>BPF_TCX_EGRESS — a tc program on an interface's egress, via a TCX link (6.6+).</summary>
    TcxEgress = 47,
}

public enum MapUpdateFlags : ulong
{
    /// <summary>BPF_ANY — create or update.</summary>
    Any = 0,
    /// <summary>BPF_NOEXIST — create only, fail if the key exists.</summary>
    NoExist = 1,
    /// <summary>BPF_EXIST — update only, fail if the key is absent.</summary>
    Exist = 2,
}
