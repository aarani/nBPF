using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// nBPF's loader running objects built the way libbpf programs are: tests/Interop/*.bpf.c include libbpf's headers and a vmlinux.h made from the running kernel's BTF, and
/// <c>eng/interop-libbpf-objects.sh</c> builds them with clang into the directory <c>NBPF_INTEROP_DIR</c> names. Without that variable these tests do nothing (the script is what
/// runs them, in CI), because nothing here builds them. The other direction, libbpf loading what nBPF's compiler writes, is <c>eng/interop-bpftool.sh</c>.
/// </summary>
public class InteropTests
{
    private const int MagicPid = 0x6E425047; // "nBPG": the tracepoint tests of this assembly use their own, so that classes that run in parallel cannot count each other's calls

    private static string? Directory => Environment.GetEnvironmentVariable("NBPF_INTEROP_DIR");

    /// <summary>True when the script that builds the objects is what runs the tests: then a test with no objects to load is a failure, not a pass.</summary>
    private static bool NoObjects()
    {
        if (Directory is not null)
            return false;
        Assert.False(Environment.GetEnvironmentVariable("NBPF_INTEROP_REQUIRED") == "1", "NBPF_INTEROP_REQUIRED is set but NBPF_INTEROP_DIR is not: the objects were not given to the tests");
        return true;
    }

    private static byte[] Object(string name)
    {
        var path = Path.Combine(Directory!, name + ".bpf.o");
        Assert.True(File.Exists(path), $"{path} was not built");
        return File.ReadAllBytes(path);
    }

    [DllImport("libc")]
    private static extern int getpgid(int pid);

