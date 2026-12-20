using System.IO.Compression;
using System.Reflection;
using Nbpf.Btf;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The fields of a program's context (<c>SkBuffContext.Len</c> and the rest) are generated from the kernel's UAPI header by
/// <c>eng/gen-helpers.cs</c>. A context is read at fixed offsets that every kernel honors, so the offsets are checked here against a real
/// kernel's BTF, and the loads against a real kernel's answers.
/// </summary>
public class ContextFieldTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent!;
        return directory.FullName;
    }

    private static string Pascal(string name) => string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static IEnumerable<(string Name, ContextFieldAttribute Field)> Fields =>
        typeof(SkBuffContext).GetProperties()
            .Select(p => (p.Name, Field: p.GetCustomAttribute<ContextFieldAttribute>()))
            .Where(f => f.Field is not null)
            .Select(f => (f.Name, f.Field!));

    [Fact]
    public void Every_generated_field_is_at_the_offset_and_size_the_pinned_kernels_BTF_has_for_it()
    {
        var path = Directory.GetFiles(Path.Combine(Root(), "eng", "vmlinux"), "vmlinux-*.btf.gz").Single();
        using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        var types = BtfReader.Read(bytes.ToArray());
        var skb = types.Types.OfType<IBtfStruct>().Single(t => t.Name == "__sk_buff");
        Assert.Equal(192, skb.SizeBytes);

        var fields = Fields.ToList();
        Assert.True(fields.Count >= 20);
        foreach (var (name, field) in fields)
        {
            var member = skb.Members.Single(m => Pascal(m.Name) == name);
            Assert.Equal((uint)field.Offset * 8, member.BitOffset);
            Assert.Equal(field.Size, SizeOf(member.Type));
        }

        // What is not a property is what is not generated yet: the packet's own fields, the arrays and the pointers.
        var named = fields.Select(f => f.Name).ToHashSet();
        Assert.DoesNotContain("Data", named);
        Assert.DoesNotContain("Cb", named);
    }

    private static int SizeOf(IBtfType type) => type switch
    {
        IBtfTypedef typedef => SizeOf(typedef.Target!),
        IBtfInt integer => integer.SizeBytes,
        _ => throw new NotSupportedException($"{type.Kind}"),
    };

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void A_field_is_one_load_at_its_offset_from_the_context()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "TcFields", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("(u32 *)(r6 + 0x0)", output);   // len
        Assert.Contains("(u32 *)(r6 + 0x10)", output);  // protocol, offset 16
        Assert.Contains("(u32 *)(r6 + 0x28)", output);  // ifindex, offset 40
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls)]
    public void The_kernel_gives_the_length_and_the_protocol_of_the_frame_it_is_run_on()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcFields"));
        var program = obj.Programs["Reads"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        var frame = new byte[90];
        frame[12] = 0x86; // EtherType 0x86DD, IPv6
        frame[13] = 0xDD;
        Assert.Equal(0u, program.TestRun(frame));

        Assert.Equal((ulong)frame.Length, seen[0u]);
        Assert.Equal(0xDD86ul, seen[1u]); // __be16 in the context's 32-bit field: the two bytes as the frame has them, read little-endian
        Assert.True(seen[2u] > 0, "the frame is run on a device, whose index is not 0");
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls)]
    public void A_helper_that_takes_the_context_and_one_that_fills_a_stack_buffer_work_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcHelpers"));
        var program = obj.Programs["Reads"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        var frame = new byte[90];
        frame[0] = 0xAB;
        frame[12] = 0x86;
        frame[13] = 0xDD;
        Assert.Equal(0u, program.TestRun(frame));

        Assert.Equal(0xDD86ul, seen[0u]); // the two bytes at 12 and 13 as a ushort, little-endian
        Assert.Equal(0ul, seen[1u]);      // bpf_skb_pull_data(ctx, 20) answered 0
        Assert.Equal(0xABul, seen[2u]);   // the cursor taken after the pull reads the packet's first byte
    }
}
