using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Core.Insns;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The ELF and BTF builders, each read back by this repository's own readers.</summary>
public class ObjectBuilderTests
{
    // ------------------------------------------------------------ ELF

    private static ElfSection Code(string name, int bytes) =>
        new(name, ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfExec, 8, new byte[bytes]);

    [Fact]
    public void Sections_symbols_and_relocations_read_back_as_written()
    {
        var elf = new ElfBuilder();
        var text = Code("xdp", 32);
        var data = new ElfSection(".rodata", ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc, 2, [1, 2, 3]);
        var textIndex = elf.Add(text);
        var dataIndex = elf.Add(data);
        // A global is added before the local: the table must still list the locals first.
        var global = elf.AddSymbol(new ElfSym("entry", ElfSymbolKind.Func, global: true, textIndex, 0, 16));
        var local = elf.AddSymbol(new ElfSym("helper", ElfSymbolKind.Func, global: false, textIndex, 16, 16));
        var variable = elf.AddSymbol(new ElfSym("limit", ElfSymbolKind.Object, global: true, dataIndex, 2, 1));
        elf.AddRelocation(text, new ElfRel(8, variable, ElfBuilder.RBpf6464));
        elf.AddRelocation(text, new ElfRel(24, local, ElfBuilder.RBpf6432));

        var read = ElfReader.Read(elf.Build());

        Assert.Equal(["", "xdp", ".rodata", ".relxdp", ".symtab", ".strtab", ".shstrtab"], read.Sections.Select(s => s.Name));
        Assert.Equal([1, 2, 3], read.FindSection(".rodata")!.Data);
        // Symbols: the null symbol, then the locals, then the globals, in the order given within each.
        Assert.Equal(["", "helper", "entry", "limit"], read.Symbols.Select(s => s.Name));
        Assert.Equal((ElfSymbolBinding.Local, ElfSymbolBinding.Global), (read.Symbols[1].Binding, read.Symbols[2].Binding));
        Assert.Equal(2u, read.FindSection(".symtab")!.Info); // the first global
        Assert.Equal([(8ul, "limit", BpfRelocationType.Bpf64_64), (24ul, "helper", BpfRelocationType.Bpf64_32)],
            read.FindSection("xdp")!.Relocations.Select(r => (r.Offset, read.Symbols[(int)r.SymbolIndex].Name, r.Type)));
        var rel = read.FindSection(".relxdp")!;
        Assert.Equal((read.FindSection(".symtab")!.Index, read.FindSection("xdp")!.Index), ((int)rel.Link, (int)rel.Info));
    }

    [Fact]
    public void Every_section_starts_at_a_multiple_of_its_alignment_and_nothing_overlaps()
    {
        var elf = new ElfBuilder();
        elf.Add(Code("a", 3));
        elf.Add(new ElfSection("b", ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc, 16, new byte[5]));
        elf.Add(new ElfSection("c", ElfBuilder.ShtProgBits, ElfBuilder.ShfAlloc, 4, new byte[7]));
        var bytes = elf.Build();

        var read = ElfReader.Read(bytes);

        var ranges = read.Sections.Skip(1).Select(s => (Start: s.Offset, End: s.Offset + (ulong)s.Data.Length, s.AddressAlign)).ToList();
        Assert.All(ranges, r => Assert.Equal(0ul, r.Start % Math.Max(r.AddressAlign, 1)));
        foreach (var (a, b) in ranges.Zip(ranges.Skip(1)))
            Assert.True(a.End <= b.Start, "sections overlap");
        Assert.True(ranges.Max(r => r.End) <= (ulong)bytes.Length);
    }

    [Fact]
    public void A_bss_section_has_a_size_and_no_bytes_in_the_file()
    {
        var withBss = new ElfBuilder();
        withBss.Add(new ElfSection(".bss", ElfBuilder.ShtNoBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfWrite, 8, []) { NoBitsSize = 4096 });
        var without = new ElfBuilder();
        without.Add(new ElfSection(".bss", ElfBuilder.ShtNoBits, ElfBuilder.ShfAlloc | ElfBuilder.ShfWrite, 8, []) { NoBitsSize = 8 });

        var section = ElfReader.Read(withBss.Build()).FindSection(".bss")!;

        Assert.Equal((ElfSectionType.NoBits, 4096ul), (section.Type, section.Size));
        Assert.Equal(withBss.Build().Length, without.Build().Length); // 4096 bytes of zeros are not stored
    }

