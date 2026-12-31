using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The map types beyond tables, against clang-built objects and the running kernel: each object loads, its static initializers are in place, and the host
/// API reads and writes what the programs do. In the cgroup collection, since some of these move the test process.
/// </summary>
[Collection(TestCgroup.Collection)]
public partial class MapKindTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private const uint XdpAborted = 0, XdpRedirect = 4;

    /// <summary>A process id above any pid_max, so that getpgid of it just fails: the argument that marks the test's own calls.</summary>
    private const int MagicPid = 0x6e424d31;

    [LibraryImport("libc")]
    private static partial int getpgid(int pid);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int sched_getaffinity(int pid, nuint size, ulong* mask);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int sched_setaffinity(int pid, nuint size, ulong* mask);

    private const int CpuSetWords = 16; // cpu_set_t: 1024 bits

    /// <summary>Keeps this thread on one of its CPUs while <paramref name="run"/> runs: a test run's program runs on the caller's CPU, and a perf buffer is per CPU.</summary>
    private static unsafe void OnOneCpu(Action run)
    {
        var allowed = stackalloc ulong[CpuSetWords];
        Assert.Equal(0, sched_getaffinity(0, CpuSetWords * sizeof(ulong), allowed));
        var one = stackalloc ulong[CpuSetWords];
        new Span<ulong>(one, CpuSetWords).Clear();
        var first = 0;
        while (allowed[first] == 0)
            first++;
        one[first] = allowed[first] & (~allowed[first] + 1); // its lowest CPU
        Assert.Equal(0, sched_setaffinity(0, CpuSetWords * sizeof(ulong), one));
        try
        {
            run();
        }
        finally
        {
            Assert.Equal(0, sched_setaffinity(0, CpuSetWords * sizeof(ulong), allowed));
        }
    }

    private static BpfObject Load(string name = "maps") => BpfObject.Load(MapKindPlanTests.Object(name));

    private static ulong Value(BpfObject obj, string map, uint index = 0) => obj.Maps[map].AsTyped<uint, ulong>()[index];

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public void Static_initializers_are_in_the_maps_from_the_start()
    {
        using var obj = Load();

        obj.Programs["count_in_inner"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(1ul, Value(obj, "inner_a"));
        Assert.Equal(2ul, Value(obj, "inner_b")); // from the array and from the hash

        Assert.Equal(7u, obj.Programs["tail_caller"].TestRun(XdpTestRunTests.Packet()));
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public void Inner_maps_are_made_from_the_template_and_put_in_place()
    {
        using var obj = Load();
        var outer = obj.Maps["outer_array"].AsMapOfMaps<uint>();

        using (var inner = outer.CreateInner())
        {
            Assert.Equal((BpfMapType.Array, 2u), (inner.Type, inner.MaxEntries));
            outer.Set(3, inner);
            Assert.True(outer.TryGetInnerId(3, out var id) && id != 0);

            obj.Programs["count_in_inner"].TestRun(XdpTestRunTests.Packet());
            Assert.Equal(1ul, inner.AsTyped<uint, ulong>()[0]);
        }

        Assert.True(outer.Remove(3));
        Assert.False(outer.TryGetInnerId(3, out _));

        // An object's map in another slot, by name.
        var hash = obj.Maps["outer_hash"].AsMapOfMaps<uint>();
        hash.Set(1, obj.Maps["inner_a"]);
        var before = Value(obj, "inner_a");
        obj.Programs["count_in_inner"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(before + 2, Value(obj, "inner_a"));
    }

    private readonly record struct Emitted(uint Length, uint Magic);

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public void Perf_buffer_receives_events_and_what_follows_them()
    {
        using var obj = Load();
        using var events = obj.Maps["events"].AsPerfBuffer<Emitted>(pagesPerCpu: 1);
        var packet = XdpTestRunTests.Packet();

        obj.Programs["emit"].TestRun(packet);

        var seen = new List<(Emitted Event, byte[] After)>();
        var count = events.Poll((int _, scoped ref readonly Emitted e, ReadOnlySpan<byte> rest) => seen.Add((e, rest.ToArray())), Timeout);
        Assert.Equal(1, count);
        Assert.Equal(new Emitted((uint)packet.Length, 0x6e627066), seen[0].Event);
        Assert.Equal(packet.AsSpan(0, 14).ToArray(), seen[0].After.AsSpan(0, 14).ToArray());

        // More than a page holds: the rest is counted as lost, which the kernel says with the next record that fits in the same CPU's buffer.
        OnOneCpu(() =>
        {
            obj.Programs["emit"].TestRun(packet, repeat: 1000);
            var read = events.Poll((int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) => { }, Timeout);
            Assert.InRange(read, 1, 999);
            obj.Programs["emit"].TestRun(packet, repeat: 1000);
            events.Poll((int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) => { }, Timeout);
        });
        Assert.True(events.LostCount > 0, "Nothing was counted as lost.");
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public async Task Perf_buffer_streams_events_until_cancelled()
    {
        using var obj = Load();
        using var events = obj.Maps["events"].AsPerfBuffer<Emitted>();
        using var cancel = new CancellationTokenSource(Timeout);

        obj.Programs["emit"].TestRun(XdpTestRunTests.Packet(), repeat: 3);

        var seen = 0;
        await foreach (var e in events.ReadAllAsync(cancel.Token))
        {
            Assert.Equal(0x6e627066u, e.Magic);
            if (++seen == 3)
                break;
        }

        Assert.Equal(3, seen);
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.Tracepoint, Tracefs = true, Cgroup2 = true)]
    public void Counters_stacks_and_cgroup_arrays_work_with_a_tracepoint_program()
    {
        using var obj = Load();
        using var cgroup = TestCgroup.Create();
        obj.Global<ulong>("target_argument").Value = MagicPid;
        obj.Global<long>("target_syscall").Value = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 155 : 121; // getpgid
        obj.Maps["counters"].AsPerfEventArray().OpenCounters(PerfSoftwareEvent.CpuClock);
        var cgroups = obj.Maps["cgroups"].AsCgroupArray();
        cgroups.Set(0, cgroup.Path);

        using var attachment = obj.Programs["trace"].AttachTracepoint();

        var trace = obj.Programs["trace"];
        ProbeRuns.Count(
            () => cgroup.Inside(() => getpgid(MagicPid)),
            ProbeCount.Ran(trace, "the call seen inside the cgroup", () => Value(obj, "results", 1) == 1));
        var counter = (long)Value(obj, "results", 2);
        Assert.True(counter > 0, $"bpf_perf_event_read gave {counter}.");

        var stacks = obj.Maps["stacks"].AsStackTrace();
        var id = (long)Value(obj, "results", 0);
        Assert.Equal(32, stacks.Depth);
        Assert.True(stacks.TryGetStack(id, out var frames), $"No stack {id}.");
        Assert.NotEmpty(frames);
        Assert.Contains((uint)id, stacks.StackIds);
        Assert.True(stacks.Remove(id));
        Assert.False(stacks.TryGetStack(id, out _));

        var userStacks = obj.Maps["user_stacks"].AsStackTrace();
        Assert.True(userStacks.HasBuildIds);
        var userId = (long)Value(obj, "results", 3);
        Assert.True(userStacks.TryGetBuildIdStack(userId, out var userFrames), $"No user stack {userId}.");
        Assert.All(userFrames, f => Assert.True(f.Status is BpfStackBuildIdStatus.Valid or BpfStackBuildIdStatus.Ip));
        Assert.NotEmpty(userFrames);

        // Outside the cgroup of the array the answer is no.
        ProbeRuns.Count(
            () => getpgid(MagicPid),
            ProbeCount.Ran(trace, "the call seen outside the cgroup", () => Value(obj, "results", 1) == 0));
        Assert.True(cgroups.Remove(0));
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls, Cgroup2 = true)]
    public void Skb_under_cgroup_asks_about_the_packets_socket()
    {
        using var obj = Load();
        var cgroups = obj.Maps["cgroups"].AsCgroupArray();
        using var other = TestCgroup.Create();

        cgroups.Set(0, TestCgroup.Root!);
        Assert.Equal(1u, obj.Programs["skb_cgroup"].TestRun(XdpTestRunTests.Packet()));
        cgroups.Set(0, other.Path);
        Assert.Equal(0u, obj.Programs["skb_cgroup"].TestRun(XdpTestRunTests.Packet()));
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.Xdp)]
    public void Redirect_maps_answer_once_they_have_an_entry()
    {
        using var obj = Load();
        var packet = XdpTestRunTests.Packet();

        var ports = obj.Maps["tx_ports"].AsDevMap();
        Assert.Equal(XdpAborted, obj.Programs["to_devmap"].TestRun(packet));
        ports.Set(1, "lo");
        Assert.True(ports.TryGetValue(1, out var port));
        Assert.Equal((NetworkInterfaces.IndexOf("lo"), 0u), (port.InterfaceIndex, port.ProgramId));
        Assert.Equal([1u], ports.Keys);
        Assert.Equal(XdpRedirect, obj.Programs["to_devmap"].TestRun(packet));
        Assert.True(ports.Remove(1));
        Assert.Equal(XdpAborted, obj.Programs["to_devmap"].TestRun(packet));

        // A program only fits a map with 8-byte values.
        Assert.Throws<InvalidOperationException>(() => ports.Set(1, "lo", obj.Programs["pass"]));

        var hash = obj.Maps["tx_hash"].AsDevMap();
        hash.Set(1000, "lo");
        Assert.Equal([1000u], hash.Keys);
        Assert.Equal(XdpRedirect, obj.Programs["to_devmap_hash"].TestRun(packet));

        var cpus = obj.Maps["cpus"].AsCpuMap();
        Assert.Equal(XdpAborted, obj.Programs["to_cpu"].TestRun(packet));
        cpus.Set(0, queueSize: 64);
        Assert.True(cpus.TryGetValue(0, out var cpu));
        Assert.Equal((64u, 0u), (cpu.QueueSize, cpu.ProgramId));
        Assert.Equal(XdpRedirect, obj.Programs["to_cpu"].TestRun(packet));
        Assert.True(cpus.Remove(0));
    }

    [KernelFeatureFact(MapType = BpfMapType.XskMap, ProgType = BpfProgType.Xdp)]
    public void Xsk_map_delivers_frames_to_an_af_xdp_socket()
    {
        using var obj = Load();
        using var veth = TestVethPair.Create();
        using var socket = new TestXskSocket(veth.Index, queue: 0);
        var xsks = obj.Maps["xsks"].AsXskMap();
        xsks.Set(0, socket.Handle);

        using var attachment = obj.Programs["to_xsk"].AttachXdp(veth.Name, XdpAttachMode.Native);
        using var sender = new TestPacketSocket(veth.PeerIndex);
        var frame = XdpTestRunTests.Packet();

        var deadline = DateTime.UtcNow + Timeout;
        byte[]? received = null;
        while (received is null && DateTime.UtcNow < deadline)
        {
            sender.Send(frame);
            // Other frames of an interface that just came up go to the socket too.
            while ((received = socket.TryReceive(TimeSpan.FromMilliseconds(200))) is not null && !received.AsSpan().SequenceEqual(frame))
            {
            }
        }

        Assert.Equal(frame, received);
        Assert.True(xsks.Remove(0));
    }

    [KernelFeatureFact(MapType = BpfMapType.SockHash, ProgType = BpfProgType.SchedCls)]
    public void Socket_maps_hold_sockets()
    {
        using var obj = Load();
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(listener.LocalEndPoint!);
        using var server = listener.Accept();

        var socks = obj.Maps["socks"].AsSockMap<uint>();
        socks.Set(0, client);
        socks.Set(1, server);
        Assert.True(socks.Remove(0));
        Assert.Throws<InvalidOperationException>(() => socks.TryGetCookie(1, out _)); // 4-byte values

        // With 8-byte values (5.8) a lookup gives the socket's cookie. That object also has what 5.9 brought.
        if (KernelFeatures.Running.HasMapValueSize(BpfMapType.CpuMap, 8))
        {
            using var wider = Load("maps-progs");
            var cookies = wider.Maps["socks"].AsSockMap<uint>();
            cookies.Set(0, client);
            cookies.Set(1, server);
            Assert.True(cookies.TryGetCookie(0, out var first));
            Assert.True(cookies.TryGetCookie(1, out var second));
            Assert.NotEqual(first, second);
            Assert.True(cookies.Remove(0));
            Assert.False(cookies.TryGetCookie(0, out _));
        }

        var hash = obj.Maps["sock_hash"].AsSockMap<ulong>();
        hash.Set(42, client);
        Assert.True(hash.Remove(42));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CgroupKey
    {
        public ulong CgroupInode;
        public uint AttachType;
    }

    [KernelFeatureFact(MapType = BpfMapType.SkStorage, ProgType = BpfProgType.CgroupSkb, Cgroup2 = true)]
    public void Cgroup_and_socket_storage_are_read_from_the_host()
    {
        using var obj = Load();
        using var cgroup = TestCgroup.Create();
        using var receiver = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        using var attachment = obj.Programs["cgroup_egress"].AttachCgroup(cgroup.Path);
        using var sender = cgroup.Inside(() => new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp));

        cgroup.Inside(() => sender.SendTo(new byte[100], receiver.LocalEndPoint!));

        var packets = obj.Maps["cg_packets"].AsTyped<CgroupKey, ulong>();
        Assert.Equal(1ul, Assert.Single(packets.Enumerate()).Value);
        var perCpu = obj.Maps["cg_percpu"].AsPerCpu<CgroupKey, ulong>();
        var key = Assert.Single(packets.Enumerate()).Key;
        Assert.True(perCpu.TryGetValue(key, out var values));
        Assert.Equal(1ul, values.Aggregate(0ul, (sum, v) => sum + v));

        var storage = obj.Maps["sk_bytes"].AsStorage<ulong>();
        Assert.True(storage.TryGetValue(sender.SafeHandle, out var bytes));
        Assert.True(bytes >= 100, $"The socket's storage says {bytes} bytes.");
        storage.Update(sender.SafeHandle, 7);
        Assert.True(storage.TryGetValue(sender.SafeHandle, out bytes) && bytes == 7);
        Assert.True(storage.Delete(sender.SafeHandle));
        Assert.False(storage.TryGetValue(sender.SafeHandle, out _));
        Assert.False(storage.TryGetValue(receiver.SafeHandle, out _));
    }

    [KernelFeatureFact(MapType = BpfMapType.InodeStorage)]
    public void Inode_storage_is_written_and_read_by_the_host()
    {
        using var obj = Load("maps-storage");
        var path = Path.GetTempFileName();
        try
        {
            using var file = File.OpenHandle(path);
            Stores(obj.Maps["inodes"], file);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [KernelFeatureFact(MapType = BpfMapType.TaskStorage)]
    public void Task_storage_is_written_and_read_by_the_host()
    {
        using var obj = Load("maps-task-storage");
        using var self = BpfStorageKey.Process(Environment.ProcessId);
        Stores(obj.Maps["tasks"], self);
    }

    private static void Stores(BpfObjectMap map, SafeHandle owner)
    {
        var storage = map.AsStorage<ulong>();
        Assert.False(storage.TryGetValue(owner, out _));
        storage.Update(owner, 7);
        Assert.True(storage.TryGetValue(owner, out var value));
        Assert.Equal(7ul, value);
        Assert.True(storage.Delete(owner));
        Assert.False(storage.Delete(owner));
    }

    [KernelFeatureFact(MapType = BpfMapType.CpuMap, ProgType = BpfProgType.Xdp)]
    public void Programs_in_device_and_cpu_maps_run_on_redirected_frames()
    {
        if (!KernelFeatures.Running.HasMapValueSize(BpfMapType.CpuMap, 8))
        {
            var refused = Assert.Throws<BpfFeatureUnsupportedException>(() => Load("maps-progs").Dispose());
            Assert.Contains("8-byte values", refused.Message);
            return;
        }

        using var obj = Load("maps-progs");
        using var helpers = Load(); // for its pass program
        using var first = TestVethPair.Create();
        using var second = TestVethPair.Create();
        // A veth takes redirected frames natively when the other end has an XDP program.
        using var passing = helpers.Programs["pass"].AttachXdp(second.PeerName, XdpAttachMode.Native);
        obj.Maps["tx_ports"].AsDevMap().Set(0, second.Name, obj.Programs["on_the_way_out"]);
        Assert.True(obj.Maps["tx_ports"].AsDevMap().TryGetValue(0, out var entry) && entry.ProgramId != 0);

        using var receiver = new TestPacketSocket(second.PeerIndex);
        using var sender = new TestPacketSocket(first.PeerIndex);
        var frame = XdpTestRunTests.Packet();

        using (obj.Programs["to_devmap"].AttachXdp(first.Name, XdpAttachMode.Native))
        {
            sender.Send(frame);
            Assert.True(receiver.WaitFor(frame, Timeout), "The frame did not come out of the device map's interface.");
            Assert.True(Value(obj, "seen", 0) >= 1);
        }

        obj.Maps["cpus"].AsCpuMap().Set(0, 192, obj.Programs["on_the_cpu"]);
        Assert.True(obj.Maps["cpus"].AsCpuMap().TryGetValue(0, out var cpu) && cpu.ProgramId != 0);
        using (obj.Programs["to_cpu"].AttachXdp(first.Name, XdpAttachMode.Native))
        {
            sender.Send(frame);
            var deadline = DateTime.UtcNow + Timeout;
            while (Value(obj, "seen", 1) == 0 && DateTime.UtcNow < deadline)
                Thread.Sleep(10);
            Assert.True(Value(obj, "seen", 1) >= 1, "The CPU map's program did not run.");
        }
    }

    [KernelFeatureFact(MapType = BpfMapType.BloomFilter, ProgType = BpfProgType.SchedCls)]
    public void Bloom_filter_is_added_to_and_asked_from_both_sides()
    {
        using var obj = Load("maps-bloom");
        var seen = obj.Maps["seen"].AsBloomFilter<ulong>();
        var probe = obj.Global<ulong>("probe");
        var found = obj.Global<ulong>("found");
        seen.Add(42);
        Assert.True(seen.MayContain(42));
        Assert.False(seen.MayContain(1_000_003));

        probe.Value = 42;
        obj.Global<ulong>("addition").Value = 77;
        obj.Programs["bloom"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(1ul, found.Value);
        Assert.True(seen.MayContain(77));

        probe.Value = 1_000_003;
        obj.Global<ulong>("addition").Value = 0;
        obj.Programs["bloom"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(0ul, found.Value);
    }

    [KernelFeatureFact(MapType = BpfMapType.UserRingBuf, ProgType = BpfProgType.SchedCls)]
    public void User_ring_buffer_records_reach_the_program()
    {
        using var obj = Load("maps-new");
        using var orders = obj.Maps["orders"].AsUserRingBuf();

        Assert.True(orders.TryWrite(5ul));
        Assert.True(orders.TryReserve(sizeof(ulong), out var discarded));
        discarded.Discard();
        Assert.True(orders.TryReserve(sizeof(ulong), out var record));
        BinaryPrimitives.WriteUInt64LittleEndian(record.Data, 7);
        record.Submit();

        obj.Programs["drain"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(12ul, obj.Global<ulong>("sum").Value);
        Assert.Equal(2ul, obj.Global<ulong>("drained").Value);

        var written = 0;
        while (orders.TryWrite(1ul))
            written++;
        Assert.Equal(4096 / 16, written);
        Assert.False(orders.Write(1ul, TimeSpan.FromMilliseconds(50)));
        obj.Programs["drain"].TestRun(XdpTestRunTests.Packet());
        Assert.True(orders.Write(1ul, Timeout));
    }

    [KernelFeatureFact(MapType = BpfMapType.Arena, ProgType = BpfProgType.SchedCls)]
    public void Arena_memory_is_shared_with_the_programs()
    {
        using var obj = Load("arena");
        var arena = obj.Maps["arena"].AsArena();
        var counter = obj.Global<ulong>("counter");

        Assert.Equal(16ul * (ulong)Environment.SystemPageSize, arena.Length);
        Assert.Equal(5ul, counter.Value);
        obj.Programs["bump"].TestRun(XdpTestRunTests.Packet());
        obj.Programs["bump"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(7ul, counter.Value);
        counter.Value = 100;
        obj.Programs["bump"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(101ul, counter.Value);

        using (obj.Programs["allocate"].AttachTracing())
            obj.Programs["allocate"].TestRunTracing(); // calls the hooked function

        var address = obj.Global<ulong>("page_address").Value;
        Assert.NotEqual(0ul, address);
        Assert.Equal(0x6e627066ul, arena.Ref<ulong>(address));
        Assert.Equal(0x6e627066ul, arena.Span<ulong>(address, 2)[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.Span<byte>(arena.Address + arena.Length - 1, 2));
    }

    /// <summary>Where the variables of a 3 GB arena go depends on the kernel; either way the program and the host find them.</summary>
    [LargeArenaFact]
    public void Arena_variables_load_in_an_arena_of_more_than_2_GB()
    {
        using var obj = Load("arena-big");
        var counter = obj.Global<ulong>("counter");

        Assert.Equal(3ul << 30, obj.Maps["arena"].AsArena().Length);
        Assert.Equal(5ul, counter.Value);
        obj.Programs["bump"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(6ul, counter.Value);
    }

    // Longer than any step takes: what a test waits for to tell a hang from a slow machine.
    private static readonly TimeSpan Stuck = TimeSpan.FromSeconds(30);

    // The dispose tests have no `using` on the buffer: after a regression, a second Dispose could hang the test.
    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public async Task Disposing_a_perf_buffer_stops_a_blocked_consumer()
    {
        using var obj = Load();
        var events = obj.Maps["events"].AsPerfBuffer<Emitted>();
        obj.Programs["emit"].TestRun(XdpTestRunTests.Packet());

        var received = new TaskCompletionSource();
        var consumer = Task.Run(() => events.Consume(
            (int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) => received.TrySetResult(), CancellationToken.None));
        await received.Task.WaitAsync(Stuck);
        await Task.Delay(100); // let it block in epoll_wait

        await Task.WhenAll(Task.Run(events.Dispose), Task.Run(events.Dispose)).WaitAsync(Stuck);
        await consumer.WaitAsync(Stuck);
        Assert.Throws<ObjectDisposedException>(() => events.Poll((int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) => { }, TimeSpan.Zero));

        // The same for a Poll that is waiting, with a buffer the map gives now that the first one is gone.
        var next = obj.Maps["events"].AsPerfBuffer<Emitted>();
        var poll = Task.Run(() =>
        {
            try
            {
                return next.Poll((int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) => { }, TimeSpan.FromMinutes(5));
            }
            catch (ObjectDisposedException)
            {
                return 0; // so slow to start that the buffer was gone already
            }
        });
        await Task.Delay(100);
        await Task.Run(next.Dispose).WaitAsync(Stuck);
        Assert.Equal(0, await poll.WaitAsync(Stuck));
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public async Task Disposing_a_perf_buffer_ends_ReadAllAsync()
    {
        using var obj = Load();
        var events = obj.Maps["events"].AsPerfBuffer<Emitted>();
        obj.Programs["emit"].TestRun(XdpTestRunTests.Packet());

        var seen = 0;
        async Task Enumerate()
        {
            await foreach (var _ in events.ReadAllAsync())
            {
                seen++;
                events.Dispose();
            }
        }
        await Enumerate().WaitAsync(Stuck);

        Assert.Equal(1, seen);
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public async Task Disposing_a_perf_buffer_from_its_handler_stops_Consume()
    {
        using var obj = Load();
        var events = obj.Maps["events"].AsPerfBuffer<Emitted>();
        OnOneCpu(() => obj.Programs["emit"].TestRun(XdpTestRunTests.Packet(), repeat: 3));

        var seen = 0;
        await Task.Run(() => events.Consume((int _, scoped ref readonly Emitted e, ReadOnlySpan<byte> _) =>
        {
            events.Dispose();
            Assert.Equal(0x6e627066u, e.Magic); // the buffer stays mapped until the handler returns
            seen++;
        }, CancellationToken.None)).WaitAsync(Stuck);

        Assert.Equal(1, seen);
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct Longer
    {
        public ulong First;
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public void A_perf_buffer_record_is_consumed_even_when_it_cannot_be_handled()
    {
        using var obj = Load();
        var packet = XdpTestRunTests.Packet();

        using (var events = obj.Maps["events"].AsPerfBuffer<Emitted>())
        {
            OnOneCpu(() => obj.Programs["emit"].TestRun(packet, repeat: 3));
            var calls = 0;
            PerfBufferHandler<Emitted> handler = (int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) =>
            {
                if (++calls == 1)
                    throw new InvalidDataException("The handler's own.");
            };

            Assert.Throws<InvalidDataException>(() => events.Poll(handler, Timeout));
            Assert.Equal(2, events.Poll(handler, Timeout));
            Assert.Equal(3, calls);
        }

        // A record shorter than the event type is refused once, not for good.
        using var longer = obj.Maps["events"].AsPerfBuffer<Longer>();
        obj.Programs["emit"].TestRun(packet);
        PerfBufferHandler<Longer> never = (int _, scoped ref readonly Longer _, ReadOnlySpan<byte> _) => Assert.Fail("The record is too short.");
        Assert.Throws<InvalidOperationException>(() => longer.Poll(never, Timeout));
        Assert.Equal(0, longer.Poll(never, TimeSpan.Zero));
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls)]
    public void A_map_has_one_perf_buffer_at_a_time()
    {
        using var obj = Load();
        var map = obj.Maps["events"];
        using (map.AsPerfBuffer<Emitted>())
        {
            var refused = Assert.Throws<InvalidOperationException>(() => map.AsPerfBuffer<Emitted>());
            Assert.Contains("events", refused.Message);
        }

        // One that could not be made does not count.
        Assert.Throws<ArgumentException>(() => map.AsPerfBuffer<Emitted>(pagesPerCpu: 3));
        using var again = map.AsPerfBuffer<Emitted>();
        obj.Programs["emit"].TestRun(XdpTestRunTests.Packet());
        Assert.Equal(1, again.Poll((int _, scoped ref readonly Emitted _, ReadOnlySpan<byte> _) => { }, Timeout));
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf, ProgType = BpfProgType.Tracepoint)]
    public void A_map_has_one_ring_buffer_consumer_at_a_time()
    {
        using var obj = BpfObject.Load(ObjectFixture.Bytes);
        var map = obj.Maps["events"];
        var first = map.AsRingBuf<ulong>();

        Assert.Throws<InvalidOperationException>(() => map.AsRingBuf<ulong>());
        first.Dispose();
        using var again = map.AsRingBuf<ulong>();
        first.Dispose(); // once more, which gives nothing back
        Assert.Throws<InvalidOperationException>(() => map.AsRingBuf<ulong>());
    }

    [KernelFeatureFact(MapType = BpfMapType.UserRingBuf, ProgType = BpfProgType.SchedCls)]
    public void A_map_has_one_user_ring_buffer_producer_at_a_time()
    {
        using var obj = Load("maps-new");
        var map = obj.Maps["orders"];
        var first = map.AsUserRingBuf();

        Assert.Throws<InvalidOperationException>(() => map.AsUserRingBuf());
        first.Dispose();
        using var again = map.AsUserRingBuf();
        first.Dispose();
        Assert.Throws<InvalidOperationException>(() => map.AsUserRingBuf());
        Assert.True(again.TryWrite(1ul));
    }

    [LibraryImport("libc")]
    private static unsafe partial int clock_gettime(int clock, long* timespec);

    private static unsafe TimeSpan ThreadCpuTime()
    {
        var time = stackalloc long[2]; // struct timespec: seconds, nanoseconds
        Assert.Equal(0, clock_gettime(3 /* CLOCK_THREAD_CPUTIME_ID */, time));
        return TimeSpan.FromSeconds(time[0]) + TimeSpan.FromTicks(time[1] / TimeSpan.NanosecondsPerTick);
    }

    [KernelFeatureFact(MapType = BpfMapType.UserRingBuf, ProgType = BpfProgType.SchedCls)]
    public async Task A_write_that_waits_for_room_does_not_spin()
    {
        using var obj = Load("maps-new");
        using var orders = obj.Maps["orders"].AsUserRingBuf();
        // 24 bytes a record with its header: 16 bytes stay free, which is "writable" to the kernel and too little for another.
        UInt128 value = 1;
        var written = 0;
        while (orders.TryWrite(value))
            written++;
        Assert.Equal(4096 / 24, written);

        var before = ThreadCpuTime();
        Assert.False(orders.Write(value, TimeSpan.FromSeconds(2)));
        var used = ThreadCpuTime() - before;
        Assert.True(used < TimeSpan.FromSeconds(1), $"Waiting 2 s for room took {used.TotalMilliseconds} ms of CPU time.");

        var drain = Task.Run(async () =>
        {
            await Task.Delay(100);
            obj.Programs["drain"].TestRun(XdpTestRunTests.Packet());
        });
        Assert.True(orders.Write(value, Stuck));
        await drain;
    }

    [KernelFeatureFact(MapType = BpfMapType.UserRingBuf, ProgType = BpfProgType.SchedCls)]
    public async Task A_user_ring_buffer_takes_records_from_several_threads()
    {
        const int Writers = 4, Each = 1000; // the ring holds 256 of these records
        using var obj = Load("maps-new");
        using var orders = obj.Maps["orders"].AsUserRingBuf();

        var writers = Enumerable.Range(0, Writers).Select(writer => Task.Factory.StartNew(
            () =>
            {
                for (var i = 1; i <= Each; i++)
                    Assert.True(orders.Write((ulong)(writer * Each + i), Stuck));
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        var written = Task.WhenAll(writers);

        while (!written.IsCompleted)
        {
            obj.Programs["drain"].TestRun(XdpTestRunTests.Packet());
            Thread.Yield();
        }
        await written;
        obj.Programs["drain"].TestRun(XdpTestRunTests.Packet());

        const ulong Records = Writers * Each;
        Assert.Equal(Records, obj.Global<ulong>("drained").Value);
        Assert.Equal(Records * (Records + 1) / 2, obj.Global<ulong>("sum").Value); // each record once, whole
    }

    [KernelFeatureFact(MapType = BpfMapType.DevMapHash, ProgType = BpfProgType.SchedCls, Pinning = true)]
    public void A_reused_map_of_maps_keeps_its_inner_maps_and_a_reused_program_array_gets_the_new_programs()
    {
        using var pins = new PinDirectory();
        var options = new BpfLoadOptions { MapPinPaths = new Dictionary<string, string> { ["outer_hash"] = pins["outer"], ["jumps"] = pins["jumps"] } };
        uint kept;
        using (var first = BpfObject.Load(MapKindPlanTests.Object("maps"), options))
        {
            // What a running program would have put there since the load, where the object's values say inner_b.
            first.Maps["outer_hash"].AsMapOfMaps<uint>().Set(1, first.Maps["inner_a"]);
            kept = BpfMapInfo.Read(first.Maps["inner_a"].Handle).Id;
            Assert.True(first.Maps["jumps"].AsTyped<uint, uint>().Delete(2));
        }

        using var second = BpfObject.Load(MapKindPlanTests.Object("maps"), options);

        Assert.True(second.Maps["outer_hash"].Reused);
        Assert.True(second.Maps["outer_hash"].AsMapOfMaps<uint>().TryGetInnerId(1, out var inner));
        Assert.Equal(kept, inner);
        Assert.True(second.Maps["jumps"].Reused);
        Assert.Equal(7u, second.Programs["tail_caller"].TestRun(XdpTestRunTests.Packet()));
    }
}

/// <summary>A fact for the 3 GB arena fixture: 786432 pages, which the kernel takes (4 GB at most) where a page is 4 KB.</summary>
public sealed class LargeArenaFactAttribute : FactAttribute
{
    public LargeArenaFactAttribute()
    {
        Skip = KernelFeatureRequirement.SkipReason(BpfMapType.Arena, BpfProgType.SchedCls)
            ?? (Environment.SystemPageSize == 4096 ? null : "The 3 GB arena fixture counts 4 KB pages; this system's are larger.");
    }
}
