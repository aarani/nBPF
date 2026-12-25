namespace Nbpf.Core.Native;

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
    StructOps = 26,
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
    LwtIn = 10,
    LwtOut = 11,
    LwtXmit = 12,
    SockOps = 13,
    SkSkb = 14,
    CgroupDevice = 15,
    SkMsg = 16,
    RawTracepoint = 17,
    CgroupSockAddr = 18,
    LwtSeg6Local = 19,
    LircMode2 = 20,
    SkReuseport = 21,
    FlowDissector = 22,
    CgroupSysctl = 23,
    RawTracepointWritable = 24,
    CgroupSockopt = 25,
    Tracing = 26,
    StructOps = 27,
    Ext = 28,
    Lsm = 29,
    SkLookup = 30,
    Syscall = 31,
    Netfilter = 32,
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