    [Fact]
    public void An_empty_object_is_still_a_valid_file()
    {
        var read = ElfReader.Read(new ElfBuilder().Build());

        Assert.Equal(ElfMachine.Bpf, read.Machine);
        Assert.Equal(["", ".symtab", ".strtab", ".shstrtab"], read.Sections.Select(s => s.Name));
    }

    // ------------------------------------------------------------ BTF

    [Fact]
    public void Types_and_strings_are_shared_and_ids_start_at_one()
    {
        var btf = new BtfBuilder();

        var a = btf.Int("int", 4, true);
        var b = btf.Int("int", 4, true);
        var c = btf.Int("unsigned int", 4, false);
        Assert.Equal((1, 1, 2), (a, b, c));
        Assert.Equal(btf.Pointer(a), btf.Pointer(a));
        Assert.Equal(btf.String("x"), btf.String("x"));
        Assert.Equal(0u, btf.String(""));
    }

    [Fact]
    public void Every_kind_the_writer_produces_reads_back_as_written()
    {
        var btf = new BtfBuilder();
        var int32 = btf.Int("int", 4, true);
        var u8 = btf.Int("unsigned char", 1, false);
        var boolean = btf.Int("_Bool", 1, false, isBool: true);
        var pointer = btf.Pointer(int32);
        var array = btf.Array(u8, int32, 7);
        var constant = btf.Const(u8);
        var record = btf.Struct("pair", 8, [new BtfMemberSpec("first", int32, 0), new BtfMemberSpec("second", u8, 32)]);
        var proto = btf.FuncProto(int32, [("a", pointer), ("b", record)]);
        var function = btf.Func("go", proto, global: true);
        var variable = btf.Var("flag", constant, global: false);
        btf.Datasec(".rodata", 16, [new BtfSectionVar(variable, 8, 1)]);

        var graph = BtfReader.Read(btf.Build());

        Assert.Equal(11, graph.Types.Count);
        var number = Assert.IsAssignableFrom<IBtfInt>(graph[int32]);
        Assert.Equal(("int", 4, true, 32), (number.Name, number.SizeBytes, number.IsSigned, number.Bits));
        Assert.True(((IBtfInt)graph[boolean]).IsBool);
        Assert.Same(graph[int32], ((IBtfPtr)graph[pointer]).Pointee);
        var arr = (IBtfArray)graph[array];
        Assert.Equal((7u, "unsigned char", "int"), (arr.Length, arr.ElementType.Name, arr.IndexType.Name));
        Assert.Equal("unsigned char", ((IBtfConst)graph[constant]).Target!.Name);
        var s = (IBtfStruct)graph[record];
        Assert.Equal(("pair", 8), (s.Name, s.SizeBytes));
        Assert.Equal([("first", 0u), ("second", 32u)], s.Members.Select(m => (m.Name, m.BitOffset)));
        var f = (IBtfFunc)graph[function];
        Assert.Equal(("go", BtfLinkage.Global, 2), (f.Name, f.Linkage, f.Proto.Params.Count));
        Assert.Equal(["a", "b"], f.Proto.Params.Select(p => p.Name));
        Assert.Equal(BtfLinkage.Static, ((IBtfVar)graph[variable]).Linkage);
        var sec = (IBtfDatasec)graph.Find(".rodata", BtfKind.Datasec)!;
        Assert.Equal((16u, 8u, 1u), (sec.SizeBytes, sec.Variables.Single().Offset, sec.Variables.Single().Size));
    }

    [Fact]
    public void An_empty_BTF_section_is_valid_and_has_no_types()
    {
        Assert.Empty(BtfReader.Read(new BtfBuilder().Build()).Types);
    }

    [Fact]
    public void Ext_info_reads_back_with_its_strings_in_the_BTF_string_table()
    {
        var btf = new BtfBuilder();
        var ext = new BtfExtBuilder(btf);
        ext.AddFunctions("xdp", [(0, 5), (64, 6)]);
        ext.AddLines("xdp", [(0, "a.cs", "int x = 1;", 10, 5), (16, "a.cs", "return x;", 11, 9)]);

        var info = BtfExtReader.Read(ext.Build(), btf.Build());

        Assert.Equal([(0u, 5u), (64u, 6u)], info.FuncInfo.Single().Records.Select(r => (r.InsnByteOffset, r.TypeId)));
        Assert.Equal([(0u, "a.cs", "int x = 1;", 10u, 5u), (16u, "a.cs", "return x;", 11u, 9u)],
            info.LineInfo.Single().Records.Select(r => (r.InsnByteOffset, r.FileName, r.SourceLine, r.LineNumber, r.ColumnNumber)));
        Assert.Empty(info.CoreRelos);
    }

