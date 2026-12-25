using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

// One blittable struct per bpf(2) command, sized exactly as far as we use it.
// The kernel accepts any size as long as bytes beyond what it knows are zero,
// and treats missing trailing fields as zero — so these can stay minimal and
// grow additively. Field offsets must match linux/bpf.h's union bpf_attr.

/// <summary>Attr for BPF_MAP_CREATE.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MapCreateAttr
{
    public uint MapType;
    public uint KeySize;
    public uint ValueSize;
    public uint MaxEntries;
    public uint MapFlags;
    public uint InnerMapFd;
    public uint NumaNode;
    public fixed byte MapName[16];
    public uint MapIfIndex;
    public uint BtfFd;           // the BTF the two type ids are in; 0 with no ids
    public uint BtfKeyTypeId;    // 0 = no type given (a global-data section has none)
    public uint BtfValueTypeId;
    public uint BtfVmlinuxValueTypeId; // a struct_ops map's value: bpf_struct_ops_<name> in the kernel's BTF (5.6)
    public ulong MapExtra;       // bloom filter: hashes; arena: user address (5.16)
    public int ValueTypeBtfObjFd; // the module's BTF the value type is in, with BPF_F_VTYPE_BTF_OBJ_FD (6.9)
}

/// <summary>Attr for BPF_BTF_LOAD.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BtfLoadAttr
{
    public ulong Btf;         // user-space pointer to the .BTF blob
    public ulong BtfLogBuf;   // user-space pointer
    public uint BtfSize;
    public uint BtfLogSize;
    public uint BtfLogLevel;
}

/// <summary>Attr for BPF_OBJ_GET_INFO_BY_FD.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ObjInfoByFdAttr
{
    public uint BpfFd;
    public uint InfoLen;
    public ulong Info;   // user-space pointer to the bpf_*_info
}

/// <summary>
/// Attr for BPF_MAP_{LOOKUP,UPDATE,DELETE}_ELEM and BPF_MAP_GET_NEXT_KEY.
/// <see cref="Value"/> doubles as next_key for GET_NEXT_KEY.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MapElemAttr
{
    public uint MapFd;
    private uint _pad; // key is __aligned_u64 in the kernel
    public ulong Key;   // user-space pointer
    public ulong Value; // user-space pointer (or next_key pointer)
    public ulong Flags;
}

/// <summary>Attr for BPF_MAP_{LOOKUP,LOOKUP_AND_DELETE,UPDATE,DELETE}_BATCH: <c>union bpf_attr</c>'s <c>batch</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MapBatchAttr
{
    public ulong InBatch;   // user-space pointer to where the last batch ended; 0 for the first
    public ulong OutBatch;  // user-space pointer the kernel writes where this one ended to
    public ulong Keys;      // user-space pointer
    public ulong Values;    // user-space pointer
    public uint Count;      // in: how many there is room for, or to do; out: how many were done
    public uint MapFd;
    public ulong ElemFlags; // BPF_F_LOCK
    public ulong Flags;
}

/// <summary>Attr for BPF_MAP_FREEZE — just the fd of the map to freeze.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MapFreezeAttr
{
    public uint MapFd;
}

/// <summary>Attr for BPF_PROG_TEST_RUN.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProgTestRunAttr
{
    public uint ProgFd;
    public uint Retval;      // out: the program's return value
    public uint DataSizeIn;
    public uint DataSizeOut;
    public ulong DataIn;     // user-space pointer
    public ulong DataOut;    // user-space pointer, 0 = don't copy out
    public uint Repeat;
    public uint Duration;    // out: mean ns per run
    public uint CtxSizeIn;   // a context instead of data: what syscall programs take
    public uint CtxSizeOut;
    public ulong CtxIn;      // user-space pointer; a syscall program's is written back here
    public ulong CtxOut;
    public uint Flags;       // BPF_F_TEST_*
    public uint Cpu;
    public uint BatchSize;
    public uint Padding;     // the attr's own, up to its alignment: the kernel wants what follows the last field zero
}

/// <summary>Attr for BPF_PROG_LOAD.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ProgLoadAttr
{
    public uint ProgType;
    public uint InsnCnt;
    public ulong Insns;   // user-space pointer to BpfInsn[]
    public ulong License; // user-space pointer to NUL-terminated string
    public uint LogLevel;
    public uint LogSize;
    public ulong LogBuf;  // user-space pointer
    public uint KernVersion;
    public uint ProgFlags;
    public fixed byte ProgName[16];
    public uint ProgIfIndex;
    public uint ExpectedAttachType;
    public uint ProgBtfFd;
    public uint FuncInfoRecSize;
    public ulong FuncInfo;
    public uint FuncInfoCnt;
    public uint LineInfoRecSize;
    public ulong LineInfo;
    public uint LineInfoCnt;
    public uint AttachBtfId;     // fentry/fexit: the kernel function's id in vmlinux BTF (5.5)
    public uint AttachBtfObjFd;  // 0 = vmlinux; a module's BTF fd otherwise (5.11)
    public uint CoreReloCnt;     // the kernel's own CO-RE, which this loader does not use
    public ulong FdArray;        // int[]: the module BTF fds a kfunc call's offset indexes (5.14)
}

/// <summary>Attr for BPF_BTF_GET_FD_BY_ID.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BtfGetFdByIdAttr
{
    public uint BtfId;
    public uint NextId;
    public uint OpenFlags;
}

/// <summary>Attr for BPF_LINK_CREATE of an freplace program: <see cref="LinkCreateAttr"/> and the function of the target program, by its id in that program's BTF.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkCreateTargetAttr
{
    public uint ProgFd;
    public uint TargetFd;
    public uint AttachType;
    public uint Flags;
    public uint TargetBtfId;
}

/// <summary>Attr for BPF_RAW_TRACEPOINT_OPEN. With a null name it attaches a BTF-typed
/// tracing program (fentry/fexit) to the target it was loaded for, and returns a link
/// fd (5.5+; the fd became a full bpf_link in 5.7).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RawTracepointOpenAttr
{
    public ulong Name;   // user-space pointer to the tracepoint name; 0 for fentry/fexit
    public uint ProgFd;
    private uint _pad;
}

/// <summary>Attr for BPF_LINK_CREATE, as far as XDP needs it. Later fields (a union of
/// per-attach-type extras) are left out, so the kernel reads them as zero.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LinkCreateAttr
{
    public uint ProgFd;
    public uint TargetIfindex; // shares its slot with target_fd for other attach types
    public uint AttachType;
    public uint Flags;
}

/// <summary>Attr for BPF_PROG_ATTACH and BPF_PROG_DETACH: the pre-bpf_link way to put
/// a program on a cgroup (and a few other targets). replace_bpf_fd (5.6) is left zero.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProgAttachAttr
{
    public uint TargetFd;     // the cgroup directory's fd
    public uint AttachBpfFd;  // the program (detach: which one, with BPF_F_ALLOW_MULTI)
    public uint AttachType;
    public uint AttachFlags;  // BPF_F_ALLOW_OVERRIDE / BPF_F_ALLOW_MULTI
}

/// <summary>The BTF a map is created with: the loaded BTF's fd, and the types of its keys and values in it (0 = none).</summary>
internal readonly record struct MapBtf(int Fd, uint KeyTypeId, uint ValueTypeId)
{
    public bool HasTypes => KeyTypeId != 0 || ValueTypeId != 0;
}
