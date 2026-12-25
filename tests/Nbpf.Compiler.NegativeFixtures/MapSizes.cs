using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Kernel;

namespace Nbpf.Compiler.NegativeFixtures;

/// <summary>Keys and values at, and just over, what the kernel creates each map with. None has a statement to point at, so the tests check each map's message.</summary>
public static class Sizes
{
    [StructLayout(LayoutKind.Sequential, Size = 512)] public struct Bytes512 { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 513)] public struct Bytes513 { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 32768)] public struct PerCpuMost { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 32769)] public struct PerCpuOver { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 65407)] public struct StorageMost { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 65408)] public struct StorageOver { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 4194304)] public struct Kmalloc { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 4194305)] public struct KmallocOver { public byte First; }

    // A hash map's key and value, with the element's 48 bytes, stay under the 4 MiB of one allocation.
    [StructLayout(LayoutKind.Sequential, Size = 4194251)] public struct HashMost { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 4194252)] public struct HashOver { public byte First; }

    // What a trie's value has left of the allocation, on a kernel before 6.13 and from it on.
    [StructLayout(LayoutKind.Sequential, Size = 4194008)] public struct TrieMost { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 4194009)] public struct TrieOverBefore613 { public byte First; }
    [StructLayout(LayoutKind.Sequential, Size = 4194025)] public struct TrieOver { public byte First; }

    [InlineArray(256)] public struct Data256 { byte b; }
    [InlineArray(257)] public struct Data257 { byte b; }
    public struct TrieKey260 { public uint PrefixLength; public Data256 Data; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct TrieKey261 { public uint PrefixLength; public Data257 Data; }
}

/// <summary>Each map the largest the kernel creates on 5.15: the tests load it.</summary>
[BpfObject]
public static partial class MapSizesAtTheLimits
{
    [MaxEntries(1)] static HashMap<uint, Sizes.HashMost> hashed;
    [MaxEntries(1)] static LruHashMap<uint, Sizes.HashMost> recent;
    [MaxEntries(1)] static PerCpuHashMap<uint, Sizes.PerCpuMost> perCpuHashed;
    [MaxEntries(1)] static LruPerCpuHashMap<uint, Sizes.PerCpuMost> perCpuRecent;
    [MaxEntries(1)] static ArrayMap<uint, Sizes.Kmalloc> indexed;
    [MaxEntries(1)] static PerCpuArrayMap<uint, Sizes.PerCpuMost> perCpuIndexed;
    [MaxEntries(1)] static QueueMap<Sizes.Kmalloc> queued;
    [MaxEntries(1)] static StackMap<Sizes.Kmalloc> stacked;
    [MaxEntries(1)] static BloomFilter<Sizes.Kmalloc> seen;
    [MaxEntries(1)] static LpmTrieMap<Sizes.TrieKey260, Sizes.TrieMost> routes;
    [MaxEntries(1)] static SockHash<Sizes.Bytes512> sockets;
    static SkStorage<Sizes.StorageMost> perSocket;
    static TaskStorage<Sizes.StorageMost> perTask;
    static CgroupStorage<Sizes.StorageMost> perCgroup;
    static PerCpuCgroupStorage<Sizes.PerCpuMost> perCgroupAndCpu;
    [MaxEntries(4)] [InnerMaxEntries(1)] static ArrayOfMaps<HashMap<uint, Sizes.HashMost>> nested;

    [Xdp]
    public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>Each map with a key or a value the kernel does not create it with.</summary>
[BpfObject]
public static partial class MapSizesOverTheLimits
{
    [MaxEntries(1)] static HashMap<uint, Sizes.HashOver> hashed;
    [MaxEntries(1)] static LruHashMap<Sizes.HashOver, uint> wideKeyed;
    [MaxEntries(1)] static PerCpuHashMap<uint, Sizes.PerCpuOver> perCpuHashed;
    [MaxEntries(1)] static LruPerCpuHashMap<uint, Sizes.PerCpuOver> perCpuRecent;
    [MaxEntries(1)] static PerCpuArrayMap<uint, Sizes.PerCpuOver> perCpuIndexed;
    [MaxEntries(1)] static QueueMap<Sizes.KmallocOver> queued;
    [MaxEntries(1)] static StackMap<Sizes.KmallocOver> stacked;
    [MaxEntries(1)] static BloomFilter<Sizes.KmallocOver> seen;
    [MaxEntries(1)] static LpmTrieMap<Sizes.TrieKey261, uint> longKeyed;
    [MaxEntries(1)] static LpmTrieMap<Sizes.TrieKey260, Sizes.TrieOver> bigRoutes;
    [MaxEntries(1)] static SockHash<Sizes.Bytes513> sockets;
    static SkStorage<Sizes.StorageOver> perSocket;
    static InodeStorage<Sizes.StorageOver> perInode;
    static TaskStorage<Sizes.StorageOver> perTask;
    static CgrpStorage<Sizes.StorageOver> perCgrp;
    static CgroupStorage<Sizes.StorageOver> perCgroup;
    static PerCpuCgroupStorage<Sizes.PerCpuOver> perCgroupAndCpu;
    [MaxEntries(4)] [InnerMaxEntries(1)] static ArrayOfMaps<HashMap<uint, Sizes.HashOver>> nested;

    [Xdp]
    public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>Sizes that only kernels before a release refuse.</summary>
[BpfObject]
public static partial class MapSizesOfOlderKernels
{
    [MaxEntries(1)] static ArrayMap<uint, Sizes.KmallocOver> indexed;                    // 6.0 took larger values
    [MaxEntries(1)] static LpmTrieMap<Sizes.TrieKey260, Sizes.TrieOverBefore613> routes; // 6.13 shrank the node

    [Xdp]
    public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
}
