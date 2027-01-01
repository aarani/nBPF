using System.Buffers.Binary;
using Nbpf.Btf;
using Nbpf.Btf.Tests;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// The two things libbpf does with data sections beyond a map each: per-CPU global data (<c>.percpu</c>), and pointers to functions in read-only
/// data, which a program that calls through a register gets a copy of the section for. The objects are written here; the live tests accept what a
/// kernel without the feature says, which is that it lacks it.
/// </summary>
public class DataSectionTests
{
    private const byte LoadWord = 0x61, LoadDword = 0x79, CallX = 0x8d, JumpEqual = 0x15;

    private static readonly BpfInsn[] LdImm64 = [new(0x18, Reg.R1, 0, 0, 0), new(0, 0, 0, 0, 0)];

    /// <summary>
    /// A <c>.percpu</c> section with a counter that starts at 7: "read" returns it, "guarded" would but never gets there, and "pass" has nothing to do
    /// with it. A program left out is not in the object.
    /// </summary>
    private static byte[] PerCpuObject(params string[] programs)
    {
        var elf = new CraftedObject();
        var code = new List<BpfInsn>();
        var functions = new List<(string Name, int Start, int Length, int? Load)>();
        foreach (var name in programs)
        {
            var start = code.Count;
            int? load = null;
            if (name == "guarded")
                code.AddRange([Asm.MovImm(Reg.R0, 0), new BpfInsn(JumpEqual, Reg.R0, 0, 3, 0)]);
            if (name != "pass")
            {
                load = code.Count;
                code.AddRange([.. LdImm64, new BpfInsn(LoadWord, Reg.R0, Reg.R1, 0, 0)]);
            }
            else
            {
                code.Add(Asm.MovImm(Reg.R0, 2));
            }

            code.Add(Asm.Exit());
            functions.Add((name, start, code.Count - start, load));
        }

        var section = elf.Code("xdp", [.. code]);
        var data = elf.Data(".percpu", [7, 0, 0, 0], ElfSectionFlags.Alloc | ElfSectionFlags.Write);
        var counter = elf.Define("counter", data, 0, 4, ElfSymbolType.Object);
        foreach (var (name, start, length, load) in functions)
        {
            elf.Define(name, section, (ulong)start * 8, (ulong)length * 8);
            if (load is { } at)
                elf.Relocate(section, (ulong)at * 8, counter);
        }

        var btf = new BtfBlobBuilder();
        var variable = btf.AddVar("counter", btf.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed), BtfLinkage.Global);
        btf.AddDatasec(".percpu", 4, (variable, 0, 4));
        elf.Data(".BTF", btf.Build(), ElfSectionFlags.None);
        elf.Data("license", "GPL\0"u8.ToArray());
        return elf.Build();
    }

    /// <summary>
    /// "call" reads a pointer from <c>.rodata</c> and calls it: at offset 0 the static function "seven", at 8 the global "one", which callx cannot
    /// call, and at 16 a number. "plain" only reads the number. With <paramref name="directly"/>, "call" also calls "one" by name.
    /// </summary>
    private static byte[] CallXObject(bool directly = false)
    {
        var elf = new CraftedObject();
        var text = elf.Code(".text", Asm.MovImm(Reg.R0, 1), Asm.Exit(), Asm.MovImm(Reg.R0, 7), Asm.Exit());
        var call = new List<BpfInsn>();
        if (directly)
            call.Add(new BpfInsn(Asm.CallOpCode, 0, (Reg)Asm.PseudoCall, 0, -1));
        var load = call.Count;
        call.AddRange([.. LdImm64, new BpfInsn(LoadDword, Reg.R2, Reg.R1, 0, 0), new BpfInsn(CallX, Reg.R2, 0, 0, 0), Asm.Exit()]);
        var plain = call.Count;
        call.AddRange([.. LdImm64, new BpfInsn(LoadDword, Reg.R0, Reg.R1, 16, 0), Asm.Exit()]);
        var section = elf.Code("xdp", [.. call]);

        var values = new byte[24];
        BinaryPrimitives.WriteUInt64LittleEndian(values, 16); // the addend: "seven" is 16 bytes into .text
        BinaryPrimitives.WriteUInt64LittleEndian(values.AsSpan(16), 2);
        var rodata = elf.Data(".rodata", values);

        var textSymbol = elf.SectionSymbol(text);
        var one = elf.Define("one", text, 0, 16);
        elf.Define("seven", text, 16, 16, ElfSymbolType.Func, ElfSymbolBinding.Local);
        var rodataSymbol = elf.SectionSymbol(rodata);
        elf.Define("call", section, 0, (ulong)plain * 8);
        elf.Define("plain", section, (ulong)plain * 8, (ulong)(call.Count - plain) * 8);
        if (directly)
            elf.Relocate(section, 0, one, BpfRelocationType.Bpf64_32);
        elf.Relocate(section, (ulong)load * 8, rodataSymbol);
        elf.Relocate(section, (ulong)plain * 8, rodataSymbol);
        elf.Relocate(rodata, 0, textSymbol, BpfRelocationType.Bpf64_Abs64);
        elf.Relocate(rodata, 8, one, BpfRelocationType.Bpf64_Abs64);

        // As clang's objects have it: the kernel learns of a function that only data refers to from the program's func_info.
        var btf = new BtfBlobBuilder();
        var proto = btf.AddFuncProto(btf.AddInt("int", 4, BtfBlobBuilder.IntEncoding.Signed));
        uint Function(string name, BtfLinkage linkage) => (uint)btf.AddFunc(name, proto, linkage);
        var ext = new BtfExtBlobBuilder(btf);
        ext.AddFuncSection(".text", (0, Function("one", BtfLinkage.Global)), (16, Function("seven", BtfLinkage.Static)));
        ext.AddFuncSection("xdp", (0, Function("call", BtfLinkage.Global)), ((uint)plain * 8, Function("plain", BtfLinkage.Global)));
        var records = ext.Build(); // before the BTF: its section names are strings there
        elf.Data(".BTF", btf.Build(), ElfSectionFlags.None);
        elf.Data(".BTF.ext", records, ElfSectionFlags.None);
        elf.Data("license", "GPL\0"u8.ToArray());
        return elf.Build();
    }

    private static IReadOnlyList<LinkedProgram> Link(byte[] bytes, IReadOnlySet<string>? notCreated = null) => BpfLinker.Link(
        ElfReader.Read(bytes), new Dictionary<string, int> { [".rodata"] = 10, [".percpu"] = 11 }, notCreated: notCreated);

    // ---- planning and linking, on any host ---------------------------------------

    [Fact]
    public void A_percpu_section_is_a_per_CPU_array_that_starts_with_its_bytes()
    {
        var elf = ElfReader.Read(PerCpuObject("read"));

        var spec = Assert.Single(BpfMapPlanner.Plan(elf, BtfReader.Read(elf.FindSection(".BTF")!.Data)));

        Assert.Equal((".percpu", BpfMapType.PerCpuArray, 4u, 4u, 1u), (spec.Name, spec.Type, spec.KeySize, spec.ValueSize, spec.MaxEntries));
        Assert.Equal((BpfMapCreateFlags.None, false), (spec.Flags, spec.Freeze));
        Assert.Equal([7, 0, 0, 0], spec.InitialValue);
        Assert.NotEqual(0u, spec.BtfValueTypeId);
    }

    [Fact]
    public void A_percpu_variable_is_an_offset_into_the_sections_map()
    {
        var program = Assert.Single(Link(PerCpuObject("read")));

        Assert.Equal((Asm.PseudoMapValue, 11, 0), ((byte)program.Insns[0].Src, program.Insns[0].Imm, program.Insns[1].Imm));
    }

    // libbpf's poison_map_ldimm64: both slots, so that only a path that reaches them is refused.
    [Fact]
    public void A_load_from_a_section_that_was_not_made_is_poisoned()
    {
        var program = Assert.Single(Link(PerCpuObject("read"), new HashSet<string> { ".percpu" }));

        var poison = Asm.CallHelper(BpfLinker.NotCreatedMapLoad);
        Assert.Equal([poison, poison], program.Insns[..2]);
    }

    [Fact]
    public void A_program_with_callx_gets_the_static_functions_its_data_points_to()
    {
        var call = Link(CallXObject()).Single(p => p.Name == "call");

        // "seven" is appended after the program's 5 instructions; "one" is global, so it is not pulled in and its pointer is null.
        Assert.Equal(7, call.Insns.Length);
        Assert.Equal(7, call.Insns[5].Imm);
        var pointers = Assert.Single(call.FunctionPointers);
        Assert.Equal(".rodata", pointers.Section);
        Assert.Equal([0], pointers.Loads);
        Assert.Equal([(0, 40UL), (8, 0UL)], pointers.Values);
    }

    [Fact]
    public void A_global_function_the_program_calls_has_its_place_in_the_data_too()
    {
        var call = Link(CallXObject(directly: true)).Single(p => p.Name == "call");

        // The program's 6 instructions, then "one", which it calls, then "seven".
        Assert.Equal(10, call.Insns.Length);
        Assert.Equal([(0, 64UL), (8, 48UL)], Assert.Single(call.FunctionPointers).Values);
    }

    [Fact]
    public void A_program_without_callx_reads_the_section_as_it_is()
    {
        var plain = Link(CallXObject()).Single(p => p.Name == "plain");

        Assert.Equal(4, plain.Insns.Length);
        Assert.Empty(plain.FunctionPointers);
    }

    // ---- in the kernel -----------------------------------------------------------

    private sealed class WithoutPerCpuData : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => KernelFeatures.Running.HasMapType(type);
        public bool HasProgramType(BpfProgType type) => KernelFeatures.Running.HasProgramType(type);
        public bool HasHelper(BpfProgType programType, int helperId) => KernelFeatures.Running.HasHelper(programType, helperId);
        public bool HasPerCpuData => false;
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Without_per_CPU_data_only_a_program_that_reaches_it_is_refused()
    {
        var reports = new List<BpfFallback>();
        var options = new BpfLoadOptions { Features = new WithoutPerCpuData(), OnFallback = reports.Add };

        using (var loaded = BpfObject.Load(PerCpuObject("guarded", "pass"), options))
        {
            Assert.Contains(reports, r => r is { Kind: BpfFallbackKind.PerCpuDataNotCreated, Subject: ".percpu" });
            Assert.False(loaded.Maps.ContainsKey(".percpu"));
            Assert.Equal(2u, loaded.Programs["pass"].TestRun(new byte[64]));
            Assert.Contains("per-CPU", Assert.Throws<InvalidOperationException>(() => loaded.Global<int>("counter")).Message);
        }

        var refused = Assert.Throws<BpfFeatureUnsupportedException>(() => BpfObject.Load(PerCpuObject("pass", "read"), options));
        Assert.Equal(("read", "7.3"), (refused.ProgramName, refused.MinimumKernel));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Per_CPU_data_starts_the_same_on_every_CPU_or_the_kernel_is_said_to_lack_it()
    {
        if (!KernelFeatures.Running.HasPerCpuData)
        {
            Assert.Equal("7.3", Assert.Throws<BpfFeatureUnsupportedException>(() => BpfObject.Load(PerCpuObject("read"))).MinimumKernel);
            Assert.True(Environment.OSVersion.Version < new Version(7, 3), "a 7.3 kernel has per-CPU global data");
            return;
        }

        using var loaded = BpfObject.Load(PerCpuObject("read", "guarded"));

        Assert.Equal(7u, loaded.Programs["read"].TestRun(new byte[64]));
        var values = loaded.Maps[".percpu"].AsPerCpu<int, int>();
        Assert.True(values.TryGetValue(0, out var perCpu));
        Assert.All(perCpu, value => Assert.Equal(7, value));
        Assert.Contains("per-CPU", Assert.Throws<InvalidOperationException>(() => loaded.Global<int>("counter")).Message);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_pointer_in_rodata_is_called_or_the_kernel_is_said_to_lack_callx()
    {
        BpfObject loaded;
        try
        {
            loaded = BpfObject.Load(CallXObject());
        }
        catch (BpfFeatureUnsupportedException missing)
        {
            Assert.Equal(("call", "7.4"), (missing.ProgramName, missing.MinimumKernel));
            Assert.True(Environment.OSVersion.Version < new Version(7, 4), "a 7.4 kernel has callx");
            return;
        }

        using (loaded)
        {
            Assert.Equal(7u, loaded.Programs["call"].TestRun(new byte[64]));
            Assert.Equal(2u, loaded.Programs["plain"].TestRun(new byte[64]));
        }
    }
}
