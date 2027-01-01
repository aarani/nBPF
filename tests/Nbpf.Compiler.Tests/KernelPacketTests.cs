using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Iphdr = Nbpf.Kernel.Structs.Iphdr; // not the whole namespace: the kernel has a File and a Path, as System.IO does
using Ipv6hdr = Nbpf.Kernel.Structs.Ipv6hdr;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The generated headers and raw packet pointers in the running kernel, so the verifier reads them: the parsing programs against clang's object of the same
/// parse, run with BPF_PROG_TEST_RUN on the same frames; the writes into a packet; and the packet bounds analysis against the verifier itself, since what it
/// accepts has to load and what it refuses has to be refused.
/// </summary>
public class KernelPacketTests
{
    private static readonly byte[] Clang = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", "PacketParse.bpf.o"));

    private static readonly Lazy<byte[]> Ours = new(() => ObjectWriterTests.WriteObject("PacketParse"));

    /// <summary>The action, or "rejected" for a frame the kernel's test run will not take, and the record the program wrote.</summary>
    private static (string Action, ParsedPacket Record) Run(BpfObject obj, string program, byte[] frame)
    {
        var parsed = obj.Maps["parsed"].AsTyped<uint, ParsedPacket>();
        parsed[0u] = default;
        try
        {
            return (obj.Programs[program].TestRun(frame).ToString(), parsed[0u]);
        }
        catch (BpfException)
        {
            // Newer kernels refuse a traffic control test run whose IP frame is too short for its header; both builds are refused alike.
            return ("rejected", default);
        }
    }

    private static void Agree(BpfObject clang, BpfObject ours, string clangProgram, string program)
    {
        var seen = new HashSet<string>();
        foreach (var (name, whole) in Frames.All())
        {
            for (var length = 14; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                var expected = Run(clang, clangProgram, frame);
                var actual = Run(ours, program, frame);
                Assert.True(expected.Equals(actual), $"{program}, {name}, {length} of {whole.Length} bytes: clang gives {expected.Action} {Describe(expected.Record)}, the compiled program {actual.Action} {Describe(actual.Record)}");
                seen.Add(expected.Action);
            }
        }

        // The comparison is not vacuous: frames were parsed to the end, and others were not.
        Assert.True(seen.Count >= 2, string.Join(",", seen));
    }

    private static string Describe(ParsedPacket r) =>
        $"{{reached {r.Reached} proto {r.Proto:x} tags {r.Tags} {r.OuterTag}/{r.InnerTag} v{r.IpVersion} l4 {r.L4} ttl {r.Ttl} {r.Source:x}->{r.Dest:x} ports {r.SourcePort}->{r.DestPort} len {r.Length} seq {r.Seq:x} flags {r.TcpFlags:x} icmp {r.IcmpType}/{r.IcmpCode}}}";

    [KernelTheory]
    [InlineData("Parse")]
    [InlineData("ParseRaw")]
    public void The_compiled_XDP_parse_agrees_with_clang_in_the_kernel(string program)
    {
        using var clang = BpfObject.Load(Clang);
        using var ours = BpfObject.Load(Ours.Value);

        Agree(clang, ours, "Parse", program);
    }

    [KernelTheory(ProgType = BpfProgType.SchedCls)]
    [InlineData("ParseTc")]
    [InlineData("ParseRawTc")]
    public void The_compiled_TC_parse_agrees_with_clang_in_the_kernel(string program)
    {
        using var clang = BpfObject.Load(Clang);
        using var ours = BpfObject.Load(Ours.Value);

        Agree(clang, ours, "ParseTc", program);
    }

    [KernelFact]
    public void The_oracle_reads_an_IPv6_frame_behind_two_VLAN_tags_as_it_was_built()
    {
        using var clang = BpfObject.Load(Clang);

        var (action, record) = Run(clang, "Parse", Frames.All().First(f => f.Name == "two VLAN tags, IPv6 TCP").Frame);

        Assert.Equal("1", action);
        Assert.Equal((2, (ushort)100, (ushort)200, 6, 6), (record.Tags, record.OuterTag, record.InnerTag, record.IpVersion, record.L4));
        Assert.Equal((0x11223344u, 0x55667788u, (ushort)443, (ushort)51000), (record.Source, record.Dest, record.SourcePort, record.DestPort));
    }

