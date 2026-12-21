using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The parsing programs, compiled by this compiler from the generated headers, against clang's build of the same parse: both run in the interpreter on the
/// same frames and must agree on the verdict and on every field written. The interpreter faults on a read outside the packet, so a pass also means that no
/// bounds check was missing.
/// </summary>
public class BackendPacketTests
{
    private static readonly string Oracle = Path.Combine(AppContext.BaseDirectory, "Oracles", "PacketParse.bpf.o");

    private static readonly Lazy<IrModule> Module = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".PacketParse", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        Assert.Empty(diagnostics);
        return module;
    });

    private static (BpfCode Root, Dictionary<string, BpfCode> Functions) Compiled(string program)
    {
        var diagnostics = new DiagnosticBag();
        var root = Module.Value.Functions.Single(f => f.Name == $"PacketParse.{program}");
        var functions = Programs.Closure(root, diagnostics);
        Assert.Empty(diagnostics);
        return (functions[root.Name], functions);
    }

    private static (long Action, string Record) Run(BpfCode code, Dictionary<string, BpfCode>? functions, byte[] frame, bool tc)
    {
        var environment = new XdpEnvironment { TrafficControl = tc };
        var map = environment.AddMap("parsed", keySize: 4, valueSize: 40, maxEntries: 1);
        var action = environment.Run(code, frame, functions);
        return (action, Convert.ToHexString(map.Bytes(0)));
    }

    public static TheoryData<string, string, byte[]> Cases()
    {
        var data = new TheoryData<string, string, byte[]>();
        foreach (var program in new[] { "Parse", "ParseTc", "ParseRaw", "ParseRawTc" })
            foreach (var (name, frame) in Frames.All())
                data.Add(program, name, frame);
        return data;
    }

    private static (string Clang, string Section) OracleFor(string program) => program.EndsWith("Tc", StringComparison.Ordinal) ? ("ParseTc", "tc") : ("Parse", "xdp");

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_compiled_parse_agrees_with_clang(string program, string name, byte[] frame)
    {
        var (clangName, section) = OracleFor(program);
        var expected = Run(Programs.FromObject(Oracle, section, clangName), null, frame, section == "tc");
        var (root, functions) = Compiled(program);
        var actual = Run(root, functions, frame, section == "tc");

        Assert.True(expected == actual, $"{program}, {name}: clang's program gives {expected}, the compiled one {actual}");
    }

    [Theory]
    [InlineData("Parse")]
    [InlineData("ParseTc")]
    [InlineData("ParseRaw")]
    [InlineData("ParseRawTc")]
    public void The_compiled_parse_agrees_with_clang_on_every_truncation_of_every_frame(string program)
    {
        var (clangName, section) = OracleFor(program);
        var clang = Programs.FromObject(Oracle, section, clangName);
        var (root, functions) = Compiled(program);
        foreach (var (name, frame) in Frames.All())
        {
            for (var length = 0; length <= frame.Length; length++)
            {
                var prefix = frame[..length];
                var expected = Run(clang, null, prefix, section == "tc");
                var actual = Run(root, functions, prefix, section == "tc");
                Assert.True(expected == actual, $"{program}, {name}, {length} of {frame.Length} bytes: clang {expected}, compiled {actual}");
            }
        }
    }

    [Theory]
    [InlineData("Parse")]
    [InlineData("ParseRaw")]
    public void The_compiled_parse_agrees_with_clang_on_random_frames(string program)
    {
        var (clangName, section) = OracleFor(program);
        var clang = Programs.FromObject(Oracle, section, clangName);
        var (root, functions) = Compiled(program);
        var random = new Random(0x7C9);
        var all = Frames.All().Select(f => f.Frame).ToArray();
        var reached = 0;
        for (var run = 0; run < 3000; run++)
        {
            // A real frame with a few bytes changed: lengths, types and header lengths that do not hold.
            var frame = all[random.Next(all.Length)].ToArray();
            for (var change = random.Next(1, 4); change > 0; change--)
                frame[random.Next(frame.Length)] = (byte)random.Next(256);
            var expected = Run(clang, null, frame, false);
            var actual = Run(root, functions, frame, false);
            Assert.True(expected == actual, $"frame {Convert.ToHexString(frame)}: clang {expected}, compiled {actual}");
            if (expected.Action == 1)
                reached++;
        }

        Assert.True(reached > 300, $"only {reached} frames were parsed to the end");
    }

    /// <summary>What <see cref="Fixtures.PacketRewrite"/> leaves in <c>after</c> for an IPv4 TCP frame: the MACs' first bytes swapped and the rest changed in wire order.</summary>
    internal static void AssertRewritten(ReadOnlySpan<byte> record, byte[] sent)
    {
        var r = System.Runtime.InteropServices.MemoryMarshal.Read<Fixtures.Rewritten>(record);
        Assert.Equal(1, r.Done);
        Assert.Equal((sent[6], sent[0]), (r.FirstDestByte, r.FirstSourceByte));
        Assert.Equal((byte)(sent[22] - 1), r.Ttl);
        Assert.Equal((ushort)0x1234, r.TotalLength);
        Assert.Equal(0xC0A80001u, r.Source);
        Assert.Equal(0x46, r.VersionIhl);                    // the version nibble is as it was
        Assert.Equal((ushort)8080, r.DestPort);
        Assert.Equal((byte)((sent[47] | 0x01) & ~0x10), r.Flags); // FIN set, ACK cleared, the other flags as they were
    }

    [Fact]
    public void Writing_into_the_packet_changes_the_bytes_and_only_those()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".PacketRewrite", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        Assert.Empty(diagnostics);

        var frame = Frames.All().First(f => f.Name == "IPv4 TCP").Frame;
        var environment = new XdpEnvironment();
        var map = environment.AddMap("after", keySize: 4, valueSize: 16, maxEntries: 1);
        Assert.Equal(2, environment.Run(Programs.FromCompiled(compiled.Functions.Single()), frame));

        AssertRewritten(map.Bytes(0), frame);
    }

    [Fact]
    public void A_parse_that_reads_the_wrong_offset_would_be_caught()
    {
        // The oracle is checked too: a different frame gives a different record, so the comparisons above can fail.
        var clang = Programs.FromObject(Oracle, "xdp", "Parse");
        var tcp = Run(clang, null, Frames.All().First(f => f.Name == "IPv4 TCP").Frame, false);
        var udp = Run(clang, null, Frames.All().First(f => f.Name == "IPv4 UDP").Frame, false);

        Assert.Equal(1, tcp.Action);
        Assert.NotEqual(tcp.Record, udp.Record);
    }
}
