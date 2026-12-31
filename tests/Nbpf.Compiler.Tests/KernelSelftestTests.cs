using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The kernel's own selftests rewritten in C# (the fixtures in <c>Selftests/</c>, which name each one), loaded into the running kernel, so that its verifier
/// reads the shapes the compiler emits for them, and run where the kernel can run them (COMPILER.md, "What M14 settled"). The compiled-program tests run
/// on 5.15 and newer, the oldest kernel the compiler targets, which has everything these use.
/// </summary>
public class KernelSelftestTests
{
    private static readonly ProbeThread Probe = new();

    private const uint Ok = 0, Shot = 2, Unspec = uint.MaxValue;

    private static BpfObject Load(string name, params (string Name, long Value)[] constants) => BpfObject.Load(
        ObjectWriterTests.WriteObject(name), new BpfLoadOptions { Constants = constants.ToDictionary(c => c.Name, c => c.Value) });

    // ------------------------------------------------------------ loops

    [KernelFact(ProgType = BpfProgType.RawTracepoint)]
    public void Nested_loops_with_a_bound_that_depends_on_the_outer_counter_verify()
    {
        using var obj = Load("SelftestLoop1");
        using var attachment = obj.Programs["NestedLoops"].AttachRawTracepoint();
    }

    [KernelFact(ProgType = BpfProgType.SocketFilter)]
    public void A_loop_that_branches_on_the_context_each_time_verifies_and_sets_every_bit()
    {
        using var obj = Load("SelftestLoop4");

        Assert.Equal((1u << 20) - 1, obj.Programs["Combinations"].TestRun(new byte[64]));
    }

    // ------------------------------------------------------------ packet access and subprograms

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void Packet_access_through_checked_pointers_across_subprograms_verifies_and_runs()
    {
        using var obj = Load("SelftestPktAccess");
        var program = obj.Programs["TestPktAccess"];

        var tcp = Frames.Tcp();
        BinaryPrimitives.WriteUInt16BigEndian(tcp.AsSpan(18), 123); // the urgent pointer the program looks for

        Assert.Equal(Ok, program.TestRun(Frames.Frame(Frames.Ethernet(0x0800), Frames.Ipv4(6, tcp))));
        Assert.Equal(Ok, program.TestRun(Frames.Frame(Frames.Ethernet(0x86DD), Frames.Ipv6(6, tcp))));
        Assert.Equal(Unspec, program.TestRun(Frames.Frame(Frames.Ethernet(0x0800), Frames.Ipv4(6, Frames.Tcp())))); // no urgent pointer
        Assert.Equal(Shot, program.TestRun(Frames.Frame(Frames.Ethernet(0x0800), Frames.Ipv4(17, Frames.Udp(payload: 20))))); // not TCP
        Assert.Equal(Unspec, program.TestRun(Frames.Frame(Frames.Ethernet(0x0806), new byte[28]))); // not IP
    }

    // ------------------------------------------------------------ socket lookup and release

