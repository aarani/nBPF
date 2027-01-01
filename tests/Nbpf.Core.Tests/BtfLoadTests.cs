using System.Buffers.Binary;
using System.Text;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>An object loaded with its BTF, asked of the kernel (BPF_OBJ_GET_INFO_BY_FD), and loaded without it when the kernel will not have it.</summary>
public class BtfLoadTests
{
    private static readonly byte[] Packet = new byte[64];

    // (6 * 64 + 4) from global_fn, 6 * 1 + 3 from mid(first), and second.
    private static uint Expected(uint second = 2) => 388 + 9 + second;

    private static (uint BtfId, uint Functions, uint Lines) ProgramInfo(BpfProgram program)
    {
        var info = new byte[160];
        BpfSyscall.GetInfo(program.Handle, info);
        return (U32(info, 128), U32(info, 144), U32(info, 148));
    }

    private static (uint BtfId, uint KeyTypeId, uint ValueTypeId) MapInfo(BpfObjectMap map)
    {
        var info = new byte[80];
        BpfSyscall.GetInfo(map.Handle, info);
        return (U32(info, 64), U32(info, 68), U32(info, 72));
    }

    private static uint BtfId(BpfBtfHandle btf)
    {
        // struct bpf_btf_info: the pointer to the BTF, its size, its id.
        var info = new byte[16];
        BpfSyscall.GetInfo(btf, info);
        return U32(info, 12);
    }

    private static uint U32(byte[] bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Programs_and_maps_have_the_objects_btf()
    {
        using var obj = BpfObject.Load(SubprogFixture.Bytes);

        Assert.Null(obj.BtfError);
        var id = BtfId(obj.BtfHandle!);
        Assert.NotEqual(0u, id);

        var program = ProgramInfo(obj.Programs["subprog_calls"]);
        Assert.Equal(id, program.BtfId);
        Assert.Equal(4u, program.Functions);
        Assert.True(program.Lines > 4);

        var counts = MapInfo(obj.Maps["counts"]);
        Assert.Equal(id, counts.BtfId);
        Assert.NotEqual(0u, counts.KeyTypeId);
        Assert.NotEqual(0u, counts.ValueTypeId);

        foreach (var name in new[] { ".rodata", ".data", ".bss" })
        {
            var section = MapInfo(obj.Maps[name]);
            Assert.Equal((id, 0u), (section.BtfId, section.KeyTypeId));
            Assert.NotEqual(0u, section.ValueTypeId);
        }

        // A queue takes no BTF, and is made without it.
        Assert.Equal((0u, 0u, 0u), MapInfo(obj.Maps["pending"]));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void The_program_runs_and_its_globals_are_where_the_btf_says()
    {
        // second is at offset 4 of .rodata, which only the fixed-up BTF says.
        using var obj = BpfObject.Load(SubprogFixture.Bytes, new BpfLoadOptions { Constants = new Dictionary<string, long> { ["second"] = 100 } });

        Assert.Equal(Expected(second: 100), obj.Programs["subprog_calls"].TestRun(Packet));
        Assert.Equal(1u, obj.Global<uint>("first").Value);
        Assert.Equal(100u, obj.Global<uint>("second").Value);
        Assert.Equal(5u, obj.Global<uint>("step").Value);
        Assert.Equal(8ul, obj.Global<ulong>("total").Value);
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void A_kernel_without_the_newer_btf_is_given_the_older_form()
    {
        var reports = new List<BpfFallback>();
        using var obj = BpfObject.Load(SubprogFixture.Bytes, new BpfLoadOptions { Features = new WithoutNewerBtf(), OnFallback = reports.Add });
        Assert.Contains(reports, r => r.Kind == BpfFallbackKind.BtfRewritten);

        Assert.Null(obj.BtfError);
        Assert.Equal(4u, ProgramInfo(obj.Programs["subprog_calls"]).Functions);
        Assert.Equal(Expected(), obj.Programs["subprog_calls"].TestRun(Packet));
    }

    [KernelFeatureFact(ProgType = BpfProgType.Xdp)]
    public void Btf_the_kernel_refuses_is_left_out_and_said_on_the_object()
    {
        var reports = new List<BpfFallback>();
        using var obj = BpfObject.Load(WithABadName(SubprogFixture.Bytes), new BpfLoadOptions { OnFallback = reports.Add });

        Assert.Contains("BPF_BTF_LOAD", Assert.Single(reports, r => r.Kind == BpfFallbackKind.BtfNotLoaded).Message);
        Assert.Null(obj.BtfHandle);
        Assert.Contains("BPF_BTF_LOAD", obj.BtfError);
        Assert.Equal((0u, 0u, 0u), ProgramInfo(obj.Programs["subprog_calls"]));
        Assert.All(obj.Maps.Values, m => Assert.Equal(0u, MapInfo(m).BtfId));
        // The loader still reads the object's own BTF: maps, globals and calls are as before.
        Assert.Equal(Expected(), obj.Programs["subprog_calls"].TestRun(Packet));
        Assert.Equal(2u, obj.Global<uint>("second").Value);
    }

    /// <summary>
    /// The object with its BTF's name for the function <c>leaf</c> changed to one the kernel refuses (the linker takes names from the ELF symbols). A control
    /// character is refused by every kernel: before 7.4 a name is a C identifier, and from 7.4 any printable characters.
    /// </summary>
    private static byte[] WithABadName(byte[] objectFile)
    {
        var btf = ElfReader.Read(objectFile).FindSection(".BTF")!;
        var at = btf.Data.AsSpan().IndexOf(Encoding.ASCII.GetBytes("\0leaf\0"));
        Assert.True(at >= 0);
        var bytes = (byte[])objectFile.Clone();
        bytes[(int)btf.Offset + at + 2] = 1;
        return bytes;
    }

    private sealed class WithoutNewerBtf : IKernelFeatures
    {
        public bool HasMapType(BpfMapType type) => KernelFeatures.Running.HasMapType(type);
        public bool HasProgramType(BpfProgType type) => KernelFeatures.Running.HasProgramType(type);
        public bool HasHelper(BpfProgType programType, int helperId) => KernelFeatures.Running.HasHelper(programType, helperId);
        public bool HasBtfFeature(BpfBtfFeature feature) => false;
    }
}
