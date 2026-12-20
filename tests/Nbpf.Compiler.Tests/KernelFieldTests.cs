using Nbpf.Btf;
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
            Assert.Equal(BtfCoreReloKind.FieldByteOffset, relo.Kind);
            var add = instructions[(int)(relo.InsnByteOffset / 8)];
            Assert.Equal(0x07, add.OpCode); // ALU64 | ADD | K
            Assert.True(types.TryGetType((int)relo.TypeId, out var type));
            var local = Assert.IsAssignableFrom<IBtfStruct>(type);
            Assert.Contains(local.Name, new[] { "task_struct", "sched_entity", "load_weight", "vtime" }); // the structure the member is in, which for a chain is not always the task

            // The access string is the member's index in the local struct, and the add's immediate is its offset there.
            var member = local.Members[int.Parse(relo.AccessString["0:".Length..])];
            Assert.Equal((int)member.BitOffset / 8, add.Imm);
        }

        var task = Assert.IsAssignableFrom<IBtfStruct>(types.Types.Single(t => t is IBtfStruct { Name: "task_struct", Members.Count: > 0 }));
        Assert.Equal(["comm", "group_leader", "pid", "se", "tgid", "vtime"], task.Members.Select(m => m.Name).Order(StringComparer.Ordinal).ToArray());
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
        Assert.All(relos, r => Assert.Equal(0x07, instructions[(int)(r.InsnByteOffset / 8)].OpCode));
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