    private static byte[] Segment(IPAddress destination, int port)
    {
        var tcp = Frames.Tcp(destination: (ushort)port);
        // The selftest checks the packet for the whole of the tuple union, which a short IPv4 segment does not reach.
        var payload = tcp.Concat(new byte[16]).ToArray();
        var bytes = destination.GetAddressBytes();
        if (bytes.Length == 4)
        {
            var frame = Frames.Frame(Frames.Ethernet(0x0800), Frames.Ipv4(6, payload));
            bytes.CopyTo(frame, 14 + 16);
            return frame;
        }

        var six = Frames.Frame(Frames.Ethernet(0x86DD), Frames.Ipv6(6, payload));
        bytes.CopyTo(six, 14 + 24);
        return six;
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_socket_looked_up_from_the_packet_is_released_and_found_when_it_listens()
    {
        using var obj = Load("SelftestSkLookup");
        var program = obj.Programs["Success"];
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        var port = ((IPEndPoint)listener.LocalEndPoint!).Port;

        Assert.Equal(Ok, program.TestRun(Segment(IPAddress.Loopback, port)));
        listener.Close();
        Assert.Equal(Unspec, program.TestRun(Segment(IPAddress.Loopback, port)));
        Assert.Equal(0u, obj.Programs["Simple"].TestRun(new byte[64]));
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, Ipv6Loopback = true)]
    public void An_ipv6_socket_is_looked_up_by_the_packets_tuple_too()
    {
        using var obj = Load("SelftestSkLookup");
        using var listener = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 0));
        listener.Listen(1);
        var port = ((IPEndPoint)listener.LocalEndPoint!).Port;

        Assert.Equal(Ok, obj.Programs["Success"].TestRun(Segment(IPAddress.IPv6Loopback, port)));
    }

    // ------------------------------------------------------------ ring buffer reserve and submit

    [InlineArray(8)]
    private struct Words
    {
        private ulong _first;
    }

    [DllImport("libc", EntryPoint = "getpgid")]
    private static extern int GetProcessGroup(int process);

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void A_ring_buffer_record_reserved_is_filled_copied_discarded_or_submitted()
    {
        var bytes = ObjectWriterTests.WriteObject("SelftestRingbuf");
        using var obj = BpfObject.Load(bytes, new BpfLoadOptions
        {
            Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)Probe.CommLow, ["ExpectedHigh"] = (long)Probe.CommHigh },
        });
        using var attachment = obj.Programs["TestRingbuf"].AttachTracepoint();

        // The globals, each where the object's symbol says it is in .bss.
        var symbols = ElfReader.Read(bytes).Symbols;
        ulong Global(string name) => obj.Maps[".bss"].AsTyped<uint, Words>()[0u][(int)(symbols.Single(s => s.Name == name).Value / 8)];

        // One run at a time, sequence 0 (submitted) and sequence 1 (copied out, then discarded): a run takes the number, so a call the
        // kernel skipped is made again without leaving a gap.
        for (var i = 0; i < 2; i++)
        {
            ProbeRuns.Count(
                () => Probe.Run(() => GetProcessGroup(0)),
                ProbeCount.Exactly(obj.Programs["TestRingbuf"], "records reserved", () => Global("total"), 1));
        }

        var records = new List<SelftestSample>();
        using var ring = obj.Maps["ringbuf"].AsRingBuf<SelftestSample>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        ring.Consume((scoped ref readonly SelftestSample sample) =>
        {
            records.Add(sample);
            if (records.Count == 2)
                stop.Cancel();
        }, stop.Token);

        Assert.Equal([0, 1], records.Select(r => r.Sequence));
        Assert.All(records, r => Assert.Equal(Probe.Name, Encoding.ASCII.GetString(((ReadOnlySpan<byte>)r.Comm).TrimEnd((byte)0))));
        Assert.All(records, r => Assert.True(r.Pid > 0));

        Assert.Equal(2ul, Global("total"));
        Assert.Equal(1ul, Global("discarded"));
        Assert.Equal(0ul, Global("dropped"));
        Assert.Equal(65536ul, Global("ringSize"));
    }

    // ------------------------------------------------------------ tail calls

    [KernelFact]
    public void Many_tail_call_sites_for_the_same_slots_all_jump()
    {
        using var obj = Load("SelftestTailCall3");
        var table = obj.Maps["jmpTable"].AsTyped<uint, int>();
        var entry = obj.Programs["Entry"];
        var blank = new byte[64];

        Assert.Equal(3u, entry.TestRun(blank)); // every slot empty: all twelve calls fall through
        for (uint slot = 0; slot < 3; slot++)
        {
            table[slot] = obj.Programs[$"Classifier{slot}"].Handle.Fd;
            Assert.Equal(slot, entry.TestRun(blank));
            table.Delete(slot);
        }
    }

    [KernelFact]
    public void A_tail_call_made_in_a_subprogram_verifies_and_the_kernel_counts_the_chain()
    {
        using var obj = Load("SelftestTailCallInSubprogram");
        var table = obj.Maps["jmpTable"].AsTyped<uint, int>();
        var count = obj.Maps[".bss"].AsTyped<uint, ulong>();
        table[0u] = obj.Programs["Classifier0"].Handle.Fd;

        // A frame that starts with 0 goes to slot 0 again and again, until the kernel's limit of 33 calls stops it.
        Assert.Equal(1u, obj.Programs["Entry"].TestRun(new byte[64]));
        Assert.Equal(33ul, count[0u]);

        // One that starts with anything else goes to slot 1, which is empty.
        var other = new byte[64];
        other[0] = 1;
        Assert.Equal(1u, obj.Programs["Classifier0"].TestRun(other));
        Assert.Equal(34ul, count[0u]);
    }

    // ------------------------------------------------------------ stack spills and fills

    /// <summary>The program is there for what the compiler spills, so it has to: without this it would test nothing.</summary>
    [Fact]
    public void The_spill_and_fill_program_spills()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".SelftestSpillFill", StringComparison.Ordinal)));
        var program = Assert.Single(BackendCompiler.Compile(new IlToIr(model, diagnostics).BuildModule(), diagnostics).Functions);

        Assert.Empty(diagnostics);
        Assert.True(program.SpillBytes >= 16, $"the context and the bounded scalar should be on the stack:\n{Disassembler.Format(program)}");
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_bounded_scalar_and_the_context_keep_what_the_verifier_knows_across_spills()
    {
        using var obj = Load("SelftestSpillFill");
        var program = obj.Programs["BoundedScalarKeptAcrossCalls"];
        var long_ = Enumerable.Repeat((byte)5, 64).ToArray();
        var short_ = Enumerable.Repeat((byte)5, 14).ToArray();

        Assert.Equal(5u + 64, program.TestRun(long_)); // the offset, 0, 8, 32 or 40, is inside: the byte there, and the length
        var seen = Enumerable.Range(0, 64).Select(_ => program.TestRun(short_)).ToHashSet();
        Assert.Equal([14u, 19u], seen.Order()); // past the end it returns the length alone
    }

    // ------------------------------------------------------------ map value bounds

    [KernelFact(ProgType = BpfProgType.RawTracepoint)]
    public void Stacks_written_into_parts_of_a_map_value_stay_inside_it()
    {
        using var obj = Load("SelftestGetStack");
        using var attachment = obj.Programs["Collect"].AttachRawTracepoint();
        Thread.Sleep(50); // system calls of everything that runs go through it

        using var stacks = obj.Maps["stackdata"].AsPerCpu<uint, SelftestStacks>();
        Assert.True(stacks.TryGetValue(0, out var copies));
        Assert.Contains(copies, c => c.KernelStackSize > 0 && c.KernelStackSize % 8 == 0);
    }
}
