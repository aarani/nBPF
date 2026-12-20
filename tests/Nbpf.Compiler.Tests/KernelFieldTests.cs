using Nbpf.Btf;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;
using Nbpf.Core.Insns;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// M10's tracer bullet, on the host: <c>TaskPid</c> reads <c>task_struct.pid</c> and <c>tgid</c> through a
/// <c>KPtr</c>. What the object has to carry is a CO-RE relocation per field read, on the instruction that adds
/// the field's offset, naming a local <c>task_struct</c> in BTF. The loader's resolver then has to turn those into
/// each kernel's real offsets, the same ones it gets from a clang-built twin (<c>core-kernels.bpf.o</c>), which is
/// the oracle here: real clang output resolved against the same real kernels' BTF.
/// </summary>
public class KernelFieldTests
{
    private const string Ubuntu54 = "5.4.0-26-generic", Ubuntu68 = "6.8.0-31-generic";
    private const string Section = "tracepoint/syscalls/sys_enter_getpgid";

    private static readonly Lazy<byte[]> Object = new(() => ObjectWriterTests.WriteObject("TaskPid"));

    private static string Fixtures
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
                directory = directory.Parent!;
            return Path.Combine(directory.FullName, "tests", "Nbpf.Btf.Tests", "Fixtures");
        }
    }

    private static IBtfTypeGraph Kernel(string version) => BtfReader.Read(File.ReadAllBytes(Path.Combine(Fixtures, $"vmlinux-{version}.min.btf")));

    private static (IBtfTypeGraph Types, IReadOnlyList<BtfCoreRelo> Relos, byte[] Code) Read(byte[] bytes, string section)
    {
        var elf = ElfReader.Read(bytes);
        var btf = elf.FindSection(".BTF")!.Data;
        var relos = BtfExtReader.Read(elf.FindSection(".BTF.ext")!.Data, btf).CoreRelos.SelectMany(s => s.Records).ToList();
        return (BtfReader.Read(btf), relos, elf.FindSection(section)?.Data ?? []);
    }

    [Fact]
    public void The_program_is_a_tracepoint_section_that_calls_get_current_task_and_a_probe_read_per_field()
    {
        var (_, _, code) = Read(Object.Value, Section);
        var calls = Instructions(code).Where(i => i.OpCode == 0x85).Select(i => i.Imm).ToList();

        Assert.Contains(35, calls);                              // bpf_get_current_task
        // bpf_probe_read_kernel, one per field actually read (not per embedded structure, whose address is only relocated arithmetic): at least
        // Pid, Tgid, GroupLeader, Pid through it, Tgid, and the weights; the eight Comm elements make it more.
        Assert.True(calls.Count(c => c == 113) >= 8 + 8);
        Assert.DoesNotContain(Instructions(code), i => i.OpCode == 0x61 && i.Offset >= 2000); // no direct load through the task pointer
    }

    [Fact]
    public void Each_field_read_has_a_byte_offset_relocation_on_the_add_that_names_the_default_offset()
    {
        var (types, relos, code) = Read(Object.Value, Section);
        var instructions = Instructions(code).ToList();

        Assert.True(relos.Count > 16, "every read has a relocation, and so does every embedded structure's address");
        foreach (var relo in relos)
        {
            var instruction = instructions[(int)(relo.InsnByteOffset / 8)];
            Assert.True(types.TryGetType((int)relo.TypeId, out var type));
            var local = Assert.IsAssignableFrom<IBtfStruct>(type);
            Assert.Contains(local.Name, new[] { "task_struct", "sched_entity", "load_weight", "vtime", "hlist_node", "mm_struct" }); // the structure the member is in, which for a chain is not always the task

            // The access string is the member's index in the local struct.
            var member = local.Members[int.Parse(relo.AccessString["0:".Length..])];
            if (relo.Kind == BtfCoreReloKind.FieldByteOffset)
            {
                Assert.Equal(0x07, instruction.OpCode); // ALU64 | ADD | K
                var byteOffset = (int)member.BitOffset / 8;
                if (member.BitfieldSize == 0)
                    Assert.Equal(byteOffset, instruction.Imm);
                else
                    Assert.InRange(instruction.Imm, byteOffset - 7, byteOffset); // the aligned unit that holds the field
            }
            else
            {
                // A bit-field's size and shifts: constants the loader replaces, as movs.
                Assert.Equal(0xb7, instruction.OpCode); // ALU64 | MOV | K
                Assert.True(member.BitfieldSize > 0, $"{local.Name}.{member.Name} has a {relo.Kind} relocation but is not a bit-field");
            }
        }

        var task = Assert.IsAssignableFrom<IBtfStruct>(types.Types.Single(t => t is IBtfStruct { Name: "task_struct", Members.Count: > 0 }));
        var names = task.Members.Select(m => m.Name).ToHashSet();
        Assert.All(new[] { "comm", "group_leader", "pid", "se", "tgid", "vtime", "stack", "in_execve", "pid_links" }, n => Assert.Contains(n, names));
        Assert.Equal(task.Members.OrderBy(m => m.BitOffset).Select(m => m.Name), task.Members.Select(m => m.Name)); // in offset order, which is what the access strings index

        // A pointer member points at a struct, as the kernel's does, so a matcher that compares kinds finds the same shape.
        var leader = task.Members.Single(m => m.Name == "group_leader");
        Assert.Equal(BtfKind.Ptr, leader.Type.Kind);
    }

    [Theory]
    [InlineData(Ubuntu54, 2264u, 2268u)]
    [InlineData(Ubuntu68, 2464u, 2468u)]
    public void The_loaders_resolver_gives_each_kernels_real_offsets(string kernel, uint pid, uint tgid)
    {
        var (types, relos, code) = Read(Object.Value, Section);
        var instructions = Instructions(code).ToList();
        var resolver = new CoreReloResolver();
        var target = Kernel(kernel);

        // The minimized kernel BTF holds the members core-kernels.bpf.c touches (pid, tgid, __state), so group_leader is not in it.
        var resolved = relos.Select(r => (Member: Member(types, r), Value: resolver.Resolve(r, types, target)))
            .Where(r => r.Member is "pid" or "tgid").ToList();

        Assert.All(resolved, r => Assert.False(r.Value.Poison));
        Assert.All(resolved.Where(r => r.Member == "pid"), r => Assert.Equal(pid, (uint)r.Value.NewValue));
        Assert.All(resolved.Where(r => r.Member == "tgid"), r => Assert.Equal(tgid, (uint)r.Value.NewValue));
        Assert.Contains(resolved, r => r.Member == "pid");
        Assert.Contains(resolved, r => r.Member == "tgid");
        Assert.All(relos.Where(r => r.Kind == BtfCoreReloKind.FieldByteOffset), r => Assert.Equal(0x07, instructions[(int)(r.InsnByteOffset / 8)].OpCode));
        Assert.True(relos.Count > 16);
    }

    [Theory]
    [InlineData(Ubuntu54)]
    [InlineData(Ubuntu68)]
    public void They_resolve_to_what_clang_built_twin_gets(string kernel)
    {
        var (types, relos, _) = Read(Object.Value, Section);
        var clang = ElfReader.Read(File.ReadAllBytes(Path.Combine(Fixtures, "..", "..", "Nbpf.Elf.Tests", "Fixtures", "core-kernels.bpf.o")));
        var clangBtf = clang.FindSection(".BTF")!.Data;
        var clangTypes = BtfReader.Read(clangBtf);
        var clangRelos = BtfExtReader.Read(clang.FindSection(".BTF.ext")!.Data, clangBtf).CoreRelos.SelectMany(s => s.Records).ToList();
        var resolver = new CoreReloResolver();
        var target = Kernel(kernel);

        ulong Clang(string member) => clangRelos
            .Where(r => r.Kind == BtfCoreReloKind.FieldByteOffset && Member(clangTypes, r) == member && TypeName(clangTypes, r) == "task_struct")
            .Select(r => resolver.Resolve(r, clangTypes, target).NewValue)
            .Distinct().Single();

        foreach (var relo in relos.Where(r => Member(types, r) is "pid" or "tgid"))
            Assert.Equal(Clang(Member(types, relo)), resolver.Resolve(relo, types, target).NewValue);
    }

    [Theory]
    [InlineData(Ubuntu54)]
    [InlineData(Ubuntu68)]
    public void A_bit_field_gets_what_clangs_twin_gets_for_the_byte_offset_size_and_both_shifts(string kernel)
    {
        // The read is in a function of its own, which is in .text: that is where its relocations point.
        var (types, relos, code) = Read(ObjectWriterTests.WriteObject("SkbBits"), ".text");
        var instructions = Instructions(code).ToList();
        var clang = ElfReader.Read(File.ReadAllBytes(Path.Combine(Fixtures, "..", "..", "Nbpf.Elf.Tests", "Fixtures", "core-kernels.bpf.o")));
        var clangBtf = clang.FindSection(".BTF")!.Data;
        var clangTypes = BtfReader.Read(clangBtf);
        var clangRelos = BtfExtReader.Read(clang.FindSection(".BTF.ext")!.Data, clangBtf).CoreRelos.SelectMany(s => s.Records).ToList();
        var resolver = new CoreReloResolver();
        var target = Kernel(kernel);

        var kinds = new[] { BtfCoreReloKind.FieldByteOffset, BtfCoreReloKind.FieldByteSize, BtfCoreReloKind.FieldLShiftU64, BtfCoreReloKind.FieldRShiftU64 };
        Assert.Equal(kinds.Order(), relos.Select(r => r.Kind).Order());
        foreach (var kind in kinds)
        {
            var ours = Assert.Single(relos, r => r.Kind == kind);
            Assert.Equal("pkt_type", Member(types, ours));
            var theirs = clangRelos.Where(r => r.Kind == kind && TypeName(clangTypes, r) == "sk_buff" && Member(clangTypes, r) == "pkt_type")
                .Select(r => resolver.Resolve(r, clangTypes, target).NewValue).Distinct().Single();

            Assert.Equal(theirs, resolver.Resolve(ours, types, target).NewValue);
            Assert.Equal(kind == BtfCoreReloKind.FieldByteOffset ? 0x07 : 0xb7, instructions[(int)(ours.InsnByteOffset / 8)].OpCode);
        }
    }

    [Fact]
    public void A_bit_field_read_returns_exactly_the_bits_whatever_is_around_them()
    {
        // Run the compiled read over memory the test controls, with the field set to each of its eight values and every other bit in the unit set
        // (then clear): the shifts have to leave exactly the field, whichever way the neighbours are.
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith(".SkbBits", StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics).BuildModule();
        Assert.Empty(diagnostics);
        var read = Assert.Single(module.Functions, f => f.Name.EndsWith("PacketType", StringComparison.Ordinal));
        var field = Assert.IsType<KernelFieldRead>(Assert.Single(read.Instructions, i => i.Op == Op.KernelFieldAddr).Aux);
        Assert.Equal(KernelFieldKind.Bits, field.Field.Kind);
        long bitOffset = field.Field.Offset, bitSize = field.Field.Length;
        Assert.Equal(3, bitSize);

        const int Base = 4096; // where the "kernel structure" starts, in the interpreter's memory
        foreach (var neighbours in new[] { 0x00ul, 0xFFul })
        {
            for (ulong value = 0; value < 8; value++)
            {
                var image = new byte[bitOffset / 8 + 16];
                for (var bit = 0L; bit < image.Length * 8; bit++)
                {
                    var set = bit >= bitOffset && bit < bitOffset + bitSize ? ((value >> (int)(bit - bitOffset)) & 1) != 0 : neighbours != 0;
                    if (set)
                        image[bit / 8] |= (byte)(1 << (int)(bit % 8));
                }

                var interpreter = new IrInterpreter();
                interpreter.Poke(Base, image);
                Assert.Equal((long)value, interpreter.Run(read, Base));
            }
        }
    }

    private static string TypeName(IBtfTypeGraph types, BtfCoreRelo relo) =>
        types.TryGetType((int)relo.TypeId, out var type) ? type.Name : "";

    private static string Member(IBtfTypeGraph types, BtfCoreRelo relo)
    {
        types.TryGetType((int)relo.TypeId, out var type);
        return ((IBtfStruct)type!).Members[int.Parse(relo.AccessString["0:".Length..])].Name;
    }

    private static IEnumerable<BpfInsn> Instructions(byte[] code)
    {
        for (var i = 0; i + 8 <= code.Length; i += 8)
        {
            yield return new BpfInsn(code[i], (Reg)(code[i + 1] & 0xF), (Reg)(code[i + 1] >> 4), BitConverter.ToInt16(code, i + 2), BitConverter.ToInt32(code, i + 4));
        }
    }
}
