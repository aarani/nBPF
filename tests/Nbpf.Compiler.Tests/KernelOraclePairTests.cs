using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The fixtures that have a clang twin beside the first three (<c>XdpDrop</c>, <c>PacketParse</c> and <c>PinnedMaps</c>, which have tests of their own), in the
/// running kernel against that twin: the same frames, one after another, must give the same action, leave the same bytes in the packet and the same entries
/// in the map. These are the pairs whose sizes <c>Goldens/sizes.tsv</c> records and whose times <see cref="KernelOracleTimingTests"/> reports, so each of
/// them is first shown to do what its fixture says.
/// </summary>
public class KernelOraclePairTests
{
    private const uint Drop = 1, Pass = 2, Ok = 0, Shot = 2;

    private static byte[] Clang(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", name + ".bpf.o"));

    private static byte[] Ours(string name) => ObjectWriterTests.WriteObject(name);

    /// <summary>One run: the action and the packet as the program left it.</summary>
    private static (uint Action, string Packet) Run(BpfObject obj, string program, byte[] frame)
    {
        var result = obj.Programs[program].TestRun(new BpfTestRunOptions { Data = frame, DataOutSize = frame.Length + 64 });
        return (result.ReturnValue, Convert.ToHexString(result.Data));
    }

    private static byte[] Random(Random random, int length)
    {
        var frame = new byte[length];
        random.NextBytes(frame);
        return frame;
    }

    // ------------------------------------------------------------ FlowCounts

    private static string Flows(BpfObject obj) =>
        string.Join(" ", obj.Maps["flows"].AsTyped<FlowKey, ulong>().Enumerate().Select(e => $"{e.Key.Source:x8}:{e.Key.Destination:x8}={e.Value}").Order(StringComparer.Ordinal));

    [KernelFact]
    public void FlowCounts_counts_and_forgets_flows_as_clang_s_does()
    {
        using var clang = BpfObject.Load(Clang("FlowCounts"));
        using var ours = BpfObject.Load(Ours("FlowCounts"));

        // More flows than the map holds, each seen a few times, then some forgotten and seen again.
        var random = new Random(0xF10);
        var frames = Enumerable.Range(0, 80).Select(_ => Random(random, 64)).ToArray();
        var steps = new List<(string Program, byte[] Frame)>();
        for (var round = 0; round < 3; round++)
            steps.AddRange(frames.Select(f => ("Count", f)));
        steps.AddRange(frames.Where((_, i) => i % 3 == 0).Select(f => ("Forget", f)));
        steps.AddRange(frames.Select(f => ("Count", f)));

        for (var i = 0; i < steps.Count; i++)
        {
            var (program, frame) = steps[i];
            var expected = (Run(clang, program, frame), Flows(clang));
            var actual = (Run(ours, program, frame), Flows(ours));
            Assert.True(expected == actual, $"step {i}, {program}: clang's program gives {expected}, the compiled one {actual}");
        }

        var counted = clang.Maps["flows"].AsTyped<FlowKey, ulong>().Enumerate().ToList();
        Assert.Equal(64, counted.Count); // the map is full, so the flows after the 64th were never counted
        Assert.Contains(counted, e => e.Value == 4);
        Assert.Contains(counted, e => e.Value == 1); // forgotten, and counted once more
    }

    // ------------------------------------------------------------ PacketRewrite

    [KernelFact]
    public void PacketRewrite_writes_the_bytes_clang_s_does()
    {
        using var clang = BpfObject.Load(Clang("PacketRewrite"));
        using var ours = BpfObject.Load(Ours("PacketRewrite"));

        (uint, string, string) Rewrite(BpfObject obj, byte[] frame)
        {
            var after = obj.Maps["after"].AsTyped<uint, Rewritten>();
            after[0u] = default;
            var (action, packet) = Run(obj, "Rewrite", frame);
            var record = after[0u];
            return (action, packet, Convert.ToHexString(MemoryMarshal.AsBytes(new ReadOnlySpan<Rewritten>(in record))));
        }

        var rewritten = 0;
        foreach (var (name, whole) in Frames.All())
        {
            for (var length = 14; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                var expected = Rewrite(clang, frame);
                var actual = Rewrite(ours, frame);
                Assert.True(expected == actual, $"{name}, {length} of {whole.Length} bytes: clang's program gives {expected}, the compiled one {actual}");
                if (length >= 54)
                    rewritten++;
            }
        }

        Assert.True(rewritten > 0);
        var tcp = Frames.All().First(f => f.Name == "IPv4 TCP").Frame;
        var (passed, _, written) = Rewrite(clang, tcp);
        Assert.Equal(Pass, passed);
        BackendPacketTests.AssertRewritten(Convert.FromHexString(written), tcp);
    }

    // ------------------------------------------------------------ LoopOverPacket

    [KernelFact]
    public void LoopOverPacket_sums_the_bytes_clang_s_does()
    {
        using var clang = BpfObject.Load(Clang("LoopOverPacket"));
        using var ours = BpfObject.Load(Ours("LoopOverPacket"));

        var random = new Random(0x100B);
        for (var length = 14; length <= 48; length++)
        {
            var frame = Random(random, length);
            var expected = (Run(clang, "Run", frame), clang.Maps["total"].AsTyped<uint, ulong>()[0u]);
            var actual = (Run(ours, "Run", frame), ours.Maps["total"].AsTyped<uint, ulong>()[0u]);
            Assert.True(expected == actual, $"{length} bytes: clang's program gives {expected}, the compiled one {actual}");

            // The twenty bytes after the Ethernet header, or as many as there are.
            Assert.Equal((Drop, (ulong)frame.Skip(14).Take(20).Sum(b => b)), (expected.Item1.Action, expected.Item2));
        }
    }

    // ------------------------------------------------------------ Subprograms

    private static uint Mix(uint a, uint b) => (a * 31) ^ (b + 7);

    [KernelFact]
    public void Subprograms_computes_what_clang_s_calls_do()
    {
        using var clang = BpfObject.Load(Clang("Subprograms"));
        using var ours = BpfObject.Load(Ours("Subprograms"));

        var random = new Random(0x5B);
        for (var run = 0; run < 200; run++)
        {
            var frame = Random(random, random.Next(14, 60));
            var expected = (Run(clang, "KeepsValuesAcrossCalls", frame), clang.Maps["result"].AsTyped<uint, ulong>()[0u]);
            var actual = (Run(ours, "KeepsValuesAcrossCalls", frame), ours.Maps["result"].AsTyped<uint, ulong>()[0u]);
            Assert.True(expected == actual, $"{Convert.ToHexString(frame)}: clang's program gives {expected}, the compiled one {actual}");

            if (frame.Length < 15)
            {
                Assert.Equal(Pass, expected.Item1.Action); // the struct is fifteen bytes
                continue;
            }

            uint z = frame[0], y = BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1));
            var x = BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(3));
            var (m1, m2) = (Mix(x, y), Mix(Mix(x, y), z));
            Assert.Equal((Drop, (((ulong)m1 << 32) | m2) ^ ((ulong)Mix(m2, x) * 7 + y + z)), (expected.Item1.Action, expected.Item2));
        }
    }

    // ------------------------------------------------------------ TcClassifier

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void TcClassifier_counts_and_drops_as_clang_s_does()
    {
        using var clang = BpfObject.Load(Clang("TcClassifier"));
        using var ours = BpfObject.Load(Ours("TcClassifier"));

        var shot = 0;
        foreach (var first in new byte[] { 0x00, 0xFF, 0x01, 0xFE, 0xFF, 0x7F, 0x80 })
        {
            var frame = new byte[64];
            frame[0] = first;
            var expected = (clang.Programs["Classify"].TestRun(frame), clang.Maps["seen"].AsTyped<uint, ulong>()[0u]);
            var actual = (ours.Programs["Classify"].TestRun(frame), ours.Maps["seen"].AsTyped<uint, ulong>()[0u]);
            Assert.True(expected == actual, $"first byte {first:x2}: clang's program gives {expected}, the compiled one {actual}");
            Assert.Equal(first == 0xFF ? Shot : Ok, expected.Item1);
            shot += expected.Item1 == Shot ? 1 : 0;
        }

        Assert.Equal((2, 7ul), (shot, clang.Maps["seen"].AsTyped<uint, ulong>()[0u]));
       
    }
}
