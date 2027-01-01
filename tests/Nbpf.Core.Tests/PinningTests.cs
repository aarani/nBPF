using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Pinning to the BPF filesystem and opening what is pinned there: maps, programs and the loader's pin options. Attachments are pinned in the tests of
/// each kind (a link's pin keeps the program attached). Skipped where bpffs is not mounted at /sys/fs/bpf (eng/test-linux.sh and the QEMU guest mount it).
/// </summary>
public class PinningTests
{
    private const int EPERM = 1, EACCES = 13, EEXIST = 17;

    private static readonly byte[] PinningObject =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "pinning.bpf.o"));

    private static readonly byte[] Packet = new byte[64];

    [KernelFeatureFact(MapType = BpfMapType.Hash, Pinning = true)]
    public void A_pinned_map_keeps_its_entries_and_opens_with_its_type()
    {
        using var pins = new PinDirectory();
        using (var made = BpfMap<uint, ulong>.Create(BpfMapType.Hash, maxEntries: 8, name: "t_pinned"))
        {
            made[1] = 42;
            made.Pin(pins["counts"]);
        }

        using (var opened = BpfMap<uint, ulong>.Open(pins["counts"]))
        {
            Assert.Equal(BpfMapType.Hash, opened.Type);
            Assert.Equal(8u, opened.MaxEntries);
            Assert.Equal(42UL, opened[1]);
            opened[2] = 7;
        }

        using var map = BpfObjectMap.Open(pins["counts"]);
        Assert.Equal("t_pinned", map.Name);
        Assert.Equal((4u, 8u, 8u), (map.KeySize, map.ValueSize, map.MaxEntries));
        Assert.Equal(pins["counts"], map.PinnedPath);
        Assert.Equal(7UL, map.AsTyped<uint, ulong>()[2]);

        // Disposing a view of an opened map leaves the map's fd to the map.
        using (map.AsTyped<uint, ulong>()) { }
        Assert.False(map.Handle.IsClosed);

        Assert.True(BpfFs.Unpin(pins["counts"]));
        Assert.False(BpfFs.Unpin(pins["counts"]));
        var gone = Assert.Throws<BpfException>(() => BpfObjectMap.Open(pins["counts"]));
        Assert.Equal(2, gone.Errno);
        Assert.Contains("Nothing is pinned", gone.Message);
    }

    [KernelFeatureFact(MapType = BpfMapType.Hash, Pinning = true)]
    public void Opening_checks_the_kind_and_the_sizes_of_the_map()
    {
        using var pins = new PinDirectory();
        using (var hash = BpfMap<uint, ulong>.Create(BpfMapType.Hash, maxEntries: 4))
            hash.Pin(pins["hash"]);

        var wrongKey = Assert.Throws<ArgumentException>(() => BpfMap<ulong, ulong>.Open(pins["hash"]));
        Assert.Contains("4-byte keys", wrongKey.Message);
        var wrongValue = Assert.Throws<ArgumentException>(() => BpfMap<uint, uint>.Open(pins["hash"]));
        Assert.Contains("8-byte values", wrongValue.Message);
        Assert.Throws<InvalidOperationException>(() => BpfPerCpuMap<uint, ulong>.Open(pins["hash"]));
        Assert.Throws<InvalidOperationException>(() => BpfSequenceMap<ulong>.Open(pins["hash"]));
        Assert.Throws<InvalidOperationException>(() => BpfRingBuf<ulong>.Open(pins["hash"]));

        var notAProgram = Assert.Throws<BpfException>(() => BpfProgram.Open(pins["hash"]));
        Assert.Contains("is a pinned map, not a program", notAProgram.Message);
        var notALink = Assert.Throws<BpfException>(() => BpfLink.Open(pins["hash"]));
        Assert.Contains("is a pinned map, not a link", notALink.Message);
    }

    [KernelFeatureFact(MapType = BpfMapType.PerCpuArray, Pinning = true)]
    public void Per_cpu_maps_open_as_per_cpu_maps()
    {
        using var pins = new PinDirectory();
        using (var made = BpfSyscallMap(BpfMapType.PerCpuArray, 4, 8, 1))
            BpfFs.Pin(made, pins["percpu"]);

        Assert.Throws<InvalidOperationException>(() => BpfMap<uint, ulong>.Open(pins["percpu"]));
        using var map = BpfPerCpuMap<uint, ulong>.Open(pins["percpu"]);
        map.UpdateAll(0, 3);
        Assert.All(map[0], value => Assert.Equal(3UL, value));
    }

    [KernelFeatureFact(MapType = BpfMapType.Queue, Pinning = true)]
    public void A_queue_opens_as_a_queue()
    {
        using var pins = new PinDirectory();
        using (var made = BpfSyscallMap(BpfMapType.Queue, 0, 8, 4))
            BpfFs.Pin(made, pins["queue"]);

        using (var pushing = BpfSequenceMap<ulong>.Open(pins["queue"]))
            pushing.Push(5);
        using var popping = BpfSequenceMap<ulong>.Open(pins["queue"]);
        Assert.True(popping.TryPop(out var value));
        Assert.Equal(5UL, value);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf, Pinning = true)]
    public void A_ring_buffer_opens_as_its_consumer()
    {
        using var pins = new PinDirectory();
        using (var made = BpfRingBuf<ulong>.Create((uint)Environment.SystemPageSize, "t_ring"))
            made.Pin(pins["events"]);

        using var opened = BpfRingBuf<ulong>.Open(pins["events"]);
        Assert.Equal((uint)Environment.SystemPageSize, opened.Size);
    }

    [KernelFeatureFact(MapType = BpfMapType.Array, Pinning = true)]
    public void A_map_opened_read_only_refuses_writes_and_says_so()
    {
        using var pins = new PinDirectory();
        using (var made = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1))
        {
            made[0] = 9;
            made.Pin(pins["config"]);
        }

        using var map = BpfMap<uint, ulong>.Open(pins["config"], BpfMapAccess.ReadOnly);
        Assert.Equal(9UL, map[0]);
        var refused = Assert.Throws<BpfPermissionException>(() => map[0] = 1);
        Assert.Contains("read-only", refused.Message);

        using var writing = BpfMap<uint, ulong>.Open(pins["config"], BpfMapAccess.WriteOnly);
        writing[0] = 5;
        Assert.Equal(5UL, map[0]);
        var unreadable = Assert.Throws<BpfPermissionException>(() => writing[0]);
        Assert.Contains("write-only", unreadable.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_pinned_program_opens_and_runs()
    {
        using var pins = new PinDirectory();
        using (var made = BpfProgram.Load(BpfProgType.Xdp, [Asm.MovImm(Reg.R0, 2), Asm.Exit()], name: "t_pass"))
            made.Pin(pins["pass"]);

        using var program = BpfProgram.Open(pins["pass"]);
        Assert.Equal(BpfProgType.Xdp, program.Type);
        Assert.Null(program.SectionName);
        Assert.Equal(2u, program.TestRun(Packet));

        using var named = BpfProgram.Open(pins["pass"], "xdp");
        Assert.Equal("xdp", named.SectionName);
        var wrong = Assert.Throws<ArgumentException>(() => BpfProgram.Open(pins["pass"], "kprobe/do_exit"));
        Assert.Contains("Xdp", wrong.Message);
        var notAMap = Assert.Throws<BpfException>(() => BpfObjectMap.Open(pins["pass"]));
        Assert.Contains("is a pinned program, not a map", notAMap.Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.CgroupSockAddr, Pinning = true)]
    public void A_section_name_gives_an_opened_program_its_hook()
    {
        using var pins = new PinDirectory();
        using (var made = BpfProgram.LoadCgroup(CgroupAttachType.Inet4Connect, [Asm.MovImm(Reg.R0, 1), Asm.Exit()]))
            made.Pin(pins["connect"]);

        using var bare = BpfProgram.Open(pins["connect"]);
        Assert.Null(bare.CgroupAttachType);
        using var program = BpfProgram.Open(pins["connect"], "cgroup/connect4");
        Assert.Equal(CgroupAttachType.Inet4Connect, program.CgroupAttachType);
    }

    [KernelFeatureFact(MapType = BpfMapType.Array, Pinning = true)]
    public void Pinning_says_what_is_wrong_with_the_path()
    {
        using var pins = new PinDirectory();
        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);

        var outside = Path.Combine(Path.GetTempPath(), $"nbpf-{Guid.NewGuid():N}");
        var notBpfFs = Assert.Throws<BpfException>(() => map.Pin(outside));
        Assert.Contains("not on a BPF filesystem", notBpfFs.Message);
        Assert.Contains("mount -t bpf", notBpfFs.Message);
        var open = Assert.Throws<BpfException>(() => BpfObjectMap.Open(outside));
        Assert.Contains("not on a BPF filesystem", open.Message);
        Assert.Throws<InvalidOperationException>(() => BpfFs.Unpin(outside));

        var dotted = Assert.Throws<ArgumentException>(() => map.Pin(pins["counts.v2"]));
        Assert.Contains("'.'", dotted.Message);
        Assert.Throws<ArgumentException>(() => map.Pin(pins["v1.0/counts"]));

        map.Pin(pins["deeper/counts"]); // the directories are made
        var twice = Assert.Throws<BpfException>(() => map.Pin(pins["deeper/counts"]));
        Assert.Equal(EEXIST, twice.Errno);
        Assert.Contains("already pinned", twice.Message);

        Assert.True(BpfFs.IsOnBpfFs(pins["not/there/yet"]));
        Assert.False(BpfFs.IsOnBpfFs(outside));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_map_pinned_by_name_is_reused_by_the_next_load()
    {
        using var pins = new PinDirectory();
        var options = new BpfLoadOptions { PinRootPath = pins.Path };

        using (var first = BpfObject.Load(PinningObject, options))
        {
            Assert.False(first.Maps["pinned_counts"].Reused);
            Assert.Equal(pins["pinned_counts"], first.Maps["pinned_counts"].PinnedPath);
            Assert.Null(first.Maps["private_counts"].PinnedPath);
            Run(first);
            Assert.Equal((1UL, 1UL, 1UL), Counts(first));
        }

        using var second = BpfObject.Load(PinningObject, options);
        Assert.True(second.Maps["pinned_counts"].Reused);
        Assert.False(second.Maps["private_counts"].Reused);
        Run(second);
        // The pinned map goes on counting; the others start again.
        Assert.Equal((2UL, 1UL, 1UL), Counts(second));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_load_that_another_beats_to_the_pin_takes_the_others_map()
    {
        using var pins = new PinDirectory();
        BpfObject? first = null;
        var options = new BpfLoadOptions
        {
            PinRootPath = pins.Path,
            // A loader that started at the same moment: it pins its map after this one found none and before this one pins its own.
            BeforeMapPin = _ => first ??= BpfObject.Load(PinningObject, new BpfLoadOptions { PinRootPath = pins.Path }),
        };

        try
        {
            using var second = BpfObject.Load(PinningObject, options);
            Assert.NotNull(first);
            Assert.False(first.Maps["pinned_counts"].Reused);
            Assert.True(second.Maps["pinned_counts"].Reused);
            Assert.Equal(pins["pinned_counts"], second.Maps["pinned_counts"].PinnedPath);
            Run(first);
            Run(second);
            // One map between them; each has its own of the others.
            Assert.Equal((2UL, 1UL, 1UL), Counts(second));
        }
        finally
        {
            first?.Dispose();
        }

        Assert.True(File.Exists(pins["pinned_counts"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_load_that_another_beats_to_the_pin_with_another_map_is_refused_and_leaves_the_pin()
    {
        using var pins = new PinDirectory();
        var options = new BpfLoadOptions
        {
            PinRootPath = pins.Path,
            BeforeMapPin = path =>
            {
                using var other = BpfMap<uint, uint>.Create(BpfMapType.Array, maxEntries: 2);
                other.Pin(path);
            },
        };

        var mismatch = Assert.Throws<BpfException>(() => BpfObject.Load(PinningObject, options));
        Assert.Contains("pinned_counts", mismatch.Message);
        Assert.Contains("value size 4 pinned, 8 in the object", mismatch.Message);
        Assert.True(File.Exists(pins["pinned_counts"])); // the other loader's, which this load did not make
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void Maps_and_global_data_can_be_pinned_by_the_load_options()
    {
        using var pins = new PinDirectory();
        var options = new BpfLoadOptions
        {
            PinRootPath = pins.Path,
            MapPinPaths = new Dictionary<string, string> { ["private_counts"] = pins["other/private"], [".bss"] = pins["bss"], ["pinned_counts"] = pins["moved"] },
        };

        using (var first = BpfObject.Load(PinningObject, options))
            Run(first);
        using var second = BpfObject.Load(PinningObject, options);
        Run(second);

        Assert.Equal((2UL, 2UL, 2UL), Counts(second));
        Assert.True(second.Maps[".bss"].Reused);
        Assert.False(File.Exists(pins["pinned_counts"])); // the path given replaces the name's
        Assert.True(File.Exists(pins["moved"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void A_pinned_map_that_does_not_match_is_refused_and_nothing_stays_pinned_from_that_load()
    {
        using var pins = new PinDirectory();
        using (var other = BpfMap<uint, uint>.Create(BpfMapType.Array, maxEntries: 2))
            other.Pin(pins["private"]);

        var options = new BpfLoadOptions
        {
            PinRootPath = pins.Path,
            MapPinPaths = new Dictionary<string, string> { ["private_counts"] = pins["private"] },
        };
        var mismatch = Assert.Throws<BpfException>(() => BpfObject.Load(PinningObject, options));
        Assert.Contains("private_counts", mismatch.Message);
        Assert.Contains("value size 4 pinned, 8 in the object", mismatch.Message);
        Assert.Contains("max entries 2 pinned, 1 in the object", mismatch.Message);
        Assert.Equal(new BpfPinFailure(pins["private"], "private_counts", null), BpfPinFailure.Of(mismatch));

        // pinned_counts was made and pinned before the mismatch was found, and unpinned again; what was there stays.
        Assert.False(File.Exists(pins["pinned_counts"]));
        Assert.True(File.Exists(pins["private"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void Programs_are_pinned_on_load()
    {
        using var pins = new PinDirectory();
        var options = new BpfLoadOptions
        {
            PinRootPath = pins.Path,
            ProgramPinPaths = new Dictionary<string, string> { ["count_packets"] = pins["program"] },
        };
        BpfObject.Load(PinningObject, options).Dispose();

        using var program = BpfProgram.Open(pins["program"]);
        Assert.Equal(2u, program.TestRun(Packet));
        using var counts = BpfMap<uint, ulong>.Open(pins["pinned_counts"]);
        Assert.Equal(1UL, counts[0]);

        // A second load finds something there, fails, and leaves what it reused.
        var taken = Assert.Throws<BpfException>(() => BpfObject.Load(PinningObject, options));
        Assert.Equal(EEXIST, taken.Errno);
        Assert.Equal(new BpfPinFailure(pins["program"], null, "count_packets"), BpfPinFailure.Of(taken));
        Assert.True(File.Exists(pins["pinned_counts"]));
        Assert.True(File.Exists(pins["program"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp, Pinning = true)]
    public void Pin_options_that_name_nothing_of_the_object_are_refused()
    {
        using var pins = new PinDirectory();
        BpfLoadOptions Maps(string name) => new() { PinRootPath = pins.Path, MapPinPaths = new Dictionary<string, string> { [name] = pins["x"] } };

        Assert.Contains("nbpf_nothing", Assert.Throws<ArgumentException>(() => BpfObject.Load(PinningObject, Maps("nbpf_nothing"))).Message);
        Assert.Contains(".rodata", Assert.Throws<ArgumentException>(() => BpfObject.Load(PinningObject, Maps(".rodata"))).Message);
        var program = new BpfLoadOptions { PinRootPath = pins.Path, ProgramPinPaths = new Dictionary<string, string> { ["nbpf_nothing"] = pins["y"] } };
        Assert.Contains("nbpf_nothing", Assert.Throws<ArgumentException>(() => BpfObject.Load(PinningObject, program)).Message);
        var same = new BpfLoadOptions { PinRootPath = pins.Path, MapPinPaths = new Dictionary<string, string> { ["private_counts"] = pins["pinned_counts"] } };
        Assert.Throws<ArgumentException>(() => BpfObject.Load(PinningObject, same));
        Assert.False(File.Exists(pins["pinned_counts"]));
    }

    [KernelFeatureFact(MapType = BpfMapType.Array, Pinning = true)]
    public void Unpin_leaves_a_symbolic_link_from_another_file_system_and_the_pin_it_points_to()
    {
        using var pins = new PinDirectory();
        using var map = BpfMap<uint, ulong>.Create(BpfMapType.Array, maxEntries: 1);
        map.Pin(pins["counts"]);
        var link = Path.Combine(Path.GetTempPath(), $"nbpf-{Guid.NewGuid():N}");
        File.CreateSymbolicLink(link, pins["counts"]);
        try
        {
            Assert.False(BpfFs.IsOnBpfFs(Path.GetTempPath()));
            Assert.Throws<InvalidOperationException>(() => BpfFs.Unpin(link));
            Assert.Equal(pins["counts"], new FileInfo(link).LinkTarget);
            Assert.True(File.Exists(pins["counts"]));
        }
        finally
        {
            File.Delete(link);
        }

        Assert.True(BpfFs.Unpin(pins["counts"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.RawTracepoint, Pinning = true)]
    public void A_raw_tracepoint_attachment_is_pinned_as_a_link_from_5_7_on()
    {
        using var pins = new PinDirectory();
        using var program = BpfProgram.Load(BpfProgType.RawTracepoint, [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);
        using var attached = OpenRawTracepoint(program, "sched_switch");

        // Before 5.7 the fd of BPF_RAW_TRACEPOINT_OPEN is no bpf_link, and BPF_OBJ_PIN refuses it with EINVAL.
        if (Environment.OSVersion.Version < new Version(5, 7))
        {
            var missing = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfFs.Pin(attached, pins["raw"]));
            Assert.Equal("5.7", missing.MinimumKernel);
            Assert.False(File.Exists(pins["raw"]));
            return;
        }

        BpfFs.Pin(attached, pins["raw"]);
        using var link = BpfLink.Open(pins["raw"]);
        Assert.Equal(Environment.OSVersion.Version < new Version(5, 8) ? BpfLinkType.Unspecified : BpfLinkType.RawTracepoint, link.Type);
        Assert.True(BpfFs.Unpin(pins["raw"]));
    }

    [LinuxFact]
    public void Load_options_keep_their_pins_when_constants_are_added()
    {
        var paths = new Dictionary<string, string> { ["m"] = "/sys/fs/bpf/m" };
        var options = new BpfLoadOptions { PinRootPath = "/sys/fs/bpf/app", MapPinPaths = paths, ProgramPinPaths = paths };

        var copy = options.WithConstants(new Dictionary<string, long> { ["limit"] = 1 });

        Assert.Equal("/sys/fs/bpf/app", copy.PinRootPath);
        Assert.Same(paths, copy.MapPinPaths);
        Assert.Same(paths, copy.ProgramPinPaths);
        Assert.Equal(1, copy.Constants!["limit"]);
    }

    private static BpfMapHandle BpfSyscallMap(BpfMapType type, uint keySize, uint valueSize, uint maxEntries)
        => BpfSyscall.CreateMap(type, keySize, valueSize, maxEntries);

    /// <summary>BPF_RAW_TRACEPOINT_OPEN on a named tracepoint: what holds the program, a bpf_link from 5.7 on.</summary>
    private static BpfLinkHandle OpenRawTracepoint(BpfProgram program, string tracepoint)
    {
        var name = GCHandle.Alloc(Encoding.ASCII.GetBytes(tracepoint + '\0'), GCHandleType.Pinned);
        try
        {
            var attr = new RawTracepointOpenAttr { Name = (ulong)name.AddrOfPinnedObject(), ProgFd = (uint)program.Handle.Fd };
            int fd = BpfSyscall.Invoke(BpfCmd.RawTracepointOpen, ref attr);
            Assert.True(fd >= 0, $"BPF_RAW_TRACEPOINT_OPEN on {tracepoint} failed with errno {-fd}");
            var handle = new BpfLinkHandle();
            handle.SetFd(fd);
            return handle;
        }
        finally
        {
            name.Free();
        }
    }

    private static void Run(BpfObject obj) => Assert.Equal(2u, obj.Programs["count_packets"].TestRun(Packet));

    /// <summary>The pinned map's count, the private map's and the .bss one's.</summary>
    private static (ulong Pinned, ulong Private, ulong Runs) Counts(BpfObject obj) =>
        (obj.Maps["pinned_counts"].AsTyped<uint, ulong>()[0], obj.Maps["private_counts"].AsTyped<uint, ulong>()[0], obj.Global<ulong>("runs").Value);
}
