using System.IO.Compression;
using System.Reflection;
using Nbpf.Btf;
using Nbpf.Core.ObjectFile;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The flags, modes and levels the helpers take are enums generated from the kernel's UAPI header (<c>eng/gen-helpers.cs</c>), so no program writes a magic
/// number. Each member names the kernel constant it is (<c>[KernelConstant("BPF_F_INGRESS")]</c>), and the values are checked against a real kernel's BTF.
/// </summary>
public class HelperFlagTests
{
    private static IEnumerable<(Type Type, FieldInfo Field, KernelConstantAttribute Constant)> Members =>
        typeof(Bpf).Assembly.GetTypes().Where(t => t.IsEnum && t.Namespace == "Nbpf.Kernel")
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(f => (Type: t, Field: f, Constant: f.GetCustomAttribute<KernelConstantAttribute>())))
            .Where(m => m.Constant is not null)
            .Select(m => (m.Type, m.Field, m.Constant!));

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent!;
        return directory.FullName;
    }

    [Fact]
    public void The_flags_are_the_values_the_header_defines()
    {
        Assert.Equal(1ul, (ulong)RedirectFlags.Ingress);
        Assert.Equal(8ul, (ulong)RedirectFlags.Broadcast);
        Assert.Equal(16ul, (ulong)RedirectFlags.ExcludeIngress);
        Assert.Equal(0u, (uint)AdjRoomMode.Net);
        Assert.Equal(1u, (uint)AdjRoomMode.Mac);
        Assert.Equal(1ul, (ulong)SkbAdjustRoomFlags.FixedGso);
        Assert.True(typeof(RedirectFlags).IsDefined(typeof(FlagsAttribute), false));
        Assert.False(typeof(AdjRoomMode).IsDefined(typeof(FlagsAttribute), false));
    }

    [Fact]
    public void What_a_program_returns_is_the_kernels_own_values_including_the_negative_one()
    {
        Assert.Equal([-1, 0, 1, 2, 3, 4, 5, 6, 7, 8],
            new[] { TcAction.Unspec, TcAction.Ok, TcAction.Reclassify, TcAction.Shot, TcAction.Pipe, TcAction.Stolen, TcAction.Queued, TcAction.Repeat, TcAction.Redirect, TcAction.Trap }.Select(a => (int)a));
        Assert.Equal("TC_ACT_SHOT", typeof(TcAction).GetField(nameof(TcAction.Shot))!.GetCustomAttribute<KernelConstantAttribute>()!.Name);
        Assert.Equal("XDP_REDIRECT", typeof(XdpAction).GetField(nameof(XdpAction.Redirect))!.GetCustomAttribute<KernelConstantAttribute>()!.Name);
    }

    [Fact]
    public void Every_member_has_the_value_the_pinned_kernels_BTF_gives_the_constant()
    {
        var path = Directory.GetFiles(Path.Combine(Root(), "eng", "vmlinux"), "vmlinux-*.btf.gz").Single();
        using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        var types = BtfReader.Read(bytes.ToArray());

        var kernel = new Dictionary<string, ulong>();
        foreach (var type in types.Types)
        {
            if (type is IBtfEnum e)
                foreach (var v in e.Values)
                    kernel.TryAdd(v.Name, unchecked((ulong)(long)v.Value));
            else if (type is IBtfEnum64 e64)
                foreach (var v in e64.Values)
                    kernel.TryAdd(v.Name, v.Value);
        }

        var members = Members.ToList();
        Assert.True(members.Count > 40, $"only {members.Count} generated members");
        var unknown = new List<string>();
        foreach (var (type, field, constant) in members)
        {
            var raw = field.GetRawConstantValue();
            var value = raw is int signed ? unchecked((ulong)(long)signed) : Convert.ToUInt64(raw); // TC_ACT_UNSPEC is -1
            if (!kernel.TryGetValue(constant.Name, out var inKernel))
            {
                // Constants the pinned kernel's BTF does not carry (a macro, or an enum newer than it): not a mismatch.
                unknown.Add(constant.Name);
                continue;
            }

            Assert.True(inKernel == value, $"{type.Name}.{field.Name} is {value} but the kernel's {constant.Name} is {inKernel}");
        }

        Assert.True(unknown.Count < members.Count / 2, $"the kernel's BTF has too few of the constants: not found {string.Join(", ", unknown)}");
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void A_mode_and_flags_arrive_as_the_registers_of_the_helper_call()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "TcFlags", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Equal(2, output.Split('\n').Count(l => l.Contains("call 0x32"))); // skb_adjust_room is helper 50 (0x32)
        // skb_adjust_room(skb, len_diff, mode, flags): the mode is r3 and the flags r4.
        Assert.Contains("r3 = 0x1", output);                    // AdjRoomMode.Mac
        Assert.Matches(@"r1 = 0x1\r?\n\s*\d+: r4 = r1", output);  // SkbAdjustRoomFlags.FixedGso
        Assert.Contains("r1 = 0x80000000 ll", output);          // the undefined bit
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls)]
    public void A_flags_value_the_kernel_does_not_define_reaches_the_helper_and_is_refused_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcFlags"));
        var program = obj.Programs["Reads"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        Assert.Equal(0u, program.TestRun(new byte[64]));

        Assert.Equal(unchecked((ulong)-22L), seen[0u]); // -EINVAL: the flags arrived, and the kernel looked at them
    }
}