    [Fact]
    public void Ext_info_with_nothing_in_it_reads_back_empty()
    {
        var btf = new BtfBuilder();
        var info = BtfExtReader.Read(new BtfExtBuilder(btf).Build(), btf.Build());

        Assert.Empty(info.FuncInfo);
        Assert.Empty(info.LineInfo);
    }

    // ------------------------------------------------------------ C# types in BTF

    private static TypeSig KernelType(string fullName)
    {
        var (assembly, type) = IlCorpus.KernelSurface.SelectMany(a => a.Types.Where(t => t.FullName == fullName).Select(t => (a, t))).Single();
        return new NamedSig(assembly.Name, fullName, true, new TypeDefinitionRef(assembly, type.Handle));
    }

    [Theory]
    [InlineData(typeof(Nbpf.Kernel.Structs.Ethhdr), "Nbpf.Kernel.Structs.Ethhdr")]
    [InlineData(typeof(Nbpf.Kernel.Structs.Iphdr), "Nbpf.Kernel.Structs.Iphdr")]
    [InlineData(typeof(Nbpf.Kernel.Structs.Udphdr), "Nbpf.Kernel.Structs.Udphdr")]
    public void A_struct_becomes_a_BTF_struct_with_the_runtimes_size_and_member_offsets(Type runtime, string name)
    {
        var btf = new BtfBuilder();
        var id = new BtfTypes(btf).For(KernelType(name));

        var graph = BtfReader.Read(btf.Build());
        var type = Assert.IsAssignableFrom<IBtfStruct>(graph[id]);

        Assert.Equal(runtime.Name, type.Name);
        Assert.Equal(Marshal.SizeOf(runtime), type.SizeBytes);
        foreach (var member in type.Members)
            Assert.Equal((uint)Marshal.OffsetOf(runtime, member.Name) * 8, member.BitOffset);
        Assert.Equal(runtime.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Length, type.Members.Count);
    }

