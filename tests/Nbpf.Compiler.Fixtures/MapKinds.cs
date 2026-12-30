using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>What <see cref="RedirectMaps.Emit"/> sends through the perf event array and the ring buffers.</summary>
public struct MapSample
{
    public uint Magic;
    public uint Number;
}

/// <summary>
/// The maps XDP and tc programs use beyond tables: redirect maps (with programs in the device and CPU maps' entries), socket maps, maps of maps, a perf
/// event array and a cgroup array. What a program saw goes in <c>results</c>: 0 the redirect entry's program, 1 the AF_XDP socket's queue, 2 frames on the
/// way out of a device map, 3 frames on a CPU map's CPU, 4 the ring buffer's records that did not fit, 5 the port of the socket in the socket map,
/// 6 packets that found the socket in the socket hash,
/// 7 whether the socket's storage was there to delete and was gone afterwards.
/// </summary>
[BpfObject]
public static partial class RedirectMaps
{
    static uint sequence;

    /// <summary>Whether <c>Socket</c> takes the socket it finds out of <c>namedSocks</c>. The host says: from Linux 7.3 the verifier refuses a tc program that does.</summary>
    static readonly ulong TakeFromSocketHash = 0;

    static PerfEventArray events;
    [MaxEntries(8)] static DevMap<uint> ports;
    [MaxEntries(8)] static DevMapHash<BpfDevmapVal> routes;
    [MaxEntries(8)] static CpuMap<BpfCpumapVal> cpus;
    [MaxEntries(8)] static XskMap sockets;
    [MaxEntries(4)] static SockMap socks;
    [MaxEntries(4)] static SockHash<ulong> namedSocks;
    [MaxEntries(4)] static CgroupArray cgroups;
    [MaxEntries(8)] static ArrayMap<uint, ulong> results;
    [MaxEntries(4)] [InnerMaxEntries(2)] static ArrayOfMaps<ArrayMap<uint, ulong>> arrays;
    [MaxEntries(4)] [InnerMaxEntries(16)] static HashOfMaps<uint, HashMap<uint, ulong>> tenants;
    [MaxEntries(2)] [InnerMaxEntries(4096)] static ArrayOfMaps<RingBuffer> rings;
    [MaxEntries(4096)] static RingBuffer<MapSample> ring;
    static SkStorage<ulong> seenSockets;

