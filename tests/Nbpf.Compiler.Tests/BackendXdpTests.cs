using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The C# program, compiled by this compiler, against the same program compiled by clang: both run
/// in the interpreter on the same frames, and must agree on the verdict and on the drop counter. The
/// interpreter faults on what the verifier would reject, so a pass also means no stray access.
/// </summary>
public class BackendXdpTests
{
    private const ushort Blocked = 13132;

    private static readonly Lazy<(CompiledFunction Function, BpfCode Code)> Ours = new(() =>
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("XdpDrop", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        Assert.Empty(diagnostics);
        var function = Assert.Single(compiled.Functions);
        return (function, Programs.FromCompiled(function));
    });

    private static readonly BpfCode Clang = Programs.FromObject(
        Path.Combine(AppContext.BaseDirectory, "Oracles", "XdpDrop.bpf.o"), "xdp", "Filter");

    private static (long Action, ulong Drops) Run(BpfCode code, byte[] packet) =>
        new XdpEnvironment(Blocked).RunForDrops(code, packet);

    private const long Drop = 1, Pass = 2;

    public static TheoryData<string, byte[]> Frames => new()
    {
        { "UDP to the blocked port", PacketBuilder.Udp() },
        { "UDP to another port", PacketBuilder.Udp(destPort: 13133) },
        { "TCP to the blocked port", PacketBuilder.Udp(protocol: 6) },
        { "IPv6 EtherType", PacketBuilder.Udp(etherType: 0x86DD) },
        { "one 802.1Q tag", PacketBuilder.Udp(etherType: 0x8100) },
        { "IPv4 options (ihl = 6)", PacketBuilder.Udp(ihl: 6) },
        { "IPv4 options, the maximum (ihl = 15)", PacketBuilder.Udp(ihl: 15) },
        { "ihl below the minimum", PacketBuilder.Udp(ihl: 4) },
        { "a fragment", PacketBuilder.Udp(fragment: 0x00B9) },
        { "no payload", PacketBuilder.Udp(payload: 0) },
        { "a long payload", PacketBuilder.Udp(payload: 1400) },
        { "an empty frame", [] },
    };

    [Fact]
    public void The_oracle_does_what_the_fixture_says_so_the_interpreter_is_trustworthy()
    {
        Assert.Equal((Drop, 1ul), Run(Clang, PacketBuilder.Udp()));
        Assert.Equal((Pass, 0ul), Run(Clang, PacketBuilder.Udp(destPort: 80)));
        Assert.Equal((Pass, 0ul), Run(Clang, PacketBuilder.Udp(protocol: 6)));
        Assert.Equal((Pass, 0ul), Run(Clang, []));
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void The_compiled_program_agrees_with_clang(string name, byte[] frame)
    {
        var expected = Run(Clang, frame);
        var actual = Run(Ours.Value.Code, frame);

        Assert.True(expected == actual, $"{name}: clang's program gives {expected}, the compiled one {actual}\n{Disassembler.Format(Ours.Value.Function)}");
    }

    [Fact]
    public void The_compiled_program_agrees_with_clang_on_every_truncation_of_a_frame()
    {
        // Every length from nothing to the whole frame: each bounds check is crossed at its edge.
        foreach (var ihl in new[] { 5, 6, 15 })
        {
            var frame = PacketBuilder.Udp(ihl: ihl);
            for (var length = 0; length <= frame.Length; length++)
            {
                var prefix = frame[..length];
                var expected = Run(Clang, prefix);
                var actual = Run(Ours.Value.Code, prefix);
                Assert.True(expected == actual, $"ihl {ihl}, {length} of {frame.Length} bytes: clang {expected}, compiled {actual}");
            }
        }
    }

    [Fact]
    public void The_compiled_program_agrees_with_clang_on_random_frames()
    {
        var random = new Random(0xB9F);
        var blocked = 0;
        for (var run = 0; run < 4000; run++)
        {
            var frame = new byte[random.Next(0, 90)];
            random.NextBytes(frame);

            // Half the frames are made almost right, so the later checks are reached.
            if (random.Next(2) == 0 && frame.Length >= 14 + 20 + 8)
            {
                frame[12] = 0x08;
                frame[13] = 0x00;
                frame[14] = (byte)(0x40 | random.Next(5, 9));
                frame[14 + 9] = random.Next(4) == 0 ? (byte)6 : (byte)17;
                var udp = 14 + (frame[14] & 0xF) * 4;
                if (udp + 4 <= frame.Length)
                {
                    frame[udp + 2] = Blocked >> 8;
                    frame[udp + 3] = (byte)(random.Next(3) == 0 ? 0x4D : Blocked & 0xFF);
                }
            }

            var expected = Run(Clang, frame);
            var actual = Run(Ours.Value.Code, frame);
            Assert.True(expected == actual, $"frame {Convert.ToHexString(frame)}: clang {expected}, compiled {actual}");
            if (expected.Action == Drop)
                blocked++;
        }

        Assert.True(blocked > 100, $"only {blocked} frames were dropped: the generator is not reaching the drop path");
    }

    [Fact]
    public void The_compiled_program_has_no_register_spills_and_a_frame_the_estimate_predicted()
    {
        var (function, _) = Ours.Value;

        Assert.Equal(0, function.SpillBytes);
        Assert.Equal(8, function.FrameBytes); // the lookup's key: the three headers are read where they lie
        Assert.Equal(function.Source.FrameBytes, function.FrameBytes);
        Assert.Equal(["MapFd", "GlobalData"], function.Relocations.Select(r => r.Kind.ToString()).OrderByDescending(k => k));
    }
}
