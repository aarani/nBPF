using System.Runtime.InteropServices;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;

namespace Nbpf.Core.ObjectFile;

/// <summary>The typed views of the map types that are not tables of keys and values, and what the loader keeps for them.</summary>
public sealed partial class BpfObjectMap
{
    /// <summary>The object's BTF in the kernel, which an inner map made from the template names its types in.</summary>
    internal BpfBtfHandle? Btf { get; set; }

    /// <summary>A map of maps' template for its inner maps, from <c>values</c>.</summary>
    internal BpfInnerMapSpec? Inner { get; private init; }

    /// <summary>An arena map's memory, once it is mapped; null for any other map.</summary>
    internal BpfArena? Arena { get; private set; }

    /// <summary><c>map_extra</c>, which for an arena is the address it was made to be mapped at, 0 for wherever.</summary>
    internal ulong MapExtra { get; private init; }

    /// <summary>Maps an arena's memory into this process, once.</summary>
    internal BpfArena MapArena()
    {
        if (Arena is { } mapped)
            return mapped;

        try
        {
            return Arena = BpfArena.Map(Handle, MaxEntries, MapExtra);
        }
        catch (IOException refused)
        {
            var why = MapExtra == 0
                ? " Its pointers are addresses in the process that maps it, so every process maps it at the same one, and it was made without one: a process that takes it from a " +
                  "pin can only map an arena made with an address (map_extra; [ArenaAddress] in C#)."
                : "";
            throw new BpfException($"The arena '{Name}' cannot be mapped here ({refused.Message}).{why}", Marshal.GetLastPInvokeError());
        }
    }

    /// <summary>Marks a map that whoever asked for it disposes, not an object.</summary>
    internal void Own() => _ownsHandle = true;

    internal void Release()
    {
        Section?.Dispose(); // unmaps first: the mapping outlives nothing
        Arena?.Dispose();
        Handle.Dispose();
    }

    private void Require(string what, params ReadOnlySpan<BpfMapType> types)
    {
        foreach (var type in types)
        {
            if (Type == type)
                return;
        }

        throw new InvalidOperationException($"Map '{Name}' is a {Type} map, not {what}.");
    }

    private unsafe void RequireValue<TValue>() where TValue : unmanaged
    {
        if (sizeof(TValue) != ValueSize)
            throw new ArgumentException($"Map '{Name}' has {ValueSize}-byte values, but {typeof(TValue).Name} is {sizeof(TValue)} bytes.");
    }

    private unsafe void RequireKey<TKey>() where TKey : unmanaged
    {
        if (sizeof(TKey) != KeySize)
            throw new ArgumentException($"Map '{Name}' has {KeySize}-byte keys, but {typeof(TKey).Name} is {sizeof(TKey)} bytes.");
    }

    /// <summary>The entries of this perf event array: the counters its programs read, or the events they write to.</summary>
    public BpfPerfEventArray AsPerfEventArray()
    {
        Require("a perf event array", BpfMapType.PerfEventArray);
        return new BpfPerfEventArray(Handle, MaxEntries);
    }

    /// <summary>
    /// A consumer of what the programs write to this perf event array (<c>bpf_perf_event_output</c>), with a buffer of <paramref name="pagesPerCpu"/> pages (a
    /// power of two) for each CPU. It puts its buffers in the map's entries. Unlike the views of this map's entries, it owns buffers and descriptors: it is
    /// the caller's to dispose, which takes them out, and there is one at a time.
    /// </summary>
    /// <exception cref="InvalidOperationException">The perf buffer this map gave before is not disposed.</exception>
    public BpfPerfBuffer<TEvent> AsPerfBuffer<TEvent>(int pagesPerCpu = 8) where TEvent : unmanaged
    {
        Require("a perf event array", BpfMapType.PerfEventArray);
        return Take("a perf buffer", released => BpfPerfBuffer<TEvent>.Open(Handle, MaxEntries, pagesPerCpu, released));
    }

