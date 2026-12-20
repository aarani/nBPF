using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The compiled XDP fixture loaded into the running kernel, so the verifier reads it, and run with
/// BPF_PROG_TEST_RUN against clang's object of the same program: the same frames must give the same
/// action and the same drop count. Skipped off Linux (see <see cref="KernelFactAttribute"/>).
/// </summary>
public class KernelXdpTests
{
    private const uint Drop = 1, Pass = 2;

    private static readonly byte[] Clang =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", "XdpDrop.bpf.o"));

    private static (uint Action, ulong Drops) Run(byte[] objectFile, string program, byte[] frame)
    {
        using var obj = BpfObject.Load(objectFile);
        var action = obj.Programs[program].TestRun(frame);
        return (action, obj.Maps["drops"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelFact]
    public void The_verifier_accepts_the_compiled_object()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.XdpDropObject.Value);
        Assert.Equal(Nbpf.Core.Native.BpfProgType.Xdp, obj.Programs["Filter"].Type);
    }

    [KernelFact]
    public void The_oracle_does_what_the_fixture_says_so_the_kernel_comparison_is_trustworthy()
    {
        Assert.Equal((Drop, 1ul), Run(Clang, "Filter", PacketBuilder.Udp()));
        Assert.Equal((Pass, 0ul), Run(Clang, "Filter", PacketBuilder.Udp(destPort: 80)));
    }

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
    };

    [KernelTheory]
    [MemberData(nameof(Frames))]
    public void The_compiled_program_agrees_with_clang_in_the_kernel(string name, byte[] frame)
    {
        var expected = Run(Clang, "Filter", frame);
        var actual = Run(ObjectWriterTests.XdpDropObject.Value, "Filter", frame);
        Assert.True(expected == actual, $"{name}: clang's program gives {expected}, the compiled one {actual}");
    }

    [KernelFact]
    public void The_compiled_program_agrees_with_clang_on_every_truncation_of_a_frame()
    {
        // The kernel refuses test-run input shorter than an Ethernet header, so 14 bytes is the floor.
        foreach (var ihl in new[] { 5, 6, 15 })
        {
            var frame = PacketBuilder.Udp(ihl: ihl);
            for (var length = 14; length <= frame.Length; length++)
            {
                var prefix = frame[..length];
                var expected = Run(Clang, "Filter", prefix);
                var actual = Run(ObjectWriterTests.XdpDropObject.Value, "Filter", prefix);
                Assert.True(expected == actual, $"ihl {ihl}, {length} of {frame.Length} bytes: clang {expected}, compiled {actual}");
            }
        }
    }
}