    /// <summary>An Ethernet frame carrying an IPv4 packet of the given protocol, with a UDP header after it (its destination port is <paramref name="port"/>; a TCP frame has the same bytes).</summary>
    private static byte[] Frame(byte protocol, ushort port)
    {
        var frame = new byte[64];
        frame[12] = 0x08;                       // EtherType 0x0800
        frame[14] = 0x45;                       // IPv4, header of five words
        frame[16] = 0; frame[17] = 50;          // total length
        frame[22] = 64;                         // TTL
        frame[23] = protocol;
        new byte[] { 10, 0, 0, 1 }.CopyTo(frame, 26);   // source
        new byte[] { 10, 0, 0, 2 }.CopyTo(frame, 30);   // destination
        frame[34] = 0x04; frame[35] = 0xD2;     // source port 1234
        frame[36] = (byte)(port >> 8); frame[37] = (byte)port;
        frame[38] = 0; frame[39] = 8;           // UDP length
        return frame;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct DropEvent
    {
        public uint Source;
        public ushort Port;
        public ushort Reserved;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_libbpf_style_firewall_takes_its_port_from_rodata_and_counts_drops_in_every_kind_of_map()
    {
        if (NoObjects())
            return;

        using var obj = BpfObject.Load(Object("xdp_firewall"), new BpfLoadOptions { Constants = new Dictionary<string, long> { ["blocked_port"] = 53 } });
        var firewall = obj.Programs["firewall"];
        Assert.Equal("xdp", firewall.SectionName);

        Assert.Equal(1u, firewall.TestRun(Frame(17, 53)));   // UDP to the blocked port: XDP_DROP
        Assert.Equal(1u, firewall.TestRun(Frame(17, 53)));
        Assert.Equal(2u, firewall.TestRun(Frame(17, 54)));   // another port: XDP_PASS
        Assert.Equal(2u, firewall.TestRun(Frame(6, 53)));    // TCP: XDP_PASS

        var byProtocol = obj.Maps["by_protocol"].AsPerCpu<uint, ulong>();
        Assert.Equal(3ul, byProtocol[17u].Aggregate(0ul, (sum, c) => sum + c));
        Assert.Equal(1ul, byProtocol[6u].Aggregate(0ul, (sum, c) => sum + c));
        Assert.Equal(4ul, obj.Maps[".bss"].AsTyped<uint, ulong>()[0u]);   // `total`, the one global in .bss

        var events = new List<DropEvent>();
        using var ring = obj.Maps["drops"].AsRingBuf<DropEvent>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        ring.Consume((scoped ref readonly DropEvent e) =>
        {
            events.Add(e);
            if (events.Count == 2)
                stop.Cancel();
        }, stop.Token);
        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.Equal((53, BitConverter.ToUInt32([10, 0, 0, 1])), (e.Port, e.Source)));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void A_libbpf_style_tracepoint_and_kprobe_count_and_a_core_read_agrees_with_the_kernel()
    {
        if (NoObjects())
            return;

        using var obj = BpfObject.Load(Object("trace"), new BpfLoadOptions { Constants = new Dictionary<string, long> { ["magic_pid"] = MagicPid } });
        Assert.Equal("tracepoint/syscalls/sys_enter_getpgid", obj.Programs["on_getpgid"].SectionName);
        Assert.Equal("kprobe/do_sys_openat2", obj.Programs["on_open"].SectionName);

        using var tracepoint = obj.Programs["on_getpgid"].AttachTracepoint();
        using var kprobe = obj.Programs["on_open"].AttachKprobe();

        const int Calls = 5;
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var onGetpgid = obj.Programs["on_getpgid"];
        ProbeRuns.Count(
            () =>
            {
                for (var i = 0; i < Calls; i++)
                    getpgid(MagicPid);
                for (var i = 0; i < 3; i++)
                    File.OpenHandle("/proc/self/status").Dispose();
            },
            ProbeCount.Exactly(onGetpgid, "the tracepoint's calls with the magic pid", () => counts[0u], Calls),
            ProbeCount.Exactly(onGetpgid, "calls where task->tgid through CO-RE was the helper's tgid", () => counts[1u], Calls),
            ProbeCount.AtLeast(obj.Programs["on_open"], "the kprobe's opens with dfd == AT_FDCWD", () => counts[2u], 3));
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct LpmKey
    {
        public uint PrefixLength;
        public uint Address;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Maps_of_several_types_declared_the_libbpf_way_are_created_and_shared_with_the_program()
    {
        if (NoObjects())
            return;

        using var obj = BpfObject.Load(Object("maps"));
        Assert.Equal(BpfMapType.LpmTrie, obj.Maps["routes"].Type);
        Assert.Equal(BpfMapType.Queue, obj.Maps["work"].Type);
        Assert.Equal(BpfMapType.LruHash, obj.Maps["recent"].Type);
        Assert.Equal(BpfMapType.PerCpuHash, obj.Maps["per_cpu"].Type);
        Assert.Equal(BpfMapType.Array, obj.Maps["answer"].Type);
        Assert.Equal(1u, obj.Maps["routes"].Flags);   // BPF_F_NO_PREALLOC, which the object's map_flags asked for

        var routes = obj.Maps["routes"].AsTyped<LpmKey, uint>();
        routes[new LpmKey { PrefixLength = 8, Address = BitConverter.ToUInt32([10, 0, 0, 0]) }] = 1;
        routes[new LpmKey { PrefixLength = 16, Address = BitConverter.ToUInt32([10, 1, 0, 0]) }] = 5;

        var zoo = obj.Programs["zoo"];
        Assert.Equal(1u, zoo.TestRun(Frame(17, 1)));
        Assert.Equal(1u, zoo.TestRun(Frame(17, 1)));

        Assert.Equal(5u, obj.Maps["answer"].AsTyped<uint, uint>()[0u]);   // 10.1.2.3: the /16, not the /8
        Assert.True(obj.Maps["work"].AsSequence<uint>().TryPeek(out var queued));
        Assert.Equal(7u, queued);
        Assert.Equal(7u, obj.Maps["recent"].AsTyped<uint, uint>()[7u]);
        Assert.Equal(2ul, obj.Maps["per_cpu"].AsPerCpu<uint, ulong>()[7u].Aggregate(0ul, (sum, c) => sum + c));
    }
}