    private static void Store(uint slot, ulong value)
    {
        var entry = results.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    private static void Add(uint slot)
    {
        var entry = results.Lookup(slot);
        if (!entry.IsNull)
            Atomic.Add(ref entry.Value, 1);
    }

    [Xdp]
    public static XdpAction ToPort(XdpContext ctx) => ports.Redirect(1, (RedirectFlags)XdpAction.Pass);

    [Xdp]
    public static XdpAction ToRoute(XdpContext ctx)
    {
        var route = routes.Lookup(1000);
        if (!route.IsNull)
            Store(0, (ulong)route.Value.BpfProgFd);
        return routes.Redirect(1000);
    }

    [Xdp]
    public static XdpAction ToCpu(XdpContext ctx) => cpus.Redirect(0);

    [Xdp]
    public static XdpAction ToSocket(XdpContext ctx)
    {
        var socket = sockets.Lookup(0);
        if (socket.IsNull)
            return XdpAction.Pass;

        Store(1, socket.Value.QueueId + 1u);
        return sockets.Redirect(0);
    }

    [XdpDevMap]
    public static XdpAction OnTheWayOut(XdpContext ctx)
    {
        Add(2);
        return XdpAction.Pass;
    }

    [XdpCpuMap]
    public static XdpAction OnTheCpu(XdpContext ctx)
    {
        Add(3);
        return XdpAction.Drop;
    }

    [Xdp]
    public static XdpAction Emit(XdpContext ctx)
    {
        MapSample sample;
        sample.Magic = 0x6e627066;
        sample.Number = sequence++;
        events.Output(ctx, in sample);
        if (!ring.Output(in sample))
            Add(4);
        return XdpAction.Pass;
    }

    [Xdp]
    public static XdpAction Inner(XdpContext ctx)
    {
        var array = arrays.Lookup(0);
        if (array.IsNull)
            return XdpAction.Aborted;

        var count = array.Map.Lookup(1);
        if (!count.IsNull)
            count.Value += 1;

        uint tenant = 7;
        var found = tenants.Lookup(in tenant);
        if (!found.IsNull)
        {
            var map = found.Map;
            uint key = 3;
            ulong one = 1;
            var entry = map.Lookup(in key);
            if (entry.IsNull)
                map.Update(in key, in one);
            else
                entry.Value += 1;
        }

        var events = rings.Lookup(1);
        if (!events.IsNull)
        {
            var record = events.Map.Reserve<MapSample>();
            if (!record.IsNull)
            {
                record.Value.Magic = 0x72696e67;
                record.Value.Number = 1;
                events.Map.Submit(record);
            }
        }

        return XdpAction.Drop;
    }

    [Tc]
    public static TcAction Socket(SkBuffContext ctx)
    {
        var socket = socks.Lookup(0);
        if (!socket.IsNull)
        {
            Store(5, socket.SrcPort);
            var mine = seenSockets.GetOrCreate(socket);
            if (!mine.IsNull)
                mine.Value += 1;
            var deleted = seenSockets.Delete(socket);
            Store(7, deleted == 0 && seenSockets.Get(socket).IsNull ? 1ul : 0);
            Bpf.SkRelease(socket);
        }

        ulong name = 42;
        var named = namedSocks.Lookup(in name);
        if (!named.IsNull)
        {
            Add(6);
            Bpf.SkRelease(named);
            if (TakeFromSocketHash != 0)
                namedSocks.Delete(in name); // the next packet does not find it
        }

        return (TcAction)cgroups.SkbUnderCgroup(ctx, 0);
    }
}

/// <summary>
/// What tracing programs do with the maps: stack traces, perf counters, a cgroup array and the storage of tasks and sockets. Only the calls of a thread the test has
/// named are counted. Slots of <c>results</c>: 0 the kernel stack's id, 1 whether the task is in the cgroup, 2 the counter by <c>Read</c>, 3 the user stack's id,
/// 4 the counter by <c>ReadValue</c>, 5 system calls counted in the task's storage, 6 connections counted in the socket's storage, 7 packets sent from fentry,
/// 8 whether the task's storage was there to delete and was gone afterwards.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class TracingMaps
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;

    [MaxEntries(64)] [StackDepth(32)] static StackTraceMap stacks;
    [MaxEntries(64)] [StackDepth(16)] [MapFlags(MapCreateFlags.StackBuildId)] static StackTraceMap userStacks;
    static PerfEventArray counters;
    static PerfEventArray packets;
    [MaxEntries(1)] static CgroupArray cgroups;
    static TaskStorage<ulong> perTask;
    static SkStorage<ulong> perSocket;
    [MaxEntries(16)] static ArrayMap<uint, ulong> results;

    private static bool IsTheTest()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    private static void Store(uint slot, ulong value)
    {
        var entry = results.Lookup(slot);
        if (!entry.IsNull)
            entry.Value = value;
    }

    [Tracepoint("raw_syscalls", "sys_enter")]
    public static int OnSyscall(TracepointContext ctx)
    {
        if (!IsTheTest())
            return 0;

        var task = Vmlinux.GetCurrentTaskBtf();
        ulong start = 100;
        var calls = perTask.GetOrCreate(task, in start);
        if (!calls.IsNull)
        {
            calls.Value += 1;
            Store(5, calls.Value);
        }

        return 0;
    }

    [Kprobe("do_nanosleep")]
    public static int OnSleep(KprobeContext ctx)
    {
        if (!IsTheTest())
            return 0;

        Store(0, (ulong)stacks.GetStackId(ctx));
        Store(3, (ulong)userStacks.GetStackId(ctx, GetStackFlags.UserStack));
        Store(1, (ulong)cgroups.CurrentTaskUnderCgroup(0));
        Store(2, counters.Read());
        BpfPerfEventValue value = default;
        if (counters.ReadValue(PerfEventFlags.CurrentCpu, ref value) == 0)
            Store(4, value.Counter);

        // The entry of this system call made the task's storage; the next one makes it again.
        var task = Vmlinux.GetCurrentTaskBtf();
        var deleted = perTask.Delete(task);
        Store(8, deleted == 0 && perTask.Get(task).IsNull ? 1ul : 0);
        return 0;
    }

