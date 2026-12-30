using System.Buffers.Binary;
using Nbpf.Btf;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Object;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core.Insns;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The object file the compiler writes, read back by this repository's own readers and run through the
/// loader's own map planner and linker. The same stages read the clang oracle, so each claim is also made
/// of clang's output: the objects have the same shape.
/// </summary>
public class ObjectWriterTests
{
    internal static readonly Lazy<byte[]> XdpDropObject = new(() => WriteObject("XdpDrop"));

    internal static byte[] WriteObject(string name)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);
        var bytes = ObjectWriter.Write(compiled, model, diagnostics);
        // Nothing is reported, but for the warnings three fixtures are there to get: HelperStructures and TunnelKeys try the whole tunnel key, which the
        // default target does not take, and RedirectMaps deletes from a socket map in a tc program, which the host has it do only on the kernels that let it.
        Assert.DoesNotContain(diagnostics, d => (name, d.Code) is not (("HelperStructures" or "TunnelKeys", DiagnosticCodes.HelperStructureTooNew) or ("RedirectMaps", DiagnosticCodes.RefusedByNewerKernels)));
        return bytes!;
    }

    private static readonly byte[] Clang = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Oracles", "XdpDrop.bpf.o"));

    private static IBtfTypeGraph Btf(IElfObject elf) => BtfReader.Read(elf.FindSection(".BTF")!.Data);

    // ------------------------------------------------------------ the ELF

    [Fact]
    public void The_file_is_a_little_endian_64_bit_BPF_relocatable_object()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);

        Assert.Equal(ElfClass.Elf64, elf.Class);
        Assert.Equal(ElfEndianness.Little, elf.Endianness);
        Assert.Equal(ElfMachine.Bpf, elf.Machine);
        Assert.Equal(ElfFileType.Relocatable, elf.FileType);
    }

    [Fact]
    public void Programs_that_share_a_static_method_each_keep_their_place_in_the_program_section()
    {
        var elf = ElfReader.Read(WriteObject("TailCalls"));
        var sections = elf.Symbols.Where(s => s.Type == ElfSymbolType.Func).ToDictionary(s => s.Name, s => (int)s.SectionIndex);

        int xdp = elf.FindSection("xdp")!.Index, text = elf.FindSection(".text")!.Index;
        Assert.Equal((xdp, xdp, xdp, text), (sections["Entry"], sections["Second"], sections["Third"], sections["TailCalls_Count"]));
    }

    [Fact]
    public void The_sections_have_the_types_flags_and_alignments_clang_gives_theirs()
    {
        var ours = ElfReader.Read(XdpDropObject.Value);
        var theirs = ElfReader.Read(Clang);

        foreach (var name in new[] { "xdp", ".rodata", ".maps", "license", ".BTF", ".BTF.ext", ".relxdp" })
        {
            var a = ours.FindSection(name);
            var b = theirs.FindSection(name);
            Assert.True(a is not null, $"no {name}");
            Assert.Equal((b!.Type, b.Flags), (a.Type, a.Flags));
            Assert.Equal(b.AddressAlign, a.AddressAlign);
        }

        Assert.Equal(theirs.FindSection(".rodata")!.Data, ours.FindSection(".rodata")!.Data); // 13132, little-endian
        Assert.Equal(theirs.FindSection(".maps")!.Size, ours.FindSection(".maps")!.Size);
        Assert.Equal(theirs.FindSection("license")!.Data, ours.FindSection("license")!.Data);
    }

    [Fact]
    public void The_symbols_name_the_program_the_map_the_global_and_the_license()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);
        var xdp = elf.FindSection("xdp")!;

        var filter = Assert.Single(elf.Symbols, s => s.Name == "Filter");
        Assert.Equal((ElfSymbolType.Func, ElfSymbolBinding.Global, 0ul, (ulong)xdp.Data.Length, (ushort)xdp.Index),
            (filter.Type, filter.Binding, filter.Value, filter.Size, filter.SectionIndex));

        var port = Assert.Single(elf.Symbols, s => s.Name == "BlockedPort");
        Assert.Equal((ElfSymbolType.Object, 0ul, 2ul), (port.Type, port.Value, port.Size));
        Assert.Equal(".rodata", elf.Sections[port.SectionIndex].Name);

        var drops = Assert.Single(elf.Symbols, s => s.Name == "drops");
        Assert.Equal((ElfSymbolType.Object, 0ul, 32ul), (drops.Type, drops.Value, drops.Size));
        Assert.Equal(".maps", elf.Sections[drops.SectionIndex].Name);

        Assert.Contains(elf.Symbols, s => s.Name == "_license" && elf.Sections[s.SectionIndex].Name == "license");
        Assert.Equal("", elf.Symbols[0].Name);
    }

    [Fact]
    public void The_relocations_sit_on_the_two_word_loads_and_name_the_map_and_the_global()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);
        var xdp = elf.FindSection("xdp")!;

        Assert.Equal(2, xdp.Relocations.Count);
        foreach (var relocation in xdp.Relocations)
        {
            Assert.Equal(BpfRelocationType.Bpf64_64, relocation.Type);
            Assert.Equal(0ul, relocation.Offset % 8);
            Assert.Equal(Isa.LdImm64, xdp.Data[(int)relocation.Offset]); // it lands on an LD_IMM64
        }

        Assert.Equal(["BlockedPort", "drops"], xdp.Relocations.Select(r => elf.Symbols[(int)r.SymbolIndex].Name).Order());
    }

    // ------------------------------------------------------------ BTF

    [Fact]
    public void The_map_definition_decodes_to_the_same_map_clang_describes()
    {
        var ours = BtfMapDefReader.Read(Btf(ElfReader.Read(XdpDropObject.Value))).Single();
        var theirs = BtfMapDefReader.Read(Btf(ElfReader.Read(Clang))).Single();

        Assert.Equal(("drops", 2u, 1u, 4u, 8u, 0u), (ours.Name, ours.MapType, ours.MaxEntries, ours.KeySize, ours.ValueSize, ours.MapFlags));
        Assert.Equal(
            (theirs.Name, theirs.MapType, theirs.MaxEntries, theirs.KeySize, theirs.ValueSize, theirs.MapFlags),
            (ours.Name, ours.MapType, ours.MaxEntries, ours.KeySize, ours.ValueSize, ours.MapFlags));
    }

    [Fact]
    public void The_map_struct_has_the_members_the_libbpf_idiom_names_in_the_order_clang_uses()
    {
        var graph = Btf(ElfReader.Read(XdpDropObject.Value));
        var clang = Btf(ElfReader.Read(Clang));

        string[] MemberNames(IBtfTypeGraph g) =>
            ((IBtfStruct)((IBtfDatasec)g.Find(".maps", BtfKind.Datasec)!).Variables.Single().Variable.Type).Members.Select(m => m.Name).ToArray();

        Assert.Equal(MemberNames(clang), MemberNames(graph));
        Assert.Equal(["type", "key", "value", "max_entries"], MemberNames(graph));
    }

    [Fact]
    public void The_datasecs_list_their_variables_with_offsets_and_sizes_and_the_rodata_one_is_const()
    {
        var graph = Btf(ElfReader.Read(XdpDropObject.Value));

        var maps = (IBtfDatasec)graph.Find(".maps", BtfKind.Datasec)!;
        Assert.Equal((32u, "drops", 0u, 32u), (maps.SizeBytes, maps.Variables.Single().Variable.Name, maps.Variables.Single().Offset, maps.Variables.Single().Size));

        var rodata = (IBtfDatasec)graph.Find(".rodata", BtfKind.Datasec)!;
        var port = rodata.Variables.Single();
        Assert.Equal(("BlockedPort", 0u, 2u), (port.Variable.Name, port.Offset, port.Size));
        var constant = Assert.IsAssignableFrom<IBtfConst>(port.Variable.Type);
        Assert.Equal((2, false), (((IBtfInt)constant.Target!).SizeBytes, ((IBtfInt)constant.Target).IsSigned));
        Assert.Equal(BtfLinkage.Global, port.Variable.Linkage);
    }

    [Fact]
    public void The_function_has_a_prototype_taking_a_pointer_to_xdp_md_and_returning_an_int()
    {
        var graph = Btf(ElfReader.Read(XdpDropObject.Value));

        var function = Assert.IsAssignableFrom<IBtfFunc>(graph.Find("Filter", BtfKind.Func));
        Assert.Equal(BtfLinkage.Global, function.Linkage);
        var parameter = Assert.Single(function.Proto.Params);
        Assert.Equal("ctx", parameter.Name);
        var xdpMd = Assert.IsAssignableFrom<IBtfStruct>(((IBtfPtr)parameter.Type!).Pointee);
        Assert.Equal(("xdp_md", 24, "data_end"), (xdpMd.Name, xdpMd.SizeBytes, xdpMd.Members[1].Name));
        Assert.Equal(4, ((IBtfInt)function.Proto.ReturnType!).SizeBytes);
    }

    // ------------------------------------------------------------ BTF.ext

    [Fact]
    public void Func_info_puts_the_function_at_the_start_of_its_section()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);
        var graph = Btf(elf);
        var ext = BtfExtReader.Read(elf.FindSection(".BTF.ext")!.Data, elf.FindSection(".BTF")!.Data);

        var section = Assert.Single(ext.FuncInfo);
        Assert.Equal("xdp", section.SectionName);
        var record = Assert.Single(section.Records);
        Assert.Equal(0u, record.InsnByteOffset);
        Assert.Equal("Filter", graph[(int)record.TypeId].Name);
        Assert.Equal(BtfKind.Func, graph[(int)record.TypeId].Kind);
    }

    [Fact]
    public void Line_info_maps_instructions_to_the_csharp_lines_and_carries_their_text()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);
        var ext = BtfExtReader.Read(elf.FindSection(".BTF.ext")!.Data, elf.FindSection(".BTF")!.Data);
        var code = elf.FindSection("xdp")!.Data;

        var records = Assert.Single(ext.LineInfo).Records;
        Assert.Equal("xdp", ext.LineInfo[0].SectionName);
        Assert.Equal(0u, records[0].InsnByteOffset); // the first record is at the first instruction
        Assert.Equal(records.Select(r => r.InsnByteOffset).Order(), records.Select(r => r.InsnByteOffset)); // in order
        Assert.All(records, r =>
        {
            Assert.True(r.InsnByteOffset < code.Length && r.InsnByteOffset % 8 == 0);
            Assert.EndsWith("XdpDrop.cs", r.FileName);
        });

        var source = File.ReadAllLines(records[0].FileName);
        Assert.All(records, r => Assert.Equal(source[(int)r.LineNumber - 1].Trim(), r.SourceLine));

        // The atomic add is on the line that says Atomic.Add.
        var atomic = Enumerable.Range(0, code.Length / 8).First(i => code[i * 8] == Isa.Atomic(8));
        var covering = records.Last(r => r.InsnByteOffset <= (uint)atomic * 8);
        Assert.Contains("Atomic.Add", covering.SourceLine);
    }

    // ------------------------------------------------------------ the loader's own stages

    [Fact]
    public void The_loaders_map_planner_finds_the_map_and_the_frozen_rodata()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);
        var clang = ElfReader.Read(Clang);

        var ours = BpfMapPlanner.Plan(elf, Btf(elf));
        var theirs = BpfMapPlanner.Plan(clang, Btf(clang));

        // The same specs: names, types, sizes, flags, initial bytes, freeze.
        Assert.Equal(
            theirs.Select(s => (s.Name, s.Type, s.KeySize, s.ValueSize, s.MaxEntries, s.Flags, s.Freeze, Initial: s.InitialValue is null ? "" : Convert.ToHexString(s.InitialValue))),
            ours.Select(s => (s.Name, s.Type, s.KeySize, s.ValueSize, s.MaxEntries, s.Flags, s.Freeze, Initial: s.InitialValue is null ? "" : Convert.ToHexString(s.InitialValue))));
        Assert.Equal([".rodata", "drops"], ours.Select(s => s.Name).Order());
        var rodata = ours.Single(s => s.Name == ".rodata");
        Assert.True(rodata.Freeze);
        Assert.Equal(13132, BinaryPrimitives.ReadUInt16LittleEndian(rodata.InitialValue));
    }

    [Fact]
    public void The_loaders_linker_patches_the_map_and_the_global_exactly_as_it_does_for_clang()
    {
        var elf = ElfReader.Read(XdpDropObject.Value);
        var clang = ElfReader.Read(Clang);
        var fds = new Dictionary<string, int> { ["drops"] = 7, [".rodata"] = 8 };

        var program = Assert.Single(BpfLinker.Link(elf, fds));
        var reference = Assert.Single(BpfLinker.Link(clang, fds));

        Assert.Equal(("Filter", Nbpf.Core.Native.BpfProgType.Xdp), (program.Name, program.Type));
        Assert.Equal(reference.Type, program.Type);

        BpfInsn[] Loads(BpfInsn[] insns) => insns.Where(i => i.OpCode == Isa.LdImm64).ToArray();
        var patched = Loads(program.Insns);
        Assert.Equal(2, patched.Length);
        Assert.Equal(
            Loads(reference.Insns).Select(i => (i.Src, i.Imm)).Order(),
            patched.Select(i => (i.Src, i.Imm)).Order()); // (src = 1, fd 7) for the map, (src = 2, fd 8) for the global
    }

    private static readonly IReadOnlyDictionary<int, string> Descriptors = new Dictionary<int, string> { [7] = "drops", [8] = ".rodata" };

    private static BpfCode Linked(byte[] obj)
    {
        var elf = ElfReader.Read(obj);
        var program = Assert.Single(BpfLinker.Link(elf, new Dictionary<string, int> { ["drops"] = 7, [".rodata"] = 8 }));
        return new BpfCode(program.Name, program.Insns, []);
    }

    [Fact]
    public void The_object_the_loader_would_load_behaves_like_the_one_it_would_load_from_clang()
    {
        // Compile, write, read, plan, link: then run the linked instructions, ours and clang's, on the same frames.
        var ours = Linked(XdpDropObject.Value);
        var clang = Linked(Clang);
        var random = new Random(404);
        var frames = BackendXdpTests.Frames.Select(f => (byte[])f[1]).ToList();
        for (var i = 0; i < 400; i++)
        {
            var frame = new byte[random.Next(0, 80)];
            random.NextBytes(frame);
            if (frame.Length >= 42 && random.Next(2) == 0)
            {
                frame[12] = 0x08;
                frame[13] = 0x00;
                frame[14] = 0x45;
                frame[23] = 17;
                frame[36] = 0x33;
                frame[37] = 0x4C; // 13132
            }

            frames.Add(frame);
        }

        var dropped = 0;
        foreach (var frame in frames)
        {
            var a = new XdpEnvironment(13132);
            var b = new XdpEnvironment(13132);
            var expected = (b.Run(clang, frame, descriptors: Descriptors), b.Drops.Value(0));
            var actual = (a.Run(ours, frame, descriptors: Descriptors), a.Drops.Value(0));
            Assert.True(expected == actual, $"{Convert.ToHexString(frame)}: clang {expected}, compiled {actual}");
            dropped += expected.Item1 == 1 ? 1 : 0;
        }

        Assert.True(dropped > 20, $"only {dropped} frames reached the drop");
    }
}

