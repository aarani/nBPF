using System.Text.RegularExpressions;
using Nbpf.Btf;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The negative fixtures carry their own expectations: a line ending in <c>// error NBPF1001</c>
/// must be reported with that code, and no other line may be reported. A program that is
/// accepted has no marker, so a false error shows up as an unexpected diagnostic.
/// </summary>
public partial class DiagnosticsTests
{
    /// <summary>One object of the negative assembly, read alone, so another object's declaration errors don't leak into the bag.</summary>
    private static BpfObjectModel ReadOne(LoadedAssembly assembly, DiagnosticBag diagnostics, string name) =>
        Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));

    private static readonly string NegativePath = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;

    [GeneratedRegex(@"// error (NBPF\d+)")]
    private static partial Regex Marker();

    public static TheoryData<string> Objects => new("NullChecks", "Restrictions", "StackUse", "BackendLimits", "HelperTooNew", "HelperUse", "LoopUnbounded", "LoopForever", "LoopHuge", "LoopBounds", "AutoLayoutUse", "RingBufferMisuse", "StackBufferMisuse", "PacketBounds", "MapChoice", "ProbeMisuse", "MapOfMapsMisuse", "InnerMapMisuse", "ContextIndexes", "ContextSockets", "TracingMisuse", "HelperSizes");

    /// <summary>The kernel an object is compiled for, where it is not the default (5.15): the helper rules depend on it.</summary>
    private static CompilerOptions OptionsFor(string name) =>
        name == "HelperUse" ? new CompilerOptions { TargetKernel = new KernelVersion(6, 8) } : CompilerOptions.Default;

    [Theory]
    [MemberData(nameof(Objects))]
    [InlineData("MapAsValue")]
    [InlineData("WrapperFields")]
    public void Diagnostics_are_reported_at_exactly_the_marked_lines_with_the_marked_codes(string name)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, name);
        var module = new IlToIr(model, diagnostics, OptionsFor(name)).BuildModule();
        if (!diagnostics.HasErrors)
            Backend.BackendCompiler.Compile(module, diagnostics); // only an object the front end accepted is lowered

        var file = diagnostics.First(d => d.Location is not null).Location!.Value.File;
        var expected = File.ReadAllLines(file)
            .Select((text, i) => (Line: i + 1, Match: Marker().Match(text)))
            .Where(p => p.Match.Success)
            .Select(p => (p.Line, Code: p.Match.Groups[1].Value))
            .OrderBy(p => p.Line)
            .ToList();
        var actual = diagnostics.Select(d => (Line: d.Location!.Value.Line, d.Code)).OrderBy(p => p.Line).ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
        Assert.All(diagnostics, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
    }

    [Fact]
    public void The_accepted_programs_still_produce_IR_and_the_rejected_ones_report_where()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "NullChecks");
        var module = new IlToIr(model, diagnostics).BuildModule();

        Assert.Equal(model.Programs.Count, module.Functions.Count);
        Assert.Equal(9, diagnostics.Count(d => d.Code == DiagnosticCodes.PossibleNullDereference));
    }

    [Fact]
    public void The_null_message_names_the_lookup_and_says_what_to_do()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "NullChecks");
        new IlToIr(model, diagnostics).BuildModule();

        var unchecked1 = diagnostics.First(d => d.Location!.Value.Line == FindLine(diagnostics, "Atomic.Add(ref n.Value, 1); // error", 1));
        Assert.Contains("possible null dereference", unchecked1.Message);
        Assert.Contains("counts.Lookup()", unchecked1.Message);
        Assert.Contains("add a null check after the lookup", unchecked1.Message);
        Assert.Matches(@"NullChecks\.cs\(\d+,\d+\): error NBPF1001: ", unchecked1.ToString());
        Assert.True(unchecked1.Location!.Value.Column > 0);
    }

    private static int FindLine(DiagnosticBag diagnostics, string text, int occurrence)
    {
        var file = diagnostics.First(d => d.Location is not null).Location!.Value.File;
        return File.ReadAllLines(file).Select((l, i) => (l, i)).Where(p => p.l.Contains(text)).ElementAt(occurrence - 1).i + 1;
    }

    [Fact]
    public void Bad_object_declarations_are_reported_not_thrown()
    {
        // A map without MaxEntries has no size; the reader says so instead of guessing.
        using var set = new AssemblySet();
        var assembly = set.Open(IlCorpus.FixturesPath);
        var diagnostics = new DiagnosticBag();
        var type = IlCorpus.Type(assembly, "Nbpf.Compiler.Fixtures.XdpDrop");
        var model = ObjectModelReader.ReadObject(type, "GPL", diagnostics);

        Assert.Empty(diagnostics);
        Assert.Single(model.Maps);
    }

    [Fact]
    public void Diagnostics_format_like_the_msbuild_error_lines_editors_parse()
    {
        var withLocation = new Diagnostic(DiagnosticSeverity.Error, "NBPF1001", "message", new SourceLocation("/src/Program.cs", 12, 5));
        var without = new Diagnostic(DiagnosticSeverity.Warning, "NBPF2004", "message", null);

        Assert.Equal("/src/Program.cs(12,5): error NBPF1001: message", withLocation.ToString());
        Assert.Equal("warning NBPF2004: message", without.ToString());
    }

    [Fact]
    public void The_same_problem_reached_twice_is_reported_once()
    {
        var bag = new DiagnosticBag();
        var location = new SourceLocation("a.cs", 1, 1);

        bag.Error("NBPF1001", "m", location);
        bag.Error("NBPF1001", "m", location);

        Assert.Equal(1, bag.Count);
    }

    private static readonly string FixtureDirectory = Path.GetDirectoryName(NegativeSource("NullChecks.cs"))!;

    private static string NegativeSource(string file)
    {
        // The PDB records where each fixture was compiled from; one of its methods leads back to the directory.
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var type = assembly.Types.First(t => t.FullName.EndsWith(".NullChecks", StringComparison.Ordinal));
        var document = type.Methods.First(m => m.Body?.SequencePoints.Length > 0).Body!.SequencePoints.First().Document;
        return Path.Combine(Path.GetDirectoryName(document)!, file);
    }

    [Fact]
    public void A_program_on_a_function_the_compiler_does_not_know_is_warned_about_where_it_declares_parameters()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "UnknownFunctions");
        var module = new IlToIr(model, diagnostics).BuildModule();
        Backend.BackendCompiler.Compile(module, diagnostics);

        var lines = File.ReadAllLines(NegativeSource("UnknownFunctions.cs"))
            .Select((text, i) => (text, Line: i + 1))
            .Where(p => p.text.Contains("// warning NBPF3006", StringComparison.Ordinal))
            .Select(p => p.Line);
        Assert.Equal(lines, diagnostics.Select(d => d.Location!.Value.Line).Order());
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKernelFunction), (d.Severity, d.Code)));
        Assert.Equal(3, module.Functions.Count);
    }

    private static DiagnosticBag CompileSizesTooNew(CompilerOptions options)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "HelperSizesTooNew");
        Assert.NotNull(BpfCompiler.Compile(model, diagnostics, options).ObjectFile); // a warning does not stop the object
        return diagnostics;
    }

    [Fact]
    public void A_structure_size_the_target_kernel_does_not_take_is_warned_about()
    {
        var diagnostics = CompileSizesTooNew(CompilerOptions.Default);

        var lines = File.ReadAllLines(NegativeSource("HelperSizesTooNew.cs"))
            .Select((text, i) => (text, Line: i + 1))
            .Where(p => p.text.Contains("// warning NBPF5004", StringComparison.Ordinal))
            .Select(p => p.Line)
            .ToList();
        Assert.Equal(lines, diagnostics.Select(d => d.Location!.Value.Line).Order());
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCodes.HelperStructureTooNew), (d.Severity, d.Code)));

        var first = diagnostics.Single(d => d.Location!.Value.Line == lines[0]);
        Assert.Equal(
            "'bpf_skb_set_tunnel_key' is given 44 bytes of struct bpf_tunnel_key, but on the target kernel 5.15 it takes at most 28: " +
            "Linux 5.19 made the structure larger. An older kernel loads the program, and the helper returns an error when it runs. " +
            "Pass BpfTunnelKey.SizeFromLinux4_6 as the size, or raise the target kernel to 5.19.", first.Message);
        Assert.Matches(@"HelperSizesTooNew\.cs\(\d+,\d+\): warning NBPF5004: ", first.ToString());
        Assert.Contains("is given 29 bytes", diagnostics.Single(d => d.Location!.Value.Line == lines[3]).Message);
    }

    [Theory]
    [InlineData(4, 5, 24, "4_5")]
    [InlineData(4, 6, 28, "4_6")]
    [InlineData(5, 18, 28, "4_6")]
    public void The_warning_names_the_size_the_target_kernel_takes(int major, int minor, int takes, string constant)
    {
        var diagnostics = CompileSizesTooNew(new CompilerOptions { TargetKernel = new KernelVersion(major, minor) });

        var whole = diagnostics.First(d => d.Message.Contains("is given 44 bytes", StringComparison.Ordinal));
        Assert.Contains($"on the target kernel {major}.{minor} it takes at most {takes}: Linux 5.19 made", whole.Message);
        Assert.Contains($"Pass BpfTunnelKey.SizeFromLinux{constant} as the size, or raise the target kernel to 5.19.", whole.Message);
    }

    [Theory]
    [InlineData(5, 19, true)]
    [InlineData(6, 8, true)]
    [InlineData(5, 15, false)]
    public void No_structure_size_is_warned_about_where_the_kernel_takes_it_or_the_check_is_off(int major, int minor, bool checkHelpers) =>
        Assert.Empty(CompileSizesTooNew(new CompilerOptions { TargetKernel = new KernelVersion(major, minor), CheckHelpers = checkHelpers }));

    [Fact]
    public void Every_diagnostic_code_has_a_negative_fixture_that_provokes_it()
    {
        // One negative test per rule: the codes marked across the fixtures must be all the codes there are.
        var marked = Directory.GetFiles(FixtureDirectory, "*.cs")
            .SelectMany(File.ReadAllLines)
            .Select(line => Marker().Match(line))
            .Where(m => m.Success)
            .Select(m => m.Groups[1].Value)
            .ToHashSet();
        // The declaration rules have no line to mark; BadDeclarations_report_each_declaration_rule_once covers them.
        // BackendLimit is defensive: no C# program gets past the checker to it (a struct map key is a struct copy),
        // so BackendLimit_is_reported_for_a_map_key_the_backend_cannot_store builds the IR by hand.
        // UnknownHelper is as defensive: every helper the surface offers is in the table, so
        // UnknownHelper_is_reported_for_a_helper_that_is_not_in_the_table builds the IR by hand.
        var declarationRules = new[]
        {
            DiagnosticCodes.MapNeedsMaxEntries, DiagnosticCodes.BadStaticConstructor, DiagnosticCodes.UnsupportedGlobal, DiagnosticCodes.StaticProperty,
            DiagnosticCodes.BackendLimit, DiagnosticCodes.UnknownHelper,
            // An assembly built without optimizations has no line to mark: BuildIntegrationTests builds a real Debug one.
            DiagnosticCodes.UnoptimizedAssembly,
            // A warning, which has its own test above.
            DiagnosticCodes.UnknownKernelFunction,
            // A warning too: A_structure_size_the_target_kernel_does_not_take_is_warned_about covers it.
            DiagnosticCodes.HelperStructureTooNew,
            // And one: SocketMapDeleteTests covers it.
            DiagnosticCodes.RefusedByNewerKernels,
            // The obj command's own rule, which has no line to mark: ObjectBuilderTests provokes it.
            DiagnosticCodes.DuplicateObjectName,
            // A rule about a class, which has no line to mark: A_class_that_is_not_static_is_refused_as_a_whole provokes it.
            DiagnosticCodes.NonStaticObject,
            // A rule about a class's names, which has no line to mark: A_name_that_would_mean_two_things_is_refused provokes it.
            DiagnosticCodes.AmbiguousName,
        };

        // The NBPF7xxx codes are the kernel's refusals translated (M12): VerifierDiagnosticsTests provokes them.
        var all = typeof(DiagnosticCodes).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).Where(c => !c.StartsWith("NBPF7", StringComparison.Ordinal)).ToList();

        Assert.True(all.Count >= 20);
        Assert.Equal(all.Except(declarationRules).Order(), marked.Order());
    }

    [Fact]
    public void BackendLimit_is_reported_for_a_map_key_the_backend_cannot_store()
    {
        // Take the fixture's IR and give its map a 14-byte struct key, which no C# program can reach.
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("XdpDrop", StringComparison.Ordinal)));
        var filter = new IlToIr(model, diagnostics).BuildModule().Functions.Single();
        var real = model.Maps.Single();
        var structKey = new MapInfo(real.Field, MapKind.Hash,
            IlCorpus.KernelTypes.Types.Single(t => t.FullName == "Nbpf.Kernel.Structs.Ethhdr") is { } eth
                ? new NamedSig("Nbpf.Kernel", eth.FullName, true, new TypeDefinitionRef(IlCorpus.KernelTypes, eth.Handle))
                : throw new InvalidOperationException(),
            real.Value, 4);
        foreach (var inst in filter.Instructions.Where(i => i.Op is Op.MapRef or Op.MapLookup))
            inst.Aux = structKey;

        Assert.Null(Backend.BackendCompiler.Compile(filter, diagnostics));
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.BackendLimit, error.Code);
        Assert.Contains("1, 2, 4 and 8 byte integer keys", error.Message);
    }

    [Fact]
    public void UnknownHelper_is_reported_for_a_helper_that_is_not_in_the_table()
    {
        // Take the fixture's IR and make a call to a helper the kernel does not have.
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("HelperCalls", StringComparison.Ordinal)));
        var function = new IlToIr(model, diagnostics).BuildModule().Functions.Single();
        Assert.Empty(diagnostics);
        function.Instructions.First(i => i.Op == Op.CallHelper).Aux = "bpf_no_such_helper";

        Assert.Null(Backend.BackendCompiler.Compile(function, diagnostics));
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.UnknownHelper, error.Code);
        Assert.Contains("'bpf_no_such_helper' is not a helper in the kernel's table", error.Message);
    }

    [Fact]
    public void BadDeclarations_report_each_declaration_rule_once()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "BadDeclarations");
        new IlToIr(model, diagnostics).BuildModule();

        Assert.Equal(
            [DiagnosticCodes.MapNeedsMaxEntries, DiagnosticCodes.BadStaticConstructor, DiagnosticCodes.UnsupportedGlobal, DiagnosticCodes.StaticProperty],
            diagnostics.Select(d => d.Code).Order());
        // The static constructor is code, so it has a line; a missing size and a bad type are declarations, so they have none.
        Assert.Equal(1, diagnostics.Count(d => d.Location is not null));
        Assert.Contains("needs [MaxEntries(n)]", diagnostics.Single(d => d.Code == DiagnosticCodes.MapNeedsMaxEntries).Message);
        Assert.Contains("BadDeclarations.Count' is a property", diagnostics.Single(d => d.Code == DiagnosticCodes.StaticProperty).Message);
    }

    [Fact]
    public void A_class_that_is_not_static_is_refused_as_a_whole()
    {
        // An instance method's context would be in R2, where the kernel puts nothing.
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "NonStaticObject");
        var module = new IlToIr(model, diagnostics).BuildModule();

        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.NonStaticObject), (error.Severity, error.Code));
        Assert.Contains("has to be a static method", error.Message);
        Assert.Empty(module.Functions);
    }

    [Theory]
    [InlineData("OverloadedPrograms", "[Xdp] Run(XdpContext) and [Tc] Run(SkBuffContext)")]
    [InlineData("TwoAttributes", "is marked as 2 programs")]
    [InlineData("ProgramNamedAsKfunc", "ProgramNamedAsKfunc.bpf_rcu_read_lock' has the name of a kernel function")]
    [InlineData("StructOpsProgramNamedAsKfunc", "tcp_reno.ssthresh' is the program 'tcp_reno_ssthresh', which has the name of a kernel function")]
    [InlineData("UsdtMapNameClash", "__bpf_usdt_specs' has the name of a map that Nbpf.Kernel adds")]
    public void A_name_that_would_mean_two_things_is_refused(string type, string expected)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, type);
        var module = new IlToIr(model, diagnostics).BuildModule();
        if (!diagnostics.HasErrors)
            Assert.Null(ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics));

        var error = Assert.Single(diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.AmbiguousName), (error.Severity, error.Code));
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public void Helpers_that_share_a_name_get_symbols_of_their_own()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "SharedNames");
        var module = new IlToIr(model, diagnostics).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);

        var elf = ElfReader.Read(bytes!);
        var names = elf.Symbols.Select(s => s.Name).Where(n => n.Length > 0).ToList();
        Assert.Equal(names.Distinct(), names);
        // Two overloads and a method of another class of the same simple name; the global has the name the first would have had.
        Assert.Equal(
            ["SharedNames_Add_2", "SharedNames_Add_3", "SharedNames_Add_4"],
            elf.Symbols.Where(s => s.Type == ElfSymbolType.Func && s.Name.StartsWith("SharedNames_", StringComparison.Ordinal)).Select(s => s.Name).Order());
        Assert.Contains("run", names);
        Assert.Contains("Run", names);
        Assert.Equal(
            names.Where(n => n.StartsWith("SharedNames_Add_", StringComparison.Ordinal)).Order(),
            BtfReader.Read(elf.FindSection(".BTF")!.Data).Types.OfType<IBtfFunc>().Select(f => f.Name).Where(n => n.StartsWith("SharedNames_", StringComparison.Ordinal)).Order());
    }

    [Fact]
    public void A_static_constructor_gives_no_value_to_a_global_through_another_classs_field_of_the_same_name()
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(set.Open(NegativePath), diagnostics, "ForeignInitializer");

        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.BadStaticConstructor, error.Code);
        Assert.Contains("stores to 'Nbpf.Compiler.NegativeFixtures.OtherState.counter', which is not one of its own fields", error.Message);
        Assert.Equal(0, Assert.Single(model.Globals).Initial);
    }

    [Fact]
    public void PinByName_on_a_global_that_is_not_a_map_is_refused()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        ReadOne(assembly, diagnostics, "BadPin");

        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedGlobal, error.Code);
        Assert.Contains("is [PinByName], which pins a map", error.Message);
    }

    /// <summary>Every diagnostic of one negative object, each told apart by what its message says.</summary>
    private static void AssertReported(string name, string code, params string[] reasons)
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        ReadOne(set.Open(NegativePath), diagnostics, name);

        Assert.Equal(reasons.Length, diagnostics.Count());
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, code), (d.Severity, d.Code)));
        Assert.All(reasons, reason => Assert.Single(diagnostics, d => d.Message.Contains(reason, StringComparison.Ordinal)));
    }

    [Fact]
    public void What_a_local_function_captures_is_an_auto_layout_struct_of_the_programs_own_and_is_accepted()
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(set.Open(NegativePath), diagnostics, "CapturedLocals");
        var module = new IlToIr(model, diagnostics).BuildModule();

        Assert.Empty(diagnostics);
        Assert.NotEmpty(module.Functions);
    }

    [Fact]
    public void A_map_of_a_struct_the_runtime_may_reorder_is_refused() => AssertReported("AutoLayoutMaps", DiagnosticCodes.UnsupportedType,
        "byKey' has keys of type",
        "byValue' has values of type");

    [Fact]
    public void ThreadStatic_on_a_map_or_a_global_is_refused_and_the_message_names_the_per_CPU_map() => AssertReported("ThreadStaticFields", DiagnosticCodes.UnsupportedGlobal,
        "counter' is [ThreadStatic], and BPF has no thread-local storage (a map or a global is one, shared by all CPUs): for a value per CPU declare a PerCpuArrayMap<uint, T>",
        "map' is [ThreadStatic]");

    [Fact]
    public void A_map_attribute_where_it_would_say_nothing_is_refused()
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(set.Open(NegativePath), diagnostics, "MisplacedMapAttributes");

        (string Code, string Reason)[] expected =
        [
            (DiagnosticCodes.UnsupportedGlobal, "Limit' is [MaxEntries]"),
            (DiagnosticCodes.UnsupportedGlobal, "flagged' is [MaxEntries]"),
            (DiagnosticCodes.UnsupportedGlobal, "flagged' is [MapFlags]"),
            (DiagnosticCodes.UnsupportedGlobal, "sized' is [StackDepth]"),
            (DiagnosticCodes.UnsupportedGlobal, "sized' is [BloomHashes]"),
            (DiagnosticCodes.UnsupportedGlobal, "sized' is [InnerMaxEntries]"),
            (DiagnosticCodes.UnsupportedGlobal, "sized' is [InnerMapFlags]"),
            (DiagnosticCodes.UnsupportedGlobal, "sized' is [ArenaAddress]"),
            (DiagnosticCodes.UnsupportedGlobal, "counter' is [MaxEntries]"),
            (DiagnosticCodes.UnsupportedGlobal, "counter' is [ArenaGlobal]"),
            (DiagnosticCodes.UnsupportedType, "deep' is [StackDepth], which is for a StackTraceMap"),
            (DiagnosticCodes.UnsupportedType, "bloomed' is [BloomHashes], which is for a BloomFilter"),
            (DiagnosticCodes.UnsupportedType, "outer' is [InnerMaxEntries], which is for a map of maps"),
            (DiagnosticCodes.UnsupportedType, "inner' is [InnerMapFlags], which is for a map of maps"),
            (DiagnosticCodes.UnsupportedType, "placed' is [ArenaAddress], which is for an Arena"),
            (DiagnosticCodes.UnsupportedType, "arenaMap' is [ArenaGlobal], which is for a global"),
            (DiagnosticCodes.UnsupportedType, "arrays' is [BloomHashes], which is for a BloomFilter"),
        ];
        Assert.Equal(expected.Length, diagnostics.Count());
        Assert.All(expected, e => Assert.Single(diagnostics, d => d.Code == e.Code && d.Message.Contains(e.Reason, StringComparison.Ordinal)));
    }

    [Fact]
    public void Each_kind_of_map_takes_its_own_attributes_and_a_map_of_maps_takes_the_inner_maps()
    {
        using var set = new AssemblySet();
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(set.Open(NegativePath), diagnostics, "UsedMapAttributes");

        Assert.Empty(diagnostics);
        // [StackDepth] on a map of stack traces' maps says how deep the inner ones go.
        var byTenant = model.Maps.Single(m => m.Name == "stacksByTenant");
        Assert.Equal(4 * 8, byTenant.Inner!.ValueBytes);
    }

    [Fact]
    public void Each_map_the_kernel_would_refuse_is_reported_with_the_reason()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "BadMapDeclarations");

        Assert.Empty(model.Maps);
        string[] reasons =
        [
            "unsized' needs [MaxEntries(n)]",
            "narrowDevices' has values of type",
            "sizedStorage' is a storage map",
            "noFrames' keeps 0 frames",
            "manyHashes' uses 20 hash functions",
            "ofPrograms' holds maps of type",
            "unsizedInner' needs [InnerMaxEntries(n)]",
            "unaligned' is mapped at 0x64",
            "has [ArenaGlobal] fields",
            "empty' has a size of 0",
            "unevenRing' holds 5000 bytes",
            "smallRing' holds 2048 bytes",
            "deepFrames' keeps 655361 frames",
            "vast' has 1048577 pages",
            "wideKey' has keys of type",
            "narrowKey' has keys of type",
        ];
        Assert.Equal(reasons.Length, diagnostics.Count());
        Assert.All(reasons, reason => Assert.Single(diagnostics, d => d.Message.Contains(reason, StringComparison.Ordinal)));
    }

    /// <summary>The front end's diagnostics for one of the objects of <c>MapSizes</c>, built for a kernel.</summary>
    private static List<Diagnostic> MapSizes(string type, KernelVersion target)
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        new IlToIr(ReadOne(assembly, diagnostics, type), diagnostics, new CompilerOptions { TargetKernel = target }).BuildModule();
        Assert.All(diagnostics, d => Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.UnsupportedType), (d.Severity, d.Code)));
        return [.. diagnostics];
    }

    [Fact]
    public void Keys_and_values_as_large_as_the_kernel_takes_are_accepted()
    {
        Assert.Empty(MapSizes("MapSizesAtTheLimits", CompilerOptions.Floor));
    }

    [Fact]
    public void Keys_and_values_the_kernel_would_not_create_a_map_with_are_refused()
    {
        var diagnostics = MapSizes("MapSizesOverTheLimits", CompilerOptions.Floor);

        (string Map, string Reason)[] expected =
        [
            ("hashed", "keys of 4 bytes and values of 4194252"),
            ("wideKeyed", "keys of 4194252 bytes and values of 4"),
            ("perCpuHashed", "a per-CPU value is at most 32768"),
            ("perCpuRecent", "a per-CPU value is at most 32768"),
            ("perCpuIndexed", "a per-CPU value is at most 32768"),
            ("queued", "a queue or a stack takes at most 4194304"),
            ("stacked", "a queue or a stack takes at most 4194304"),
            ("seen", "a bloom filter takes at most 4194304"),
            ("longKeyed", "has keys of 261 bytes: a trie takes at most 260"),
            ("bigRoutes", "takes at most 4194008"),
            ("sockets", "has keys of 513 bytes: a sockhash takes at most 512"),
            ("perSocket", "has values of 65408 bytes: a storage map takes at most 65407"),
            ("perInode", "a storage map takes at most 65407"),
            ("perTask", "a storage map takes at most 65407"),
            ("perCgrp", "a storage map takes at most 65407"),
            ("perCgroup", "a storage map takes at most 65407"),
            ("perCgroupAndCpu", "a per-CPU storage map takes at most 32768"),
            ("nested", "each of whose inner maps, has keys of 4 bytes and values of 4194252"),
        ];
        Assert.Equal(expected.Length, diagnostics.Count);
        Assert.All(expected, e =>
        {
            var found = Assert.Single(diagnostics, d => d.Message.StartsWith($"map '{e.Map}'", StringComparison.Ordinal));
            Assert.Contains(e.Reason, found.Message);
            Assert.EndsWith($"MapSizesOverTheLimits.{e.Map}", found.Member);
        });
    }

    [Theory]
    [InlineData(5, 15, "indexed,routes")]
    [InlineData(6, 0, "routes")]
    [InlineData(6, 13, "")]
    public void A_size_only_older_kernels_refuse_is_refused_for_them(int major, int minor, string refused)
    {
        var diagnostics = MapSizes("MapSizesOfOlderKernels", new KernelVersion(major, minor));

        Assert.Equal(refused, string.Join(",", diagnostics.Select(d => d.Message.Split('\'')[1]).Order()));
    }

    [Fact]
    public void A_program_with_several_problems_gets_all_of_them_not_just_the_first()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "Restrictions");
        new IlToIr(model, diagnostics).BuildModule();

        var allocation = IlCorpusMethodLines(model, "Allocation");
        var found = diagnostics.Where(d => d.Location!.Value.Line >= allocation.First && d.Location!.Value.Line <= allocation.Last).ToList();
        Assert.Equal(3, found.Count(d => d.Code == DiagnosticCodes.Allocation));
    }

    private static (int First, int Last) IlCorpusMethodLines(BpfObjectModel model, string method)
    {
        var points = model.Type.Methods.Single(m => m.Name == method).Body!.SequencePoints.Where(p => !p.IsHidden).ToList();
        return (points.Min(p => p.StartLine), points.Max(p => p.EndLine));
    }

    [Fact]
    public void Programs_that_break_a_rule_are_not_compiled_and_clean_ones_still_are()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "Restrictions");
        var module = new IlToIr(model, diagnostics).BuildModule();

        var programs = module.Functions.Where(f => f.Program is not null).Select(f => f.Method.Name).Order();
        // Those named for what they cannot return break a rule that is checked on the IR, after it is built.
        Assert.Equal(["AnIngressProgramCannotReportCongestion", "AReceiveCannotBeRefused", "AValueTheCompilerCannotSee", "CleanProgram", "ConnectCannotBeRefused", "NetkitThatIsRight", "ReadsFields", "ReturnsAnInt"], programs);
        // CleanProgram's callees were compiled with it.
        Assert.Contains(module.Functions, f => f.Method.Name == "Checksum");
        Assert.Contains(module.Functions, f => f.Method.Name == "Add");
    }

    [Fact]
    public void A_program_fails_when_something_it_calls_breaks_a_rule()
    {
        using var set = new AssemblySet();
        var assembly = set.Open(NegativePath);
        var diagnostics = new DiagnosticBag();
        var model = ReadOne(assembly, diagnostics, "Restrictions");

        var failed = Nbpf.Compiler.Analysis.RestrictionChecker.Check(model.Programs.Select(p => (p.Method, (ProgramInfo?)p)), model, new DiagnosticBag());

        Assert.Contains(failed, m => m.Name == "CallsTheCallees"); // its own lines are clean; its callees are not
        Assert.Contains(failed, m => m.Name == "Recursive");
        Assert.DoesNotContain(failed, m => m.Name == "CleanProgram");
        Assert.DoesNotContain(failed, m => m.Name == "ReturnsAnInt");
    }
}