    [Fentry("tcp_connect")]
    public static int OnConnect(KPtr<Vmlinux.Sock> sk)
    {
        if (!IsTheTest())
            return 0;

        var connections = perSocket.GetOrCreate(sk);
        if (!connections.IsNull)
        {
            connections.Value += 1;
            Store(6, connections.Value);
        }

        return 0;
    }

    [Fentry("ip_rcv")]
    public static int OnReceive(KPtr<Vmlinux.SkBuff> skb)
    {
        if (!IsTheTest())
            return 0;

        MapSample sample;
        sample.Magic = 0x736b62;
        sample.Number = 1;
        packets.SkbOutput(skb, in sample);
        Store(7, 1);
        return 0;
    }
}

/// <summary><c>bpf_xdp_output</c>, from the function generic XDP redirects with: a tracing program with a <c>struct xdp_buff</c>.</summary>
[BpfObject(License = "GPL")]
public static partial class XdpOutputTracing
{
    static PerfEventArray frames;

    [Fentry("xdp_do_generic_redirect")]
    public static int OnRedirect(KPtr<Vmlinux.NetDevice> dev, KPtr<Vmlinux.SkBuff> skb, KPtr<Vmlinux.XdpBuff> xdp)
    {
        MapSample sample;
        sample.Magic = 0x786470;
        sample.Number = 1;
        frames.XdpOutput(xdp, in sample);
        return 0;
    }
}

/// <summary>Maps of the kinds beyond tables that are pinned by their names, so that the next load takes them again.</summary>
[BpfObject]
public static partial class PinnedMapKinds
{
    [PinByName] static PerfEventArray pinnedEvents;
    [PinByName] [MaxEntries(8)] static DevMap<uint> pinnedPorts;
    [PinByName] [MaxEntries(8)] static DevMapHash<BpfDevmapVal> pinnedRoutes;
    [PinByName] [MaxEntries(8)] [StackDepth(8)] static StackTraceMap pinnedStacks;
    [PinByName] static SkStorage<ulong> pinnedStorage;
    [PinByName] [MaxEntries(4)] [InnerMaxEntries(2)] static ArrayOfMaps<ArrayMap<uint, ulong>> pinnedArrays;

    [Xdp]
    public static XdpAction Redirect(XdpContext ctx)
    {
        uint value = 1;
        pinnedEvents.Output(ctx, in value);
        var array = pinnedArrays.Lookup(0);
        if (!array.IsNull)
        {
            var count = array.Map.Lookup(0);
            if (!count.IsNull)
                count.Value += 1;
        }

        var route = pinnedRoutes.Lookup(1);
        return route.IsNull ? pinnedPorts.Redirect(1) : XdpAction.Pass;
    }

    [Kprobe("do_nanosleep")]
    public static int Stack(KprobeContext ctx) => (int)pinnedStacks.GetStackId(ctx);

    [Fentry("tcp_connect")]
    public static int Connect(KPtr<Vmlinux.Sock> sk)
    {
        var connections = pinnedStorage.GetOrCreate(sk);
        if (!connections.IsNull)
            connections.Value += 1;
        return 0;
    }
}

/// <summary>
/// The arena's kfuncs (Linux 6.9): a page allocated and freed by sleepable programs, on the function the kernel has for testing them, for a thread the test has named.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class ArenaPages
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;
    static ulong page;

    [MaxEntries(8)] static Arena memory;

    private static bool IsTheTest()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [Fentry("bpf_fentry_test1", Sleepable = true)]
    public static int Allocate(int a)
    {
        if (!IsTheTest() || page != 0)
            return 0;

        var address = Kfuncs.BpfArenaAllocPages(memory, 0, 1, -1, 0);
        if (address == 0)
            return 0;

        ref var value = ref memory.Ref<ulong>(address);
        value = 0x6e627066;
        page = address;
        return 0;
    }

    [Fentry("bpf_fentry_test1", Sleepable = true)]
    public static int Free(int a)
    {
        if (IsTheTest() && page != 0)
            Kfuncs.BpfArenaFreePages(memory, page, 1);
        return 0;
    }
}