/// <summary>Objects with global data, several programs in one section, and calls.</summary>
public class ObjectWriterShapeTests
{
    // ------------------------------------------------------------ global data

    [Fact]
    public void Global_data_goes_to_rodata_data_and_bss_aligned_and_initialized()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Globals"));

        // .rodata: Threshold (4) at 0, Seed (8) at 8, Flag (1) at 16.
        var rodata = elf.FindSection(".rodata")!;
        Assert.Equal((17ul, 8ul, ElfSectionType.ProgBits), (rodata.Size, rodata.AddressAlign, rodata.Type));
        Assert.Equal(100u, BinaryPrimitives.ReadUInt32LittleEndian(rodata.Data));
        Assert.Equal(0x1122334455667788ul, BinaryPrimitives.ReadUInt64LittleEndian(rodata.Data.AsSpan(8)));
        Assert.Equal(3, rodata.Data[16]);
        Assert.Equal(ElfSectionFlags.Alloc, rodata.Flags);

        // .data: counter (4) at 0, mixed (2) at 4.
        var data = elf.FindSection(".data")!;
        Assert.Equal(6ul, data.Size);
        Assert.Equal(10u, BinaryPrimitives.ReadUInt32LittleEndian(data.Data));
        Assert.Equal((ushort)7, BinaryPrimitives.ReadUInt16LittleEndian(data.Data.AsSpan(4)));
        Assert.Equal(ElfSectionFlags.Alloc | ElfSectionFlags.Write, data.Flags);