    [KernelFact]
    public void Writing_into_the_packet_is_accepted_and_changes_what_is_there()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("PacketRewrite"));
        var frame = Frames.All().First(f => f.Name == "IPv4 TCP").Frame;

        Assert.Equal(2u, obj.Programs["Rewrite"].TestRun(frame));

        var record = obj.Maps["after"].AsTyped<uint, Rewritten>()[0u];
        BackendPacketTests.AssertRewritten(System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<Rewritten>(in record)), frame);
    }

    [KernelFact]
    public void A_header_kept_in_a_map_is_the_same_type_on_the_host()
    {
        // The loader sends the object's BTF, which describes the headers, so the kernel reads it too.
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("HeaderMaps"));
        var program = obj.Programs["Keep"];

        program.TestRun(Frames.All().First(f => f.Name == "IPv4 TCP").Frame);
        program.TestRun(Frames.All().First(f => f.Name == "IPv6 UDP").Frame);

        var ipv4 = obj.Maps["ipv4"].AsTyped<uint, Iphdr>()[0u];
        var ipv6 = obj.Maps["ipv6"].AsTyped<uint, Ipv6hdr>()[0u];
        Assert.Equal((0x0A000001u, 0xC0A80102u, (byte)IpProto.Tcp, (byte)5), (ipv4.Saddr, ipv4.Daddr, ipv4.Protocol, ipv4.Ihl));
        Assert.Equal((0x20010DB8u, 0x11223344u, (byte)IpProto.Udp, (byte)6), (ipv6.Saddr.In6U.U6Addr32[0].Value, ipv6.Saddr.In6U.U6Addr32[3].Value, ipv6.Nexthdr, ipv6.Version));
    }

    [KernelTheory]
    [InlineData("OverAnAssignedLocal")]
    [InlineData("IntoANewLocal")]
    [InlineData("IntoAStruct")]
    [InlineData("IntoAField")]
    [InlineData("IntoAMapValue")]
    public void A_failed_read_leaves_default_as_on_the_host(string program)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("FailedReads"));
        var frame = new byte[14];

        // The host runs the same C#, except where it takes a map.
        var method = typeof(FailedReads).GetMethod(program)!;
        var expected = program == "IntoAMapValue" ? XdpAction.Drop : method.CreateDelegate<Func<XdpContext, XdpAction>>()(new XdpContext(frame));

        Assert.Equal(XdpAction.Drop, expected);
        Assert.Equal((uint)expected, obj.Programs[program].TestRun(frame));
    }

    // ------------------------------------------------------------ the bounds analysis and the verifier

    /// <summary>Compiles some of the programs of the negative fixture <c>PacketBounds</c>, with or without the check.</summary>
    private static byte[] Bounds(bool check, params string[] programs)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(typeof(Nbpf.Compiler.NegativeFixtures.PacketBounds).Assembly.Location);
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith(".PacketBounds", StringComparison.Ordinal)));
        model.Programs.RemoveAll(p => !programs.Contains(p.Method.Name));
        Assert.Equal(programs.Length, model.Programs.Count);
        // Without the check a program is compiled as it was written, which is what the check judged and what the verifier is asked about here: the optimizer
        // mends some of them (a function inlined into its caller reads the caller's checked pointers, where its own were unchecked).
        var module = new IlToIr(model, diagnostics, new CompilerOptions { CheckPacketBounds = check, Optimize = check }).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    [KernelFact]
    public void The_verifier_accepts_every_program_the_analysis_accepts()
    {
        using var obj = BpfObject.Load(Bounds(check: true,
            "HasThenRefAt", "OneCheckForSeveral", "BothChecksInABool", "TryReadCovers", "VariableOffset", "RawPointers", "RawVariable", "WalkingPointer",
            "EitherWayOfChecking", "ThroughACall", "TakenAgain", "OffsetFromALongHash", "HelperGivenCheckedMemory", "MetadataHasThenRefAt", "MetadataRaw",
            "MetadataThroughACall", "RawReload", "CursorReload", "CursorThenPointerThenCursor", "ReloadAfterAHelperAndInALoop", "CursorAssignedAgain", "MetadataReload"));

        foreach (var program in obj.Programs.Values)
            program.TestRun(Frames.All().First(f => f.Name == "IPv4 TCP").Frame);
    }

    [KernelTheory]
    [InlineData("NoHas")]
    [InlineData("HasTooShort")]
    [InlineData("HasOnOnePathOnly")]
    [InlineData("CheckedBranchNotTaken")]
    [InlineData("OffsetComputedAgain")]
    [InlineData("RawNoCheck")]
    [InlineData("RawCheckTooShort")]
    [InlineData("RawWrite")]
    [InlineData("RawBeforeThePacket")]
    [InlineData("RawCheckOfAnotherPointer")]
    [InlineData("HelperGivenUncheckedMemory")]
    [InlineData("MapKeyFromUncheckedMemory")]
    [InlineData("PointerOfTheLastRound")]
    [InlineData("ReadsDataEnd")]
    [InlineData("MovesDataEnd")]
    [InlineData("UnboundedOffset")]
    [InlineData("StalePointer")]
    [InlineData("StaleAfterACall")]
    [InlineData("MetadataUnchecked")]
    [InlineData("MetadataCheckedAgainstDataEnd")]
    [InlineData("PacketCheckIsNotOfTheMetadata")]
    [InlineData("MetadataCheckIsNotOfThePacket")]
    [InlineData("EachBranchChecksItsOwn")]
    [InlineData("LoadedByTheCallee")]
    public void The_verifier_refuses_what_the_analysis_reports(string program)
    {
        // Compiled with the check off, so the error is not spurious: the kernel refuses it too.
        var bytes = Bounds(check: false, program);

        Assert.Throws<BpfVerifierException>(() => BpfObject.Load(bytes).Dispose());
    }
}
