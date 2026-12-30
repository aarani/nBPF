using System.Runtime.InteropServices;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The third kind of program the compiler writes, a kprobe (<c>[Kprobe]</c>, <c>[Kretprobe]</c>): its context is a <c>struct pt_regs *</c>, read through <c>ctx.Regs()</c> as a
/// kernel pointer whose fields have CO-RE relocations. <c>KprobeOpen</c> probes <c>do_sys_openat2</c>, and counts only the calls of a thread the test has given a name of its own.
/// </summary>
public class KernelKprobeTests
{
    private const int Opens = 5;
    private const uint AtFdCwd = 0xFFFFFF9C;

    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int PrctlSetName(int option, string name, ulong a3, ulong a4, ulong a5);

    private static (long Low, long High) NameThisThread(string name)
    {
        Assert.Equal(0, PrctlSetName(15, name, 0, 0, 0)); // PR_SET_NAME
        var bytes = File.ReadAllBytes("/proc/thread-self/comm").TakeWhile(b => b != (byte)'\n').Take(15).ToArray();
        var padded = new byte[16];
        bytes.CopyTo(padded, 0);
        return (BitConverter.ToInt64(padded, 0), BitConverter.ToInt64(padded, 8));
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void The_programs_are_kprobe_and_kretprobe_sections_that_read_their_registers_with_a_probe_read()
    {
        var (code, output, error) = Run("ir", IlCorpus.FixturesPath, "--type", "KprobeOpen");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("[kprobe, section kprobe/do_sys_openat2]", output);
        Assert.Contains("[kprobe, section kretprobe/do_sys_openat2]", output);
        Assert.Contains("kernel.field", output);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe)]
    public void The_registers_the_probe_is_given_are_the_functions_arguments_and_return_value_in_the_kernel()
    {
        var (low, high) = NameThisThread("nbpf-kprobe");
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("KprobeOpen"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = low, ["ExpectedHigh"] = high } });
        Assert.Equal("kprobe/do_sys_openat2", obj.Programs["Enter"].SectionName);
        Assert.Equal("kretprobe/do_sys_openat2", obj.Programs["Return"].SectionName);

        using var enter = obj.Programs["Enter"].AttachKprobe();
        using var leave = obj.Programs["Return"].AttachKprobe();

        // The arguments and return value are read by Arg0 and ReturnValue, which choose the registers of the architecture by a CO-RE "field exists" relocation. The values are only
        // checked on x86_64, because that is the architecture of the machines that run kprobes here (CI); KprobeRegistersTests resolves the same object for an arm64 kernel's layout.
        var onX64 = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == Architecture.X64;
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        // Every open this thread made reached the function, and came back.
        List<ProbeCount> expected =
        [
            ProbeCount.AtLeast(obj.Programs["Enter"], "entries", () => counts[0u], Opens),
            ProbeCount.AtLeast(obj.Programs["Return"], "returns", () => counts[2u], Opens),
        ];
        // The first argument, dfd, is AT_FDCWD for the absolute path .NET opens by.
        if (onX64)
            expected.Add(ProbeCount.AtLeast(obj.Programs["Enter"], $"entries with dfd == AT_FDCWD ({AtFdCwd:X})", () => counts[1u], Opens));

        var opened = new List<long>();
        ProbeRuns.Count(
            () =>
            {
                opened.Clear();
                for (var i = 0; i < Opens; i++)
                {
                    using var handle = File.OpenHandle("/proc/self/status");
                    opened.Add(handle.DangerousGetHandle());
                }
            },
            [.. expected]);

        if (!onX64)
            return;

        // The return register held the descriptor, each of which the kretprobe saw.
        var fds = obj.Maps["fds"].AsTyped<uint, ulong>();
        Assert.All(opened, fd => Assert.True(fds.TryGetValue((uint)fd, out _), $"the kretprobe did not see descriptor {fd}"));
    }
}
