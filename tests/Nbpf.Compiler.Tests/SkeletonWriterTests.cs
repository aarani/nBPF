using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nbpf.Btf;
using Nbpf.SourceGen;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The skeleton generator's two halves that need no compiler: what an object says about itself (<see cref="ObjectDescription"/>, read with the loader's own parsers) and the C# written from
/// it (<see cref="SkeletonWriter"/>). Objects are the ones the compiler writes for the fixtures, and clang's twin of one of them. The generated code is built and run by
/// <see cref="BuildIntegrationTests"/>.
/// </summary>
public class SkeletonWriterTests
{
    [Fact]
    public void The_globals_of_a_clang_object_are_read_at_their_symbols_offsets()
    {
        var clang = ObjectDescription.Read("SubprogCalls", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "subprog-calls.bpf.o")));

        var second = clang.Globals.Single(g => g.Name == "second");
        Assert.Equal((4, 4), (second.Offset, second.Size));
        Assert.Equal(new byte[] { 2, 0, 0, 0 }, second.Default);
    }

    [Fact]
    public void A_global_placed_outside_its_section_has_no_default_read_for_it()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "subprog-calls.bpf.o"));
        var elf = Nbpf.Elf.ElfReader.Read(bytes);
        var symbols = elf.Sections.Single(s => s.Type == Nbpf.Elf.ElfSectionType.SymTab);
        var index = elf.Symbols.Single(s => s.Name == "second").Index;
        // st_value, such that offset + size wraps an int.
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan((int)symbols.Offset + index * 24 + 8), int.MaxValue - 1);

        var second = ObjectDescription.Read("SubprogCalls", bytes).Globals.Single(g => g.Name == "second");

        Assert.Equal(new byte[4], second.Default);
    }

    private static ObjectDescription Describe(string fixture) => ObjectDescription.Read(fixture, ObjectWriterTests.WriteObject(fixture));

    private static string Write(string fixture, Func<StructShape, string?>? host = null) => SkeletonWriter.Write(Describe(fixture), "Host", "Programs", host);

    // ------------------------------------------------------------ what an object says

    [Fact]
    public void An_object_says_which_programs_maps_and_globals_it_has()
    {
        var events = Describe("Events");

        Assert.Equal(["Copies", "Reserves"], events.Programs.Select(p => p.Name).Order().ToArray());
        Assert.All(events.Programs, p => Assert.Equal("xdp", p.Section));

        var ring = Assert.Single(events.Maps);
        Assert.Equal(("events", ObjectDescription.MapRingBuf, 1u << 16), (ring.Name, ring.Type, ring.MaxEntries));

        var minFirst = Assert.Single(events.Globals, g => g.Name == "MinFirst");
        Assert.Equal((GlobalKind.ReadOnly, 1), (minFirst.Kind, minFirst.Size));
        var tag = Assert.Single(events.Globals, g => g.Name == "Tag");
        Assert.Equal(7, BitConverter.ToUInt16(tag.Default)); // what it was compiled as
        Assert.Equal(GlobalKind.Bss, Assert.Single(events.Globals, g => g.Name == "seen").Kind);
    }

    [Fact]
    public void Globals_in_sections_of_their_own_are_read_too()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "global-sections.bpf.o"));

        var globals = ObjectDescription.Read("GlobalSections", bytes).Globals;

        Assert.Equal(
            [("plain", GlobalKind.ReadOnly, ".rodata"), ("limit", GlobalKind.ReadOnly, ".rodata.custom"),
             ("step", GlobalKind.Data, ".data.custom"), ("total", GlobalKind.Bss, ".bss.per-run_totals")],
            globals.Select(g => (g.Name, g.Kind, g.Section)));
    }

    [Fact]
    public void A_clang_object_is_read_the_same_way()
    {
        var clang = ObjectDescription.Read("XdpDrop", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", "XdpDrop.bpf.o")));

        Assert.Equal("Filter", Assert.Single(clang.Programs).Name);
        var drops = Assert.Single(clang.Maps);
        Assert.Equal(("drops", ObjectDescription.MapArray, 4u, 8u), (drops.Name, drops.Type, drops.KeySize, drops.ValueSize));
    }

    [Fact]
    public void An_object_that_is_not_a_BPF_object_is_refused_not_misread()
    {
        Assert.ThrowsAny<Exception>(() => ObjectDescription.Read("Nothing", new byte[64]));
    }

    // ------------------------------------------------------------ what is written

    [Theory]
    [InlineData("NewTaskTracepoints", "Raw", "RawTracepointProgram")]
    [InlineData("NewTaskTracepoints", "Typed", "TracingProgram")]
    [InlineData("RefuseOpenByReturn", "Open", "TracingProgram")]
    [InlineData("RefuseOpenByHook", "Open", "LsmProgram")]
    [InlineData("RefuseBind", "Bind", "CgroupProgram")]
    [InlineData("TaskIterator", "Tasks", "IteratorProgram")]
    [InlineData("Syscalls", "Add", "SyscallProgram")]
    [InlineData("ClockSamples", "Sample", "PerfEventProgram")]
    public void A_tracing_program_gets_the_wrapper_of_its_kind(string fixture, string program, string wrapper) =>
        Assert.Contains($"public global::Nbpf.Core.{wrapper} {program} {{ get; }}", Write(fixture));

    [Fact]
    public void A_struct_ops_implementation_is_a_member_the_host_registers()
    {
        Assert.Equal(["Nbpf"], Describe("CongestionControl").StructOps);
        Assert.Contains("public global::Nbpf.Core.BpfStructOps Nbpf => Loaded.StructOps[\"Nbpf\"];", Write("CongestionControl"));
    }

    [Fact]
    public void A_USDT_object_has_its_programs_and_not_the_loaders_map()
    {
        var text = Write("UsdtProbes");

        Assert.Contains("public global::Nbpf.Core.UsdtProgram ReadArgs { get; }", text);
        Assert.Contains("Read { get; }", text);
        Assert.DoesNotContain("__bpf_usdt", text);
        Assert.DoesNotContain("BpfUsdt", text);
    }

    [Fact]
    public void The_class_has_the_program_the_map_and_the_global_as_typed_members()
    {
        var text = Write("XdpDrop");

        Assert.Contains("namespace Host", text);
        Assert.Contains("public sealed class XdpDropSkeleton : global::System.IDisposable", text);
        // The program is the kind its section says it is, with only that kind's ways of attaching.
        Assert.Contains("public global::Nbpf.Core.XdpProgram Filter { get; }", text);
        Assert.Contains("Filter = new global::Nbpf.Core.XdpProgram(loaded.Programs[\"Filter\"]);", text);
        Assert.Contains("public global::Nbpf.Core.Maps.BpfMap<uint, ulong> Drops { get; }", text);
        Assert.Contains("Drops = loaded.Maps[\"drops\"].AsTyped<uint, ulong>();", text);
        Assert.Contains("public ushort? BlockedPort { get; init; }", text);
        Assert.Contains("public const ushort BlockedPort = 13132;", text);
        Assert.Contains("constants[\"BlockedPort\"] = blockedPortValue;", text);
        // The object comes back from the resource the build embedded it as: the program's project, then the object's name.
        Assert.Contains("GetManifestResourceStream(\"Nbpf/Programs/XdpDrop.bpf.o\")", text);
    }

    [Theory]
    [InlineData("xdp", "XdpProgram")]
    [InlineData("xdp/frags", "XdpProgram")]
    [InlineData("tc", "TcProgram")]
    [InlineData("tc/ingress", "TcProgram")]
    [InlineData("tcx/egress", "TcProgram")]
    [InlineData("classifier", "TcProgram")]
    [InlineData("tracepoint/syscalls/sys_enter_execve", "TracepointProgram")]
    [InlineData("tp/sched/sched_process_exec", "TracepointProgram")]
    [InlineData("kprobe/do_sys_openat2", "KprobeProgram")]
    [InlineData("kretprobe/do_sys_openat2", "KprobeProgram")]
    [InlineData("uprobe/usr/lib/libc.so.6:malloc", "UprobeProgram")]
    [InlineData("uretprobe", "UprobeProgram")]
    [InlineData("xdp.frags", "XdpProgram")]
    [InlineData("kprobe.multi/vfs_*", "KprobeMultiProgram")]
    [InlineData("kretprobe.multi", "KprobeMultiProgram")]
    [InlineData("uprobe.multi/usr/lib/libc.so.6:pthread_*", "UprobeMultiProgram")]
    [InlineData("uretprobe.multi", "UprobeMultiProgram")]
    [InlineData("usdt/usr/lib/libc.so.6:libc:setjmp", "UsdtProgram")]
    [InlineData("usdt", "UsdtProgram")]
    [InlineData("fentry/do_unlinkat", "TracingProgram")]
    [InlineData("fexit/do_unlinkat", "TracingProgram")]
    [InlineData("fentry.s/do_sys_openat2", "TracingProgram")]
    [InlineData("fexit.s/do_sys_openat2", "TracingProgram")]
    [InlineData("freplace/packet_verdict", "FreplaceProgram")]
    [InlineData("cgroup_skb/egress", "CgroupProgram")]
    [InlineData("cgroup/connect4", "CgroupProgram")]
    [InlineData("sockops", "CgroupProgram")]
    [InlineData("socket", "SocketFilterProgram")]
    [InlineData("sk_reuseport/migrate", "SkReuseportProgram")]
    [InlineData("sk_msg", "SockMapProgram")]
    [InlineData("sk_skb/verdict", "SockMapProgram")]
    [InlineData("flow_dissector", "FlowDissectorProgram")]
    [InlineData("sk_lookup", "SkLookupProgram")]
    [InlineData("netfilter", "NetfilterProgram")]
    [InlineData("lwt_seg6local", "LwtProgram")]
    [InlineData("lirc_mode2", "LircProgram")]
    [InlineData("kprobe.session/do_unlinkat", "KprobeMultiProgram")]
    [InlineData("uprobe.session", "UprobeMultiProgram")]
    [InlineData("action", null)]       // no wrapper for it: a plain BpfProgram
    [InlineData("xdpfoo", null)]       // a look-alike is not XDP
    [InlineData("tcp_something", null)]
    public void A_programs_kind_comes_from_its_section(string section, string? wrapper)
    {
        Assert.Equal(wrapper, ProgramKinds.WrapperFor(section));
    }

    [Fact]
    public void A_program_with_no_typed_kind_stays_a_plain_program()
    {
        var events = Describe("Events");
        var text = SkeletonWriter.Write(events.WithPrograms(events.Programs.Append(new ProgramDescription("Sock", "action")).ToList()), "Host", "Programs");

        Assert.Contains("public global::Nbpf.Core.BpfProgram Sock => Loaded.Programs[\"Sock\"];", text);
    }

    [Fact]
    public void A_struct_ops_program_that_may_not_be_loaded_says_why_it_is_not_there()
    {
        // What a C object may have and the compiler does not write: a struct_ops program no variable names, which the loader does not load.
        var events = Describe("Events");
        var text = SkeletonWriter.Write(events.WithPrograms([new ProgramDescription("unnamed", "struct_ops/unnamed")]), "Host", "Programs");

        Assert.Contains("public global::Nbpf.Core.BpfProgram Unnamed => Loaded.Programs.TryGetValue(\"unnamed\", out var program) ? program : throw", text);
        Assert.Contains("no struct_ops variable of the object names it", text);
        AssertCompiles(text);
    }

    [Fact]
    public void A_ring_buffer_is_the_map_itself_because_the_object_does_not_say_what_it_carries()
    {
        var text = Write("Events");

        Assert.Contains("public global::Nbpf.Core.ObjectFile.BpfObjectMap Events { get; }", text);
        Assert.Contains("public byte? MinFirst { get; init; }", text);
        Assert.Contains("public ushort? Tag { get; init; }", text);

        // A writable global is a property over the loaded object's own view of it.
        Assert.Contains("private readonly global::Nbpf.Core.Maps.BpfGlobal<ulong> _globalSeen;", text);
        Assert.Contains("public ulong Seen", text);
        Assert.Contains("get => _globalSeen.Value;", text);
        Assert.Contains("set => _globalSeen.Value = value;", text);
        Assert.Contains("_globalSeen = loaded.Global<ulong>(\"seen\");", text);
    }

    [Fact]
    public void A_global_that_is_not_an_integer_is_said_so_and_not_dropped_silently()
    {
        // The compiler's objects have none, so the writer is given one: a 16-byte read-only global.
        var events = Describe("Events");
        var wide = new GlobalDescription("wide", GlobalKind.Data, ".data", 0, 16, events.Globals[0].Type, new byte[16]);
        var text = SkeletonWriter.Write(events.WithGlobals(events.Globals.Append(wide).ToList()), "Host", "Programs");

        Assert.Contains("wide (.data, 16 bytes, not an integer)", text);
        Assert.DoesNotContain("public byte Wide", text);
    }

    [Fact]
    public void A_ring_buffer_of_one_kind_of_event_is_a_consumer_of_that_event_and_is_disposed_with_the_class()
    {
        var text = Write("TypedEvents");

        Assert.Contains("public struct PacketEvent", text);
        Assert.Contains("public global::Nbpf.Core.BpfRingBuf<PacketEvent> Events { get; }", text);
        Assert.Contains("Events = loaded.Maps[\"events\"].AsRingBuf<PacketEvent>();", text);
        // A consumer holds the buffer's pages mapped, so it goes before the object does.
        Assert.Matches(@"public void Dispose\(\)\s*\{\s*Events\.Dispose\(\);\s*Loaded\.Dispose\(\);", text);
    }

    [Fact]
    public void Each_kind_of_map_is_a_member_of_its_own_type()
    {
        var redirect = Write("RedirectMaps");
        foreach (var member in new[]
        {
            "global::Nbpf.Core.ObjectFile.BpfObjectMap Events", // a perf event array carries events or holds counters: the object does not say which
            "global::Nbpf.Core.Maps.BpfDevMap Ports", "global::Nbpf.Core.Maps.BpfDevMap Routes", "global::Nbpf.Core.Maps.BpfCpuMap Cpus",
            "global::Nbpf.Core.Maps.BpfXskMap Sockets", "global::Nbpf.Core.Maps.BpfSockMap<uint> Socks", "global::Nbpf.Core.Maps.BpfSockMap<ulong> NamedSocks",
            "global::Nbpf.Core.Maps.BpfCgroupArray Cgroups", "global::Nbpf.Core.Maps.BpfMapOfMaps<uint> Arrays", "global::Nbpf.Core.Maps.BpfMapOfMaps<uint> Tenants",
            "global::Nbpf.Core.Maps.BpfStorageMap<ulong> SeenSockets", "global::Nbpf.Core.BpfRingBuf<MapSample> Ring",
        })
            Assert.Contains($"public {member} {{ get; }}", redirect);

        // The entries' structs are the loader's business: none is written into the class for them.
        Assert.DoesNotContain("BpfDevmapVal", redirect);
        Assert.Contains("which is not attached: it goes in a device map's entry", redirect);
        Assert.Contains("which is not attached: it goes in a CPU map's entry", redirect);

        var tracing = Write("TracingMaps");
        Assert.Contains("public global::Nbpf.Core.Maps.BpfStackTraceMap Stacks { get; }", tracing);
        Assert.Contains("public global::Nbpf.Core.Maps.BpfStorageMap<ulong> PerTask { get; }", tracing);
        Assert.Contains("PerSocket = loaded.Maps[\"perSocket\"].AsStorage<ulong>();", tracing);

        Assert.Contains("public global::Nbpf.Core.Maps.BpfBloomFilter<ulong> Seen { get; }", Write("BloomMaps"));
    }

    [Theory]
    [InlineData("RedirectMaps")]
    [InlineData("TracingMaps")]
    [InlineData("BloomMaps")]
    [InlineData("ArenaMaps")]
    [InlineData("FlowCounts")]
    public void What_is_written_for_an_object_compiles(string fixture) => AssertCompiles(Write(fixture));

    [Fact]
    public void The_class_says_to_code_that_knows_only_the_interface_its_name_and_what_can_be_set()
    {
        // Code that is generic over the generated class, as Nbpf.Extensions.Hosting is: the static members of IBpfSkeleton, reached through the interface.
        const string Caller = """
            public static class Caller
            {
                public static string Describe() => Of<Host.XdpDropSkeleton>();

                private static string Of<T>() where T : class, Nbpf.Core.ObjectFile.IBpfSkeleton<T> =>
                    T.ObjectName + ": " + string.Join(", ", T.Constants);
            }
            """;
        var compilation = Compile(Write("XdpDrop"), Caller);
        using var assembly = new MemoryStream();
        Assert.True(compilation.Emit(assembly).Success);

        var describe = System.Reflection.Assembly.Load(assembly.ToArray()).GetType("Caller")!.GetMethod("Describe")!;

        Assert.Equal("XdpDrop: BpfConstant { Name = BlockedPort, Member = BlockedPort, Type = UInt16 }", describe.Invoke(null, null));
    }

    private static CSharpCompilation Compile(params string[] sources)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Nbpf.Core.BpfProgram).Assembly.Location)
            .Distinct()
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "Skeleton", sources.Select(s => CSharpSyntaxTree.ParseText(s)), references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error));
        return compilation;
    }

    private static void AssertCompiles(string text) => Compile(text);

    [Fact]
    public void An_arena_and_its_globals_are_members_and_a_user_ring_buffer_is_disposed_with_the_class()
    {
        var arena = Write("ArenaMaps");
        Assert.Contains("public global::Nbpf.Core.Maps.BpfArena Memory { get; }", arena);
        Assert.Contains("The program's global <c>counter</c> (.addr_space.1, in the arena)", arena);
        Assert.Contains("_globalCounter = loaded.Global<ulong>(\"counter\");", arena);

        var bytes = MapKindObjectTests.Newer("UserRingMaps", new Helpers.CompilerOptions { TargetKernel = new Helpers.KernelVersion(6, 1) });
        var ring = SkeletonWriter.Write(ObjectDescription.Read("UserRingMaps", bytes), "Host", "Programs");
        Assert.Contains("public global::Nbpf.Core.BpfUserRingBuf Orders { get; }", ring);
        Assert.Matches(@"public void Dispose\(\)\s*\{\s*Orders\.Dispose\(\);\s*Loaded\.Dispose\(\);", ring);
    }

    [Fact]
    public void A_struct_key_is_written_into_the_class_with_its_members_at_the_objects_offsets()
    {
        var text = Write("FlowCounts");

        Assert.Contains("LayoutKind.Explicit, Size = 8", text);
        Assert.Contains("public struct FlowKey", text);
        Assert.Contains("[global::System.Runtime.InteropServices.FieldOffset(0)] public uint Source;", text);
        Assert.Contains("[global::System.Runtime.InteropServices.FieldOffset(4)] public uint Destination;", text);
        Assert.Contains("public global::Nbpf.Core.Maps.BpfMap<FlowKey, ulong> Flows { get; }", text);
    }

    [Fact]
    public void A_struct_the_host_already_has_is_used_and_not_written_again()
    {
        StructShape? asked = null;
        var text = Write("FlowCounts", shape =>
        {
            asked = shape;
            return shape.Name == "FlowKey" ? "global::Shared.FlowKey" : null;
        });

        Assert.DoesNotContain("public struct FlowKey", text);
        Assert.Contains("public global::Nbpf.Core.Maps.BpfMap<global::Shared.FlowKey, ulong> Flows { get; }", text);
        Assert.Equal(("FlowKey", 8), (asked!.Name, asked.Size));
        Assert.Equal(["Source", "Destination"], asked.Members.ToArray());
    }

    [Theory]
    [InlineData("My.App", "My.App")]
    [InlineData("my-app", "my_app")]
    [InlineData("My App", "My_App")]
    [InlineData("3d.engine", "_3d.engine")]
    [InlineData("class.event", "@class.@event")]
    [InlineData("a..b", "a.b")]
    [InlineData(".", "Nbpf.Skeletons")]
    public void A_name_that_is_not_a_namespace_is_made_one(string name, string expected)
    {
        var text = SkeletonWriter.Write(Describe("XdpDrop"), name, "Programs");

        Assert.Contains($"namespace {expected}{Environment.NewLine}", text);
        Assert.DoesNotContain(CSharpSyntaxTree.ParseText(text).GetDiagnostics(), d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    }

    private sealed record Struct(string Name, int SizeBytes, IReadOnlyList<BtfMember> Members) : IBtfStruct
    {
        public int Id => 0;
        public BtfKind Kind => BtfKind.Struct;
    }

    [Fact]
    public void A_struct_named_as_something_the_class_declares_is_given_another_name()
    {
        static Struct Of(string name, params (string Name, IBtfType Type)[] members) =>
            new(name, 8, members.Select((m, i) => new BtfMember(m.Name, m.Type, (uint)i * 32, 0)).ToList());
        static MapDescription Map(string name, IBtfType value) => new(name, ObjectDescription.MapQueue, 0, 8, 1, null, value);

        var stats = Of("Stats"); // a map's name
        var options = Of("Options");
        var own = Of("XdpDropSkeleton", ("options", options));
        var field = Of("value", ("value", stats));      // a field's own name
        var taken = Of("StatsStruct");                  // the object's, so not Stats's to take
        MapDescription[] maps = [Map("Stats", stats), Map("read_object", own), Map("values", field), Map("others", taken)];

        foreach (var order in new[] { maps, maps.Reverse().ToArray() })
        {
            var text = SkeletonWriter.Write(Describe("XdpDrop").WithMaps(order), "Host", "Programs");

            Assert.Contains("BpfSequenceMap<StatsStruct2> Stats { get; }", text);
            Assert.Contains("BpfSequenceMap<XdpDropSkeletonStruct> ReadObjectMap { get; }", text);
            Assert.Contains("BpfSequenceMap<valueStruct> Values { get; }", text);
            Assert.Contains("BpfSequenceMap<StatsStruct> Others { get; }", text);
            Assert.Contains("public OptionsStruct options;", text);
            Assert.Contains("public StatsStruct2 value;", text);
            AssertCompiles(text);
        }
    }

    [Fact]
    public void Names_are_made_valid_and_do_not_collide()
    {
        Assert.Equal("XdpBadUdp", Names.Pascal("xdp_bad_udp"));
        Assert.Equal("Drops", Names.Pascal("drops"));
        Assert.Equal("MyMap", Names.Pascal("MyMap"));

        var taken = new HashSet<string> { "XSkeleton" };
        Assert.Equal("LoadMap", Names.Unique("Load", "Map", taken));       // a member the class has itself
        Assert.Equal("Drops", Names.Unique("Drops", "Map", taken));
        Assert.Equal("Drops2", Names.Unique("Drops", "Program", taken));   // an earlier one of the same name
        Assert.Equal("@class", Names.Member("class"));
        Assert.Equal("_1st", Names.Member("1st"));
    }
}