/// <summary>A pinned arena (Linux 6.9), made at an address so that another process can map it too.</summary>
[BpfObject(License = "GPL")]
public static partial class PinnedArena
{
    [ArenaGlobal] static ulong kept = 5;

#pragma warning disable CS0169 // the program names only the variables in it
    [PinByName] [MaxEntries(4)] [ArenaAddress(0x1000_0000_0000)] static Arena pinnedMemory;
#pragma warning restore CS0169

    [Tc]
    public static TcAction Bump(SkBuffContext ctx)
    {
        kept += 1;
        return TcAction.Ok;
    }
}

/// <summary><c>bpf_arena_reserve_pages</c> (Linux 6.16): the page at an address the host picks is reserved, so that no allocation gets it.</summary>
[BpfObject(License = "GPL")]
public static partial class ArenaReserve
{
    static readonly ulong ExpectedLow = 0;
    static readonly ulong ExpectedHigh = 0;
    static ulong address;
    static long first;
    static long again;
    static ulong allocated;

    [MaxEntries(8)] static Arena memory;

    private static bool IsTheTest()
    {
        CommBytes comm = default;
        Bpf.GetCurrentComm(ref comm);
        return comm.Low == ExpectedLow && comm.High == ExpectedHigh;
    }

    [Fentry("bpf_fentry_test1", Sleepable = true)]
    public static int Reserve(int a)
    {
        if (!IsTheTest())
            return 0;

        first = Kfuncs.BpfArenaReservePages(memory, address, 1);
        again = Kfuncs.BpfArenaReservePages(memory, address, 1);
        allocated = Kfuncs.BpfArenaAllocPages(memory, address, 1, -1, 0);
        return 0;
    }
}

/// <summary>A reuseport socket array, which only the host fills: the programs that choose from it are <c>sk_reuseport</c> programs.</summary>
[BpfObject]
public static partial class ReusePortMaps
{
#pragma warning disable CS0169 // no program here reads it: the map is what the test is about
    [MaxEntries(4)] static ReusePortSockArray workers;
#pragma warning restore CS0169

    [Xdp]
    public static XdpAction Pass(XdpContext ctx) => XdpAction.Pass;
}

/// <summary>A bloom filter (Linux 5.16): <c>found</c> says whether <c>probe</c> may be in it, and <c>addition</c> is added.</summary>
[BpfObject]
public static partial class BloomMaps
{
    static ulong probe;
    static ulong found;
    static ulong addition;

    [MaxEntries(1000)] [BloomHashes(3)] static BloomFilter<ulong> seen;

    [Xdp]
    public static XdpAction Ask(XdpContext ctx)
    {
        ulong value = probe;
        found = seen.MayContain(in value) ? 1ul : 0ul;
        ulong added = addition;
        if (added != 0)
            seen.Add(in added);
        return XdpAction.Pass;
    }
}

/// <summary>An arena (Linux 6.9): a counter in it, and a value at an address the host picks.</summary>
[BpfObject(License = "GPL")]
public static partial class ArenaMaps
{
    static ulong address;

    [ArenaGlobal] static ulong counter = 5;
    [ArenaGlobal] static ulong seen;

    [MaxEntries(16)] static Arena memory;

    struct Node
    {
        public ulong Value;
        public ulong Next;
    }

    [Tc]
    public static TcAction Bump(SkBuffContext ctx)
    {
        counter += 1;

        // A list the host made: the first node is at "address", each names the next, and 0 ends it.
        ulong at = address;
        ulong total = 0;
        for (var i = 0; i < 16 && at != 0; i++)
        {
            ref var node = ref memory.Ref<Node>(at);
            total += node.Value;
            node.Value += 1;
            at = node.Next;
        }

        seen = total;
        return TcAction.Ok;
    }
}

/// <summary>
/// An arena made at an address (Linux 6.9), and a value in it that the host places: the one kind of arena a signed loader can make, since a loader
/// that runs in the kernel cannot map an arena to choose where it is.
/// </summary>
[BpfObject(License = "GPL")]
public static partial class ArenaAtAddress
{
    static ulong address;

    [MaxEntries(4)] [ArenaAddress(0x2000_0000_0000)] static Arena placed;

    [Tc]
    public static TcAction Bump(SkBuffContext ctx)
    {
        ulong at = address;
        if (at != 0)
            placed.Ref<ulong>(at) += 1;
        return TcAction.Ok;
    }
}