        // .bss: no bytes in the file, but a size: total (8) at 0, spare (1) at 8.
        var bss = elf.FindSection(".bss")!;
        Assert.Equal((ElfSectionType.NoBits, 9ul), (bss.Type, bss.Size));
        Assert.Empty(bss.Data);
    }

    [Fact]
    public void Initial_values_keep_their_width_and_sign()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("WideGlobals"));

        void Holds(string name, byte[] expected)
        {
            var symbol = Assert.Single(elf.Symbols, s => s.Name == name);
            var section = elf.Sections[symbol.SectionIndex];
            Assert.Equal(char.IsUpper(name[0]) ? ".rodata" : ".data", section.Name);
            Assert.Equal(expected, section.Data.AsSpan((int)symbol.Value, (int)symbol.Size).ToArray());
        }

        foreach (var (rodata, data, value) in new[]
        {
            ("AboveInt", "aboveInt", 0x0000_0000_8000_0000ul),
            ("UIntMax", "uintMax", 0x0000_0000_FFFF_FFFFul),
            ("Negative", "negative", unchecked((ulong)-3000000000)),
            ("NegativeInt", "negativeInt", unchecked((ulong)-5L)),
            ("LongMin", "longMin", 0x8000_0000_0000_0000ul),
            ("AboveLong", "aboveLong", 0x8000_0000_0000_0001ul),
            ("ULongMax", "ulongMax", ulong.MaxValue),
        })
        {
            var expected = new byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(expected, value);
            Holds(rodata, expected);
            Holds(data, expected);
        }

        Holds("Narrow", [0xFF, 0xFF, 0xFF, 0xFF]);
        Holds("Tiny", [0xFF]);
        Holds("narrow", [0xFF, 0xFF]);
        Holds("truth", [1]);
    }

    [Fact]
    public void Each_global_is_a_symbol_at_its_offset_in_its_section()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Globals"));

        (string Section, ulong Value, ulong Size) Of(string name)
        {
            var symbol = Assert.Single(elf.Symbols, s => s.Name == name);
            Assert.Equal((ElfSymbolType.Object, ElfSymbolBinding.Global), (symbol.Type, symbol.Binding));
            return (elf.Sections[symbol.SectionIndex].Name, symbol.Value, symbol.Size);
        }

        Assert.Equal((".rodata", 0ul, 4ul), Of("Threshold"));
        Assert.Equal((".rodata", 8ul, 8ul), Of("Seed"));
        Assert.Equal((".rodata", 16ul, 1ul), Of("Flag"));
        Assert.Equal((".data", 0ul, 4ul), Of("counter"));
        Assert.Equal((".data", 4ul, 2ul), Of("mixed"));
        Assert.Equal((".bss", 0ul, 8ul), Of("total"));
        Assert.Equal((".bss", 8ul, 1ul), Of("spare"));
    }

    [Fact]
    public void The_loaders_planner_makes_a_frozen_rodata_map_and_writable_data_and_bss_maps()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Globals"));

        var specs = BpfMapPlanner.Plan(elf, BtfReader.Read(elf.FindSection(".BTF")!.Data)).ToDictionary(s => s.Name);

        Assert.Equal([".bss", ".data", ".rodata"], specs.Keys.Order());
        Assert.Equal((17u, true), (specs[".rodata"].ValueSize, specs[".rodata"].Freeze));
        Assert.Equal((6u, false), (specs[".data"].ValueSize, specs[".data"].Freeze));
        Assert.Equal((9u, false, true), (specs[".bss"].ValueSize, specs[".bss"].Freeze, specs[".bss"].InitialValue is null));
    }

    [Fact]
    public void The_loaders_linker_turns_each_global_into_the_sections_map_and_the_offset_within_it()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Globals"));
        var fds = new Dictionary<string, int> { [".rodata"] = 3, [".data"] = 4, [".bss"] = 5 };

        var program = Assert.Single(BpfLinker.Link(elf, fds));

        // (map fd in the low slot, byte offset in the high slot) for every global-data load.
        var loads = Enumerable.Range(0, program.Insns.Length)
            .Where(i => program.Insns[i].OpCode == Isa.LdImm64)
            .Select(i => (Fd: program.Insns[i].Imm, Offset: program.Insns[i + 1].Imm, Src: (byte)program.Insns[i].Src))
            .ToList();
        Assert.All(loads, l => Assert.Equal(Isa.PseudoMapValue, l.Src));
        Assert.Contains((3, 0, Isa.PseudoMapValue), loads); // Threshold
        Assert.Contains((3, 8, Isa.PseudoMapValue), loads); // Seed
        Assert.Contains((3, 16, Isa.PseudoMapValue), loads); // Flag
        Assert.Contains((4, 0, Isa.PseudoMapValue), loads); // counter
        Assert.Contains((4, 4, Isa.PseudoMapValue), loads); // mixed
        Assert.Contains((5, 0, Isa.PseudoMapValue), loads); // total
        Assert.Contains((5, 8, Isa.PseudoMapValue), loads); // spare
    }

    [Fact]
    public void Global_data_is_described_in_BTF_one_datasec_per_section()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("Globals"));
        var graph = BtfReader.Read(elf.FindSection(".BTF")!.Data);

        var rodata = (IBtfDatasec)graph.Find(".rodata", BtfKind.Datasec)!;
        Assert.Equal(["Threshold", "Seed", "Flag"], rodata.Variables.Select(v => v.Variable.Name));
        Assert.Equal([0u, 8u, 16u], rodata.Variables.Select(v => v.Offset));
        Assert.All(rodata.Variables, v => Assert.IsAssignableFrom<IBtfConst>(v.Variable.Type)); // readonly is const
        var data = (IBtfDatasec)graph.Find(".data", BtfKind.Datasec)!;
        Assert.Equal(["counter", "mixed"], data.Variables.Select(v => v.Variable.Name));
        Assert.All(data.Variables, v => Assert.IsAssignableFrom<IBtfInt>(v.Variable.Type)); // writable is not
        Assert.NotNull(graph.Find(".bss", BtfKind.Datasec));
    }

    [Fact]
    public void A_type_that_leads_back_to_itself_through_pointers_is_one_BTF_type()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("LinkedNodes"));
        var graph = BtfReader.Read(elf.FindSection(".BTF")!.Data);

        IBtfType? Pointee(IBtfType type) => ((IBtfPtr)type).Pointee;
        IBtfStruct Struct(string name) => (IBtfStruct)graph.Find(name, BtfKind.Struct)!;

        var node = Struct("ListNode");
        Assert.Same(node, Pointee(node.Members[0].Type));

        var (parent, child) = (Struct("Parent"), Struct("Child"));
        Assert.Same(child, Pointee(parent.Members.Single().Type));
        Assert.Same(parent, Pointee(child.Members.Single().Type));
    }

    // ------------------------------------------------------------ several programs, and calls

    [Fact]
    public void Several_programs_with_one_section_name_share_the_section_each_with_its_own_symbol()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("PackedFields"));
        var xdp = elf.FindSection("xdp")!;

        var functions = elf.Symbols.Where(s => s.Type == ElfSymbolType.Func && s.SectionIndex == xdp.Index && s.Binding == ElfSymbolBinding.Global).OrderBy(s => s.Value).ToList();

        Assert.Equal(["FoldsOddFields", "FetchesTheOldValue", "AddsToAThirtyTwoBitValue", "FillsAStructFieldByField"], functions.Select(f => f.Name));
        Assert.Equal(0ul, functions[0].Value);
        for (var i = 1; i < functions.Count; i++)
            Assert.Equal(functions[i - 1].Value + functions[i - 1].Size, functions[i].Value); // back to back
        Assert.Equal((ulong)xdp.Data.Length, functions[^1].Value + functions[^1].Size);

        var programs = BpfLinker.Link(elf, new Dictionary<string, int> { ["folded"] = 1, ["tally"] = 2, ["small"] = 3 });
        Assert.Equal(functions.Select(f => f.Name).Order(), programs.Select(p => p.Name).Order());
        Assert.All(programs, p => Assert.Equal(Nbpf.Core.Native.BpfProgType.Xdp, p.Type));
    }

    [Fact]
    public void A_function_a_program_calls_goes_to_text_and_the_call_is_a_relocation_the_linker_resolves()
    {
        var elf = ElfReader.Read(ObjectWriterTests.WriteObject("PackedFields"));

        var text = elf.FindSection(".text")!;
        var weigh = Assert.Single(elf.Symbols, s => s.Name == "PackedFields_Weigh");
        Assert.Equal((ElfSymbolType.Func, ElfSymbolBinding.Local, (ushort)text.Index), (weigh.Type, weigh.Binding, weigh.SectionIndex));
        Assert.Equal(ElfSectionFlags.Alloc | ElfSectionFlags.Execute, text.Flags);

        var call = Assert.Single(elf.FindSection("xdp")!.Relocations, r => r.Type == BpfRelocationType.Bpf64_32);
        Assert.Equal("PackedFields_Weigh", elf.Symbols[(int)call.SymbolIndex].Name);

        var fills = BpfLinker.Link(elf, new Dictionary<string, int> { ["folded"] = 1, ["tally"] = 2, ["small"] = 3 }).Single(p => p.Name == "FillsAStructFieldByField");
        var callInsn = fills.Insns.Single(i => i.OpCode == (byte)(Isa.JMP | Isa.CALL) && (byte)i.Src == Isa.PseudoCall);
        var at = Array.IndexOf(fills.Insns, callInsn);
        var target = at + 1 + callInsn.Imm;
        Assert.True(target > at && target < fills.Insns.Length, "the call lands in the appended callee");
        Assert.Equal((byte)(Isa.JMP | Isa.EXIT), fills.Insns[^1].OpCode); // and the stream ends with the callee's exit
    }

    public static TheoryData<string> CallingFunctions => new("Calls", "AddressTaken", "Pressure", "CallsInLoop", "UsesFive");

    /// <summary>A function of <see cref="ControlFlow"/> as a one-program object, as a loader would see it.</summary>
    private static byte[] LooseObject(string name)
    {
        var diagnostics = new DiagnosticBag();
        var method = IlCorpus.Method(IlCorpus.Fixtures, typeof(ControlFlow).FullName!, name);
        var function = new IlToIr(null, diagnostics).BuildFunction(method)!;
        var model = new BpfObjectModel(method.DeclaringType, "GPL");
        var program = new ProgramInfo(method, ProgramKind.Xdp, "xdp");
        model.Programs.Add(program);
        function.Program = program;

        var module = new IrModule(model);
        var seen = new HashSet<IrFunction>();
        var work = new Stack<IrFunction>([function]);
        while (work.Count > 0)
        {
            var next = work.Pop();
            if (!seen.Add(next))
                continue;
            module.Functions.Add(next);
            foreach (var call in next.Instructions.Where(i => i.Op == Op.Call))
                work.Push((IrFunction)call.Aux!);
        }

        var compiled = BackendCompiler.Compile(module, diagnostics);
        var bytes = ObjectWriter.Write(compiled, model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    [Theory]
    [MemberData(nameof(CallingFunctions))]
    public void A_program_linked_with_its_callees_computes_what_the_method_computes(string name)
    {
        // Compile, write, read, link as the loader does, and run the single instruction stream it would hand the kernel.
        var elf = ElfReader.Read(LooseObject(name));
        var linked = Assert.Single(BpfLinker.Link(elf, new Dictionary<string, int>()));
        Assert.True(elf.FindSection(".text") is not null, "the callee is in .text");
        var code = new BpfCode(name, linked.Insns, []);
        var reflected = typeof(ControlFlow).GetMethod(name)!;
        var random = new Random(name.GetHashCode());
        var interpreter = new BpfInterpreter((id, _, _) => throw new BpfFault($"helper {id}"), n => throw new BpfFault(n), n => throw new BpfFault(n), n => throw new BpfFault(n));

        for (var run = 0; run < 200; run++)
        {
            var values = reflected.GetParameters().Select(_ => random.Next(-8, 80)).ToArray();
            var expected = (int)reflected.Invoke(null, values.Cast<object>().ToArray())!;

            var registers = values.Select(v => (uint)v | ((ulong)random.NextInt64() << 32)).ToArray();
            var actual = (int)(uint)interpreter.Run(code, registers);

            Assert.True(expected == actual, $"{name}({string.Join(", ", values)}): the method returns {expected}, the linked program {actual}");
        }
    }
}