    /// <summary>The stacks of this stack trace map, by the ids <c>bpf_get_stackid</c> returned.</summary>
    public BpfStackTraceMap AsStackTrace()
    {
        Require("a stack trace map", BpfMapType.StackTrace);
        return new BpfStackTraceMap(Handle, ValueSize, Flags, MaxEntries);
    }

    /// <summary>The cgroups of this cgroup array.</summary>
    public BpfCgroupArray AsCgroupArray()
    {
        Require("a cgroup array", BpfMapType.CgroupArray);
        return new BpfCgroupArray(Handle, MaxEntries);
    }

    /// <summary>The interfaces of this device map (<c>DEVMAP</c> or <c>DEVMAP_HASH</c>), which XDP programs redirect frames to.</summary>
    public BpfDevMap AsDevMap()
    {
        Require("a device map", BpfMapType.DevMap, BpfMapType.DevMapHash);
        return new BpfDevMap(Handle, Type, ValueSize, MaxEntries);
    }

    /// <summary>The CPUs of this CPU map, which XDP programs redirect frames to.</summary>
    public BpfCpuMap AsCpuMap()
    {
        Require("a CPU map", BpfMapType.CpuMap);
        return new BpfCpuMap(Handle, ValueSize, MaxEntries);
    }

    /// <summary>The AF_XDP sockets of this XSK map, which XDP programs redirect frames to.</summary>
    public BpfXskMap AsXskMap()
    {
        Require("an XSK map", BpfMapType.XskMap);
        return new BpfXskMap(Handle, MaxEntries);
    }

    /// <summary>The sockets of this sockmap, sockhash or reuseport socket array.</summary>
    public BpfSockMap<TKey> AsSockMap<TKey>() where TKey : unmanaged
    {
        Require("a socket map", BpfMapType.SockMap, BpfMapType.SockHash, BpfMapType.ReusePortSockArray);
        RequireKey<TKey>();
        return new BpfSockMap<TKey>(Handle, Type, ValueSize, MaxEntries);
    }

    /// <summary>The values of this storage map (of sockets, inodes, tasks or cgroups), by a file descriptor of what each belongs to.</summary>
    public BpfStorageMap<TValue> AsStorage<TValue>() where TValue : unmanaged
    {
        Require("a storage map", BpfMapType.SkStorage, BpfMapType.InodeStorage, BpfMapType.TaskStorage, BpfMapType.CgrpStorage);
        RequireValue<TValue>();
        return new BpfStorageMap<TValue>(Handle, Type);
    }

    /// <summary>The inner maps of this map of maps.</summary>
    public BpfMapOfMaps<TKey> AsMapOfMaps<TKey>() where TKey : unmanaged
    {
        Require("a map of maps", BpfMapType.ArrayOfMaps, BpfMapType.HashOfMaps);
        RequireKey<TKey>();
        return new BpfMapOfMaps<TKey>(this) { OnOneByOne = ReportOneByOne };
    }

    /// <summary>This bloom filter, to add values to and to ask about.</summary>
    public BpfBloomFilter<TValue> AsBloomFilter<TValue>() where TValue : unmanaged
    {
        Require("a bloom filter", BpfMapType.BloomFilter);
        RequireValue<TValue>();
        return new BpfBloomFilter<TValue>(Handle, MaxEntries);
    }

    /// <summary>
    /// The producer of this user ring buffer, whose records the programs drain. It is the caller's to dispose, which releases its mappings only (before the
    /// object is disposed, which closes the map), and there is one at a time.
    /// </summary>
    /// <exception cref="InvalidOperationException">The producer this map gave before is not disposed.</exception>
    public BpfUserRingBuf AsUserRingBuf()
    {
        Require("a user ring buffer", BpfMapType.UserRingBuf);
        return Take("a producer", released => new BpfUserRingBuf(Handle, MaxEntries, released));
    }

    /// <summary>The memory of this arena, mapped when the object loaded and unmapped with it (or, of one opened from a pin, mapped now).</summary>
    public BpfArena AsArena()
    {
        Require("an arena", BpfMapType.Arena);
        return MapArena();
    }
}
