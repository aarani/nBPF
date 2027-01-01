using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Compiler.Tests.Machine;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// A program of a fixture and its twin in the clang oracle of the same name, with a frame both are run on: what the timing in a kernel and the tests of the
/// pairs go through. A program has the same name in both objects; <c>ParseRaw</c>, which has no twin of its own, is not here.
/// </summary>
/// <param name="Object">The fixture's class, which is also the oracle's file name.</param>
/// <param name="Program">The program's name, in both.</param>
/// <param name="Type">The program type, which the running kernel has to test-run.</param>
/// <param name="FrameName">What the frame is, for the table.</param>
/// <param name="Frame">The frame both are given.</param>
internal sealed record OraclePair(string Object, string Program, BpfProgType Type, string FrameName, byte[] Frame)
{
    private static byte[] Named(string name) => Frames.All().First(f => f.Name == name).Frame;

    private static byte[] Filled(int length, byte with)
    {
        var frame = new byte[length];
        Array.Fill(frame, with);
        return frame;
    }

    /// <summary>Every pair, on a frame that takes the program through all of its work, and for the parsers on a second one that takes another way.</summary>
    internal static IReadOnlyList<OraclePair> All { get; } =
    [
        new("XdpDrop", "Filter", BpfProgType.Xdp, "UDP to the blocked port", PacketBuilder.Udp()),
        new("XdpDrop", "Filter", BpfProgType.Xdp, "UDP to another port", PacketBuilder.Udp(destPort: 13133)),
        new("PacketParse", "Parse", BpfProgType.Xdp, "IPv4 TCP", Named("IPv4 TCP")),
        new("PacketParse", "Parse", BpfProgType.Xdp, "two VLAN tags, IPv6 TCP", Named("two VLAN tags, IPv6 TCP")),
        new("PacketParse", "ParseTc", BpfProgType.SchedCls, "IPv4 TCP", Named("IPv4 TCP")),
        new("PacketParse", "ParseTc", BpfProgType.SchedCls, "two VLAN tags, IPv6 TCP", Named("two VLAN tags, IPv6 TCP")),
        new("PacketRewrite", "Rewrite", BpfProgType.Xdp, "IPv4 TCP", Named("IPv4 TCP")),
        new("FlowCounts", "Count", BpfProgType.Xdp, "a flow that is counted", Filled(64, 0x5A)),
        new("FlowCounts", "Forget", BpfProgType.Xdp, "a flow that is not there", Filled(64, 0x5A)),
        new("LoopOverPacket", "Run", BpfProgType.Xdp, "64 bytes", Filled(64, 0x03)),
        new("Subprograms", "KeepsValuesAcrossCalls", BpfProgType.Xdp, "64 bytes", Filled(64, 0x21)),
        new("TcClassifier", "Classify", BpfProgType.SchedCls, "64 bytes", Filled(64, 0x01)),
        new("PinnedMaps", "Count", BpfProgType.Xdp, "64 bytes", new byte[64]),
    ];

    internal byte[] ClangObject() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", Object + ".bpf.o"));

    /// <param name="optimize">False for the plain translation.</param>
    internal byte[] CompiledObject(bool optimize = true)
    {
        if (optimize)
            return ObjectWriterTests.WriteObject(Object);

        var diagnostics = new DiagnosticBag();
        var model = Xunit.Assert.Single(Frontend.ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + Object, StringComparison.Ordinal)));
        var module = new Frontend.IlToIr(model, diagnostics, new Helpers.CompilerOptions { Optimize = false }).BuildModule();
        return Nbpf.Compiler.Object.ObjectWriter.Write(Backend.BackendCompiler.Compile(module, diagnostics), model, diagnostics)!;
    }

    /// <summary>Loads one of the two objects; the pinned maps go under a directory of the load's own, which <paramref name="pins"/> names so that it can be removed.</summary>
    internal static BpfObject Load(byte[] bytes, out string? pins)
    {
        pins = null;
        var pinned = Nbpf.Btf.BtfMapDefReader.Read(Nbpf.Btf.BtfReader.Read(Nbpf.Elf.ElfReader.Read(bytes).FindSection(".BTF")!.Data)).Any(d => d.Pinning != 0);
        if (!pinned)
            return BpfObject.Load(bytes);

        pins = Path.Combine(BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}");
        return BpfObject.Load(bytes, new BpfLoadOptions { PinRootPath = pins });
    }
}