    [Fact]
    public void Nested_structs_enums_pointers_and_primitives_map_to_the_matching_BTF()
    {
        var btf = new BtfBuilder();
        var types = new BtfTypes(btf);

        var tcp = (IBtfStruct)BtfReader.Read(Finish(btf, types.For(KernelType("Nbpf.Kernel.Structs.Ipv6hdr")))).Find("Ipv6hdr", BtfKind.Struct)!;
        var saddr = tcp.Members.Single(m => m.Name == "Saddr");
        Assert.Equal("In6Addr", ((IBtfStruct)saddr.Type).Name); // a struct field is a struct
        var flow = (IBtfArray)tcp.Members.Single(m => m.Name == "FlowLbl").Type;
        Assert.Equal((3u, "unsigned char"), (flow.Length, ((IBtfInt)flow.ElementType).Name)); // an inline array is an array

        var graph = BtfReader.Read(Finish(btf, types.For(KernelType("Nbpf.Kernel.MapCreateFlags")))); // an enum is its underlying integer
        Assert.Equal(("unsigned int", 4), (graph.Find("unsigned int", BtfKind.Int)!.Name, ((IBtfInt)graph.Find("unsigned int", BtfKind.Int)!).SizeBytes));

        var sig = new ByRefSig(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.UInt32));
        Assert.Equal("unsigned int", ((IBtfPtr)BtfReader.Read(Finish(btf, types.For(sig))).Types.Last()).Pointee!.Name);
    }

    private static byte[] Finish(BtfBuilder btf, int _) => btf.Build();

    [Fact]
    public void A_type_with_no_BTF_form_is_refused_by_name()
    {
        var types = new BtfTypes(new BtfBuilder());

        var error = Assert.Throws<NotSupportedException>(() => types.For(new PrimitiveSig(System.Reflection.Metadata.PrimitiveTypeCode.Double)));
        Assert.Contains("double", error.Message);
    }

    // ------------------------------------------------------------ the writer's refusals and the command

    [Fact]
    public void A_relocation_to_something_outside_the_object_is_reported_not_written()
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("XdpDrop", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        var compiled = BackendCompiler.Compile(module, diagnostics);

        // Write it with a model that does not declare the map the code refers to.
        var other = new BpfObjectModel(model.Type, "GPL");
        other.Globals.AddRange(model.Globals);

        Assert.Null(ObjectWriter.Write(compiled, other, diagnostics));
        var error = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.BackendLimit, error.Code);
        Assert.Contains("not part of the object", error.Message);
    }

    [Fact]
    public void The_obj_command_writes_one_file_per_object_and_the_files_are_readable()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-obj-" + Guid.NewGuid().ToString("N"));
        try
        {
            var output = new StringWriter();
            var code = Cli.Run(["obj", IlCorpus.FixturesPath, "--out", directory], output, new StringWriter());

            Assert.Equal(0, code);
            // One file for each [BpfObject] class of the fixtures, named by the class (not a list to keep up to date).
            var expected = ObjectModelReader.Read(IlCorpus.Fixtures, new DiagnosticBag()).Select(m => m.Type.FullName.Split('.', '+')[^1] + ".bpf.o").Order().ToList();
            Assert.True(expected.Count >= 15);
            Assert.Equal(expected, Directory.GetFiles(directory).Select(Path.GetFileName).Order());
            Assert.All(Directory.GetFiles(directory), f => Assert.Equal(ElfMachine.Bpf, ElfReader.Read(File.ReadAllBytes(f)).Machine));
            Assert.Contains("XdpDrop.bpf.o", output.ToString());
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void The_obj_command_writes_nothing_for_an_object_with_errors_and_says_why()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-obj-" + Guid.NewGuid().ToString("N"));
        var error = new StringWriter();

        var code = Cli.Run(["obj", typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location, "--type", "NullChecks", "--out", directory], new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.False(Directory.Exists(directory));
        Assert.Contains("NBPF1001", error.ToString());
    }

    [Fact]
    public void The_obj_command_refuses_two_objects_that_would_be_written_to_one_file()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-obj-" + Guid.NewGuid().ToString("N"));
        var assembly = typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location;
        try
        {
            var error = new StringWriter();
            Assert.Equal(1, Cli.Run(["obj", assembly, "--type", "SameNames", "--out", directory], new StringWriter(), error));
            Assert.Contains("NBPF3007", error.ToString());
            Assert.Contains("SameNames.One.Twin", error.ToString());
            Assert.Contains("SameNames.Two.TWIN", error.ToString());
            Assert.False(Directory.Exists(directory));

            // With the filter taking only one of the two there is no collision, and objects of different names are all written.
            Assert.Equal(0, Cli.Run(["obj", assembly, "--type", "SameNames.Two", "--out", directory], new StringWriter(), new StringWriter()));
            Assert.Equal(["Single.bpf.o", "TWIN.bpf.o"], Directory.GetFiles(directory).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void The_obj_command_rejects_bad_usage()
    {
        Assert.Equal(2, Cli.Run(["obj"], new StringWriter(), new StringWriter()));
        Assert.Equal(2, Cli.Run(["obj", "a.dll", "--out"], new StringWriter(), new StringWriter()));
        Assert.Equal(2, Cli.Run(["obj", "a.dll", "--bogus"], new StringWriter(), new StringWriter()));
        Assert.Equal(1, Cli.Run(["obj", Path.Combine(AppContext.BaseDirectory, "missing.dll")], new StringWriter(), new StringWriter()));
    }

    [Fact]
    public void The_obj_command_lists_what_it_wrote_for_a_build_to_track()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nbpf-list-" + Guid.NewGuid().ToString("N"));
        try
        {
            var list = Path.Combine(directory, "sub", "objects.txt");
            Assert.Equal(0, Cli.Run(["obj", IlCorpus.FixturesPath, "--out", directory, "--list", list, "--type", "XdpDrop"], new StringWriter(), new StringWriter()));

            Assert.Equal([Path.Combine(directory, "XdpDrop.bpf.o")], File.ReadAllLines(list));

            // A refused build writes no list: the one from the last good build stays what it was.
            File.Delete(list);
            Assert.Equal(1, Cli.Run(["obj", typeof(Nbpf.Compiler.NegativeFixtures.NullChecks).Assembly.Location, "--out", directory, "--list", list, "--type", "NullChecks"], new StringWriter(), new StringWriter()));
            Assert.False(File.Exists(list));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
