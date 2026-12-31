using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Helpers;
using Nbpf.Core;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The maps beyond tables, used by compiled programs in the running kernel: each map's operations from the program side, with the host's typed API on the
/// other. In the cgroup collection, since some of these move the test process.
/// </summary>
[Collection(TestCgroup.Collection)]
public partial class KernelMapKindTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private const uint XdpAborted = 0, XdpDrop = 1, XdpPass = 2, XdpRedirect = 4;

    [LibraryImport("libc")]
    private static partial int usleep(uint microseconds);

    private static byte[] Packet()
    {
        var frame = new byte[64];
        frame.AsSpan(0, 6).Fill(0xff);
        frame[6] = 2;
        frame[12] = 0x88; // an ethertype kept for experiments
        frame[13] = 0xb5;
        frame[20] = 42;
        return frame;
    }

    private static BpfObject Load(string name, Dictionary<string, long>? constants = null) =>
        BpfObject.Load(ObjectWriterTests.WriteObject(name), new BpfLoadOptions { Constants = constants });

    private static ulong Result(BpfObject obj, uint slot) => obj.Maps["results"].AsTyped<uint, ulong>()[slot];

    private readonly record struct Sample(uint Magic, uint Number);

    private static List<T> Read<T>(BpfPerfBuffer<T> buffer) where T : unmanaged
    {
        var seen = new List<T>();
        buffer.Poll((int _, scoped ref readonly T record, ReadOnlySpan<byte> _) => seen.Add(record), Timeout);
        return seen;
    }

    private static void WaitFor(Func<bool> condition, Action again, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            again();
            Thread.Sleep(10);
        }

        Assert.True(condition(), what);
    }

    [KernelFact(MinKernel = "5.15")]
    public void Frames_are_redirected_to_what_the_redirect_maps_hold()
    {
        using var obj = Load("RedirectMaps");
        var packet = Packet();

        var ports = obj.Maps["ports"].AsDevMap();
        Assert.Equal(XdpPass, obj.Programs["ToPort"].TestRun(packet)); // what Redirect says to do without an entry
        ports.Set(1, "lo");
        Assert.Equal(XdpRedirect, obj.Programs["ToPort"].TestRun(packet));

        var routes = obj.Maps["routes"].AsDevMap();
        Assert.Equal(XdpAborted, obj.Programs["ToRoute"].TestRun(packet));
        routes.Set(1000, "lo", obj.Programs["OnTheWayOut"]);
        Assert.True(routes.TryGetValue(1000, out var route) && route.ProgramId != 0);
        Assert.Equal(XdpRedirect, obj.Programs["ToRoute"].TestRun(packet));
        Assert.Equal((ulong)route.ProgramId, Result(obj, 0)); // the program reads the entry too

        var cpus = obj.Maps["cpus"].AsCpuMap();
        Assert.Equal(XdpAborted, obj.Programs["ToCpu"].TestRun(packet));
        cpus.Set(0, 64);
        Assert.Equal(XdpRedirect, obj.Programs["ToCpu"].TestRun(packet));

        Assert.Equal(XdpPass, obj.Programs["ToSocket"].TestRun(packet));
    }

    [KernelFact(MinKernel = "5.15")]
    public void Programs_in_device_and_CPU_maps_run_on_redirected_frames()
    {
        using var obj = Load("RedirectMaps");
        using var passing = Load("RedirectMaps"); // its ToPort passes everything while its map is empty
        using var first = TestVethPair.Create();
        using var second = TestVethPair.Create();
        // A veth takes redirected frames natively when the other end has an XDP program.
        using var other = passing.Programs["ToPort"].AttachXdp(second.PeerName, XdpAttachMode.Native);
        obj.Maps["routes"].AsDevMap().Set(1000, second.Name, obj.Programs["OnTheWayOut"]);

        using var receiver = new TestPacketSocket(second.PeerIndex);
        using var sender = new TestPacketSocket(first.PeerIndex);
        var frame = Packet();

        using (obj.Programs["ToRoute"].AttachXdp(first.Name, XdpAttachMode.Native))
        {
            sender.Send(frame);
            Assert.True(receiver.WaitFor(frame, Timeout), "The frame did not come out of the device map's interface.");
            Assert.True(Result(obj, 2) >= 1);
        }

        obj.Maps["cpus"].AsCpuMap().Set(0, 192, obj.Programs["OnTheCpu"]);
        using (obj.Programs["ToCpu"].AttachXdp(first.Name, XdpAttachMode.Native))
            WaitFor(() => Result(obj, 3) >= 1, () => sender.Send(frame), "The CPU map's program did not run.");
    }

    [KernelFact(MinKernel = "5.15")]
    public void An_AF_XDP_socket_receives_what_the_program_redirects_to_it()
    {
        using var obj = Load("RedirectMaps");
        using var veth = TestVethPair.Create();
        using var socket = new TestXskSocket(veth.Index, queue: 0);
        obj.Maps["sockets"].AsXskMap().Set(0, socket.Handle);

        using var attachment = obj.Programs["ToSocket"].AttachXdp(veth.Name, XdpAttachMode.Native);
        using var sender = new TestPacketSocket(veth.PeerIndex);
        var frame = Packet();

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
        Assert.Equal(1ul, Result(obj, 1)); // queue 0, plus one
    }

    [KernelFact(MinKernel = "5.15")]
    public void Events_reach_the_perf_buffer_and_Output_says_when_the_ring_buffer_is_full()
    {
        using var obj = Load("RedirectMaps");
        using var events = obj.Maps["events"].AsPerfBuffer<Sample>(pagesPerCpu: 16);

        obj.Programs["Emit"].TestRun(Packet(), repeat: 1000);

        var sent = Read(events);
        Assert.NotEmpty(sent);
        Assert.All(sent, s => Assert.Equal(0x6e627066u, s.Magic));

        var kept = 0ul;
        using var ring = obj.Maps["ring"].AsRingBuf<Sample>();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        ring.Consume((scoped ref readonly Sample _) => kept++, stop.Token);

        // A page holds 255 records of 16 bytes (8 of them the record's header); the program counted the rest.
        Assert.Equal(255ul, kept);
        Assert.Equal(1000 - kept, Result(obj, 4));
    }

    [KernelFact(MinKernel = "5.15")]
    public void A_program_looks_up_a_map_in_a_map_and_uses_it()
    {
        using var obj = Load("RedirectMaps");
        var arrays = obj.Maps["arrays"].AsMapOfMaps<uint>();
        var tenants = obj.Maps["tenants"].AsMapOfMaps<uint>();
        var rings = obj.Maps["rings"].AsMapOfMaps<uint>();
        var packet = Packet();

        Assert.Equal(XdpAborted, obj.Programs["Inner"].TestRun(packet));

        using var array = arrays.CreateInner();
        using var tenant = tenants.CreateInner();
        using var events = rings.CreateInner();
        arrays.Set(0, array);
        tenants.Set(7, tenant);
        rings.Set(1, events);

        Assert.Equal(XdpDrop, obj.Programs["Inner"].TestRun(packet));
        Assert.Equal(XdpDrop, obj.Programs["Inner"].TestRun(packet));

        Assert.Equal(2ul, array.AsTyped<uint, ulong>()[1]);
        Assert.Equal(2ul, tenant.AsTyped<uint, ulong>()[3]);

        var records = 0;
        using var ring = events.AsRingBuf<Sample>();
        using var stop = new CancellationTokenSource(Timeout);
        ring.Consume((scoped ref readonly Sample s) =>
        {
            Assert.Equal(0x72696e67u, s.Magic);
            if (++records == 2)
                stop.Cancel();
        }, stop.Token);
        Assert.Equal(2, records);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.15", Cgroup2 = true)]
    public void A_program_finds_sockets_in_socket_maps_and_asks_about_the_packets_cgroup()
    {
        // From 7.3 the verifier refuses a tc program that deletes from a socket map.
        var deletes = Environment.OSVersion.Version < new Version(7, 3);
        var take = new Dictionary<string, long> { ["TakeFromSocketHash"] = 1 };
        if (!deletes)
            Assert.Contains("cannot update sockmap in this context", Assert.Throws<BpfVerifierException>(() => Load("RedirectMaps", take).Dispose()).VerifierLog);

        using var obj = Load("RedirectMaps", deletes ? take : null);
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(listener.LocalEndPoint!);
        using var server = listener.Accept();
        using var other = TestCgroup.Create();
        var cgroups = obj.Maps["cgroups"].AsCgroupArray();
        cgroups.Set(0, TestCgroup.Root!);

        Assert.Equal(1u, obj.Programs["Socket"].TestRun(Packet()));
        Assert.Equal(0ul, Result(obj, 6));

        obj.Maps["socks"].AsSockMap<uint>().Set(0, client);
        obj.Maps["namedSocks"].AsSockMap<ulong>().Set(42, client);
        cgroups.Set(0, other.Path);

        Assert.Equal(0u, obj.Programs["Socket"].TestRun(Packet()));
        Assert.Equal((ulong)((IPEndPoint)client.LocalEndPoint!).Port, Result(obj, 5));
        Assert.Equal(1ul, Result(obj, 6));
        Assert.Equal(1ul, Result(obj, 7)); // the socket's storage was deleted

        // Where the program may, it took the socket out of the socket hash, so the next packet does not find it.
        obj.Programs["Socket"].TestRun(Packet());
        Assert.Equal(deletes ? 1ul : 2ul, Result(obj, 6));
    }

    [KernelFact(MinKernel = "5.15")]
    public void A_reuseport_array_takes_the_sockets_of_a_group()
    {
        using var obj = Load("ReusePortMaps");
        using var first = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        first.SetRawSocketOption(1 /* SOL_SOCKET */, 15 /* SO_REUSEPORT */, BitConverter.GetBytes(1));
        first.Bind(new IPEndPoint(IPAddress.Loopback, 0));

        var workers = obj.Maps["workers"].AsSockMap<uint>();
        workers.Set(0, first);
        Assert.True(workers.TryGetCookie(0, out var cookie) && cookie != 0);
        Assert.True(workers.Remove(0));
        Assert.False(workers.TryGetCookie(0, out _));
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "5.15", Tracefs = true, Cgroup2 = true)]
    public void Tracing_programs_use_stack_traces_counters_and_the_storage_of_tasks_and_sockets()
    {
        using var obj = Load("TracingMaps", KernelTracingTests.NameThisThread("nbpf-maps"));
        using var cgroup = TestCgroup.Create();
        obj.Maps["counters"].AsPerfEventArray().OpenCounters(PerfSoftwareEvent.CpuClock);
        obj.Maps["cgroups"].AsCgroupArray().Set(0, cgroup.Path);
        using var packets = obj.Maps["packets"].AsPerfBuffer<Sample>();
        using var syscalls = obj.Programs["OnSyscall"].AttachTracepoint();
        using var sleeps = obj.Programs["OnSleep"].AttachKprobe();
        using var connects = obj.Programs["OnConnect"].AttachTracing();
        using var receives = obj.Programs["OnReceive"].AttachTracing();

        // Detached before the process leaves the cgroup: any thread of it may sleep, and one that did outside would overwrite what the sleep inside stored.
        cgroup.Inside(() =>
        {
            // The sleep's program deletes the storage the program of the system call's entry made, so both have to have run.
            ProbeRuns.Count(
                () => usleep(1000),
                ProbeCount.Ran(obj.Programs["OnSleep"], "what the sleep stores", () => Result(obj, 1) == 1),
                ProbeCount.Ran(
                    obj.Programs["OnSyscall"], "the task's storage deleted", () => Result(obj, 8) == 1, obj.Programs["OnSleep"]));
            sleeps.Dispose();
            return 0;
        });

        Assert.True(Result(obj, 5) > 100, "The task's storage did not start at its initial value and count up.");
        Assert.Equal(1ul, Result(obj, 8)); // the task's storage was deleted
        Assert.Equal(1ul, Result(obj, 1));
        Assert.True(Result(obj, 2) > 0, "bpf_perf_event_read gave nothing.");
        Assert.True(Result(obj, 4) > 0, "bpf_perf_event_read_value gave nothing.");
        Assert.True(obj.Maps["stacks"].AsStackTrace().TryGetStack((long)Result(obj, 0), out var kernel));
        Assert.NotEmpty(kernel);
        Assert.True(obj.Maps["userStacks"].AsStackTrace().TryGetBuildIdStack((long)Result(obj, 3), out var user));
        Assert.NotEmpty(user);

        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(listener.LocalEndPoint!);

        Assert.Equal(1ul, Result(obj, 6));
        Assert.True(obj.Maps["perSocket"].AsStorage<ulong>().TryGetValue(client.SafeHandle, out var connections));
        Assert.Equal(1ul, connections);

        // The connection's packets went through ip_rcv, in this process's context.
        var seen = Read(packets);
        Assert.NotEmpty(seen);
        Assert.All(seen, s => Assert.Equal(0x736b62u, s.Magic));
        Assert.Equal(1ul, Result(obj, 7));
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "5.15")]
    public void A_tracing_program_outputs_the_frame_of_a_generic_XDP_redirect()
    {
        using var obj = Load("XdpOutputTracing");
        using var redirect = Load("RedirectMaps");
        using var first = TestVethPair.Create();
        using var second = TestVethPair.Create();
        redirect.Maps["ports"].AsDevMap().Set(1, second.Name);
        using var frames = obj.Maps["frames"].AsPerfBuffer<Sample>();
        using var tracing = obj.Programs["OnRedirect"].AttachTracing();
        using var generic = redirect.Programs["ToPort"].AttachXdp(first.Name, XdpAttachMode.Generic);
        using var sender = new TestPacketSocket(first.PeerIndex);

        var seen = new List<Sample>();
        WaitFor(
            () =>
            {
                frames.Poll((int _, scoped ref readonly Sample s, ReadOnlySpan<byte> _) => seen.Add(s), TimeSpan.FromMilliseconds(10));
                return seen.Count > 0;
            },
            () => sender.Send(Packet()), "No frame was output.");
        Assert.All(seen, s => Assert.Equal(0x786470u, s.Magic));
    }

    [KernelFact(MinKernel = "5.16")]
    public void A_bloom_filter_is_asked_and_added_to_by_the_program()
    {
        using var obj = Load("BloomMaps");
        var seen = obj.Maps["seen"].AsBloomFilter<ulong>();
        var probe = obj.Global<ulong>("probe");
        var addition = obj.Global<ulong>("addition");
        var found = obj.Global<ulong>("found");
        seen.Add(42);

        probe.Value = 42;
        addition.Value = 77;
        obj.Programs["Ask"].TestRun(Packet());
        Assert.Equal(1ul, found.Value);
        Assert.True(seen.MayContain(77));

        probe.Value = 1_000_003;
        addition.Value = 0;
        obj.Programs["Ask"].TestRun(Packet());
        Assert.Equal(0ul, found.Value);
    }

    [KernelFact(MinKernel = "6.1")]
    public void A_program_drains_the_records_the_host_wrote_to_a_user_ring_buffer()
    {
        using var obj = BpfObject.Load(MapKindObjectTests.Newer("UserRingMaps", new CompilerOptions { TargetKernel = new KernelVersion(6, 1) }));
        using var orders = obj.Maps["orders"].AsUserRingBuf();

        Assert.True(orders.TryWrite(5ul));
        Assert.True(orders.TryWrite(7ul));
        obj.Programs["Drain"].TestRun(Packet());

        Assert.Equal(12ul, obj.Global<ulong>("sum").Value);
        Assert.Equal(2ul, obj.Global<ulong>("drained").Value);
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "6.2", Tracefs = true, Cgroup2 = true)]
    public void A_cgroups_storage_counts_what_its_tasks_do()
    {
        var bytes = MapKindObjectTests.Newer("CgroupStorageMaps", new CompilerOptions { TargetKernel = new KernelVersion(6, 2) });
        using var obj = BpfObject.Load(bytes, new BpfLoadOptions { Constants = KernelTracingTests.NameThisThread("nbpf-cgroups") });
        using var cgroup = TestCgroup.Create();
        using var syscalls = obj.Programs["OnSyscall"].AttachTracepoint();

        using var directory = BpfStorageKey.Cgroup(cgroup.Path);
        ProbeRuns.Count(
            () => cgroup.Inside(() => usleep(1000)),
            ProbeCount.Ran(
                obj.Programs["OnSyscall"], "the cgroup's count", () => obj.Maps["perCgroup"].AsStorage<ulong>().TryGetValue(directory, out _)));

        Assert.True(obj.Maps["perCgroup"].AsStorage<ulong>().TryGetValue(directory, out var calls));
        Assert.True(calls >= 1);
        Assert.Equal(1ul, obj.Maps["results"].AsTyped<uint, ulong>()[1]); // the other storage was deleted
    }

    private static void Unpin(string root)
    {
        foreach (var pin in Directory.GetFiles(root))
            File.Delete(pin);
        Directory.Delete(root);
    }

    [KernelFact(MinKernel = "5.15", Pinning = true)]
    public void The_next_load_takes_the_pinned_maps_of_these_kinds_again()
    {
        var bytes = ObjectWriterTests.WriteObject("PinnedMapKinds");
        var root = Directory.CreateDirectory(Path.Combine(BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}")).FullName;
        var options = new BpfLoadOptions { PinRootPath = root };
        try
        {
            using (var first = BpfObject.Load(bytes, options))
            {
                Assert.All(first.Maps.Values, m => Assert.False(m.Reused));
                first.Maps["pinnedPorts"].AsDevMap().Set(1, "lo");
            }

            // The kernel adds a flag to device maps and gives a perf event array the size nobody asked for: neither makes them other maps.
            using var second = BpfObject.Load(bytes, options);
            Assert.All(second.Maps.Values, m => Assert.True(m.Reused, m.Name));
            Assert.True(second.Maps["pinnedPorts"].AsDevMap().TryGetValue(1, out _));
            Assert.Equal(XdpRedirect, second.Programs["Redirect"].TestRun(Packet()));

            // An inner map is made to the object's template, for a map that was taken from its pin too.
            var arrays = second.Maps["pinnedArrays"].AsMapOfMaps<uint>();
            using var inner = arrays.CreateInner();
            arrays.Set(0, inner);
            second.Programs["Redirect"].TestRun(Packet());
            Assert.Equal(1ul, inner.AsTyped<uint, ulong>()[0]);

            using var opened = BpfObjectMap.Open(Path.Combine(root, "pinnedPorts"));
            Assert.True(opened.AsDevMap().TryGetValue(1, out var port));
            Assert.Equal(NetworkInterfaces.IndexOf("lo"), port.InterfaceIndex);
        }
        finally
        {
            Unpin(root);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.9", Pinning = true)]
    public void A_pinned_arena_with_an_address_keeps_what_it_holds_for_the_next_load()
    {
        var bytes = ObjectWriterTests.WriteObject("PinnedArena");
        var root = Directory.CreateDirectory(Path.Combine(BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}")).FullName;
        var options = new BpfLoadOptions { PinRootPath = root };
        try
        {
            using (var first = BpfObject.Load(bytes, options))
            {
                Assert.Equal(0x1000_0000_0000ul, first.Maps["pinnedMemory"].AsArena().Address);
                first.Programs["Bump"].TestRun(Packet());
                Assert.Equal(6ul, first.Global<ulong>("kept").Value);
            }

            using (var second = BpfObject.Load(bytes, options))
            {
                Assert.True(second.Maps["pinnedMemory"].Reused);
                Assert.Equal(6ul, second.Global<ulong>("kept").Value); // not set back to what the object starts it as
                second.Programs["Bump"].TestRun(Packet());
                Assert.Equal(7ul, second.Global<ulong>("kept").Value);
            }

            using var opened = BpfObjectMap.Open(Path.Combine(root, "pinnedMemory"));
            Assert.Equal(0x1000_0000_0000ul, opened.AsArena().Address);
        }
        finally
        {
            Unpin(root);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.9", Pinning = true)]
    public void A_pinned_arena_without_an_address_says_why_it_cannot_be_mapped_again()
    {
        using var obj = Load("ArenaMaps");
        var path = Path.Combine(BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}");
        obj.Maps["memory"].Pin(path);
        try
        {
            using var opened = BpfObjectMap.Open(path);
            var refused = Assert.Throws<BpfException>(() => opened.AsArena());
            Assert.Contains("[ArenaAddress]", refused.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "6.9")]
    public void A_program_allocates_and_frees_pages_of_an_arena()
    {
        using var obj = Load("ArenaPages", KernelTracingTests.NameThisThread("nbpf-pages"));
        var arena = obj.Maps["memory"].AsArena();
        var page = obj.Global<ulong>("page");

        using (obj.Programs["Allocate"].AttachTracing())
            obj.Programs["Allocate"].TestRunTracing(); // calls the hooked function

        Assert.NotEqual(0ul, page.Value);
        Assert.Equal(0x6e627066ul, arena.Ref<ulong>(page.Value));

        using (obj.Programs["Free"].AttachTracing())
            obj.Programs["Free"].TestRunTracing();

        // The page is gone: touching it makes a new one, of zeros.
        Assert.Equal(0ul, arena.Ref<ulong>(page.Value));
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "6.16")]
    public void A_reserved_page_of_an_arena_is_not_allocated()
    {
        using var obj = Load("ArenaReserve", KernelTracingTests.NameThisThread("nbpf-reserve"));
        var arena = obj.Maps["memory"].AsArena();
        obj.Global<ulong>("address").Value = arena.Address + (ulong)Environment.SystemPageSize;
        obj.Global<ulong>("allocated").Value = 1;

        using (obj.Programs["Reserve"].AttachTracing())
            obj.Programs["Reserve"].TestRunTracing();

        Assert.Equal(0, obj.Global<long>("first").Value);
        Assert.True(obj.Global<long>("again").Value < 0, "A reserved page was reserved twice.");
        Assert.Equal(0ul, obj.Global<ulong>("allocated").Value);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "6.9")]
    public void A_program_uses_the_globals_and_the_pointers_of_an_arena()
    {
        using var obj = Load("ArenaMaps");
        var arena = obj.Maps["memory"].AsArena();
        var counter = obj.Global<ulong>("counter");
        Assert.Equal(5ul, counter.Value);

        // A list of two nodes, of a value and the next node's address each.
        ulong first = arena.Address + (ulong)Environment.SystemPageSize, second = first + 64;
        var nodes = arena.Span<ulong>(first, 2);
        nodes[0] = 30;
        nodes[1] = second;
        arena.Ref<ulong>(second) = 12;
        obj.Global<ulong>("address").Value = first;

        obj.Programs["Bump"].TestRun(Packet());
        Assert.Equal(6ul, counter.Value);
        Assert.Equal(42ul, obj.Global<ulong>("seen").Value);
        Assert.Equal(31ul, arena.Ref<ulong>(first));
        Assert.Equal(13ul, arena.Ref<ulong>(second));
    }
}
