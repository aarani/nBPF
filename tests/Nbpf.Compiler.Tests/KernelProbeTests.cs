using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The compiled multi probes, uprobes and USDT programs in the kernel: <c>MultiProbes</c> counts the getpgid and getsid system calls and the
/// calls of usdt-target.so's functions that a named thread makes (ProbeThread), and <c>UsdtProbes</c> reads the arguments of that library's
/// probes, which are compared with what libbpf's <c>usdt.bpf.h</c> reads of the same ones. The programs ask for their attach cookie, so Linux
/// 5.15, the floor of compiled programs. The library is x86_64 only.
/// </summary>
public class KernelProbeTests
{
    private static readonly ProbeThread Probe = new();

    private const int Calls = 5;

    [InlineArray(8)]
    private struct Longs
    {
        private long _first;
    }

    /// <summary>struct pair of usdt-target.c.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Pair
    {
        public long First;
        public short Second;
        public sbyte Third;
    }

    private static bool OnX64 => RuntimeInformation.ProcessArchitecture == Architecture.X64;

    private static string Syscall(string name) => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? $"__arm64_sys_{name}" : $"__x64_sys_{name}";

    [DllImport("libc")]
    private static extern int getpgid(int pid);

    [DllImport("libc")]
    private static extern int getsid(int pid);

    /// <summary>The object loaded, told where <paramref name="filtered"/> to count the calls of <see cref="ProbeThread"/>'s thread only.</summary>
    private static BpfObject Load(string name, bool filtered = false) => BpfObject.Load(
        ObjectWriterTests.WriteObject(name),
        filtered
            ? new BpfLoadOptions
            {
                Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)Probe.CommLow, ["ExpectedHigh"] = (long)Probe.CommHigh },
            }
            : null);

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public void Kprobe_multi_programs_run_at_every_function_given_with_its_cookie()
    {
        using var obj = Load("MultiProbes", filtered: true);
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var entry = new KprobeMultiProgram(obj.Programs["KernelEntry"]);
        var leave = new KprobeMultiProgram(obj.Programs["KernelReturn"]);

        string[] functions = [Syscall("getpgid"), Syscall("getsid")];
        using var entries = entry.Attach(functions, [100, 1000]);
        using var returns = leave.AttachReturn(functions, [1, 1]);
        ProbeRuns.Count(
            () => Probe.Run(() =>
            {
                for (var i = 0; i < Calls; i++)
                {
                    getpgid(0);
                    getsid(0);
                }
            }),
            ProbeCount.Exactly(obj.Programs["KernelEntry"], "entries", () => counts[0u], 2 * Calls),
            ProbeCount.Exactly(obj.Programs["KernelReturn"], "returns", () => counts[1u], 2 * Calls),
            ProbeCount.Exactly(obj.Programs["KernelEntry"], "cookies added up", () => counts[2u], 1100 * Calls, mostPerRun: 1000));
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public void A_kprobe_multi_section_that_names_one_function_has_its_typed_arguments()
    {
        using var obj = Load("MultiProbes", filtered: true);
        using var attachment = new KprobeMultiProgram(obj.Programs["Open"]).Attach();
        if (!OnX64)
            return;

        // .NET opens an absolute path with AT_FDCWD, which the program reads as the int it is.
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        ProbeRuns.Count(
            () => Probe.Run(() =>
            {
                for (var i = 0; i < Calls; i++)
                    File.OpenHandle("/proc/self/status").Dispose();
            }),
            ProbeCount.AtLeast(obj.Programs["Open"], "opens with dfd == AT_FDCWD", () => counts[11u], Calls));
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public void Uprobe_programs_have_the_arguments_and_return_value()
    {
        if (!OnX64)
            return;

        using var obj = Load("MultiProbes", filtered: true);
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        var one = UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one");

        using var enter = new UprobeProgram(obj.Programs["Enter"]).Attach(UsdtTarget.Path, "nbpf_multi_one", processId: Environment.ProcessId);
        using var leave = new UprobeProgram(obj.Programs["Leave"]).AttachReturn(UsdtTarget.Path, "nbpf_multi_one", processId: Environment.ProcessId);
        ProbeRuns.Count(
            () => Probe.Run(() =>
            {
                for (var i = 0; i < Calls; i++)
                    one(10);
            }),
            ProbeCount.Exactly(obj.Programs["Enter"], "entries", () => counts[7u], Calls),
            ProbeCount.Exactly(obj.Programs["Leave"], "returns", () => counts[8u], Calls),
            ProbeCount.Exactly(obj.Programs["Enter"], "arguments added up", () => counts[9u], 10 * Calls, mostPerRun: 10),
            ProbeCount.Exactly(obj.Programs["Leave"], "return values added up", () => counts[10u], 11 * Calls, mostPerRun: 11));
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public void Uprobe_multi_programs_run_at_every_function_that_matches()
    {
        if (!OnX64)
            return;

        using var obj = Load("MultiProbes", filtered: true);
        var counts = obj.Maps["counts"].AsTyped<uint, ulong>();
        UsdtTarget.Unary[] functions =
        [
            UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_one"),
            UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_two"),
            UsdtTarget.Function<UsdtTarget.Unary>("nbpf_multi_three"),
        ];

        using var entries = new UprobeMultiProgram(obj.Programs["UserEntry"]).Attach(UsdtTarget.Path, "nbpf_multi_*", Environment.ProcessId);
        using var returns = new UprobeMultiProgram(obj.Programs["UserReturn"]).AttachReturn(UsdtTarget.Path, "nbpf_multi_*", Environment.ProcessId);
        ProbeRuns.Count(
            () => Probe.Run(() =>
            {
                for (var i = 0; i < Calls; i++)
                {
                    foreach (var function in functions)
                        function(10);
                }
            }),
            ProbeCount.Exactly(obj.Programs["UserEntry"], "entries", () => counts[3u], 3 * Calls),
            ProbeCount.Exactly(obj.Programs["UserReturn"], "returns", () => counts[4u], 3 * Calls),
            ProbeCount.Exactly(obj.Programs["UserEntry"], "arguments added up", () => counts[5u], 30 * Calls, mostPerRun: 10),
            ProbeCount.Exactly(obj.Programs["UserReturn"], "return values added up", () => counts[6u], 36 * Calls, mostPerRun: 13));
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public unsafe void A_uprobe_reads_the_memory_its_pointer_arguments_name()
    {
        if (!OnX64)
            return;

        using var obj = Load("UprobeMemory");
        var fire = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args");
        var pair = new Pair { First = 1, Second = -2, Third = -5 };
        ulong* array = stackalloc ulong[] { 10, 20, 30, 40 };

        using var attachment = new UprobeProgram(obj.Programs["Arguments"]).Attach(UsdtTarget.Path, "nbpf_usdt_args", processId: Environment.ProcessId);
        var (pairAt, arrayAt) = ((nint)(&pair), (nint)array);
        ProbeRuns.Count(
            () => fire(-3, 0x1234567890, pairAt, arrayAt, 2),
            ProbeCount.Ran(obj.Programs["Arguments"], "the arguments read", () => obj.Global<int>("Number").Value == -3));

        Assert.Equal(-3, obj.Global<int>("Number").Value);
        Assert.Equal(-2, obj.Global<short>("Second").Value);
        Assert.Equal(-5, obj.Global<sbyte>("Third").Value);
        Assert.Equal(30ul, obj.Global<ulong>("Element").Value);
        Assert.Equal(0, obj.Global<int>("Failures").Value);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public unsafe void A_USDT_program_reads_what_libbpfs_reads_and_the_indexed_argument_too()
    {
        if (!OnX64)
            return;

        using var obj = Load("UsdtProbes");
        // The fixture built against libbpf 1.7's header, which reads the indexed argument (the sixth) as well.
        using var libbpf = BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "usdt-1.7.bpf.o")));
        var fire = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args");
        var pair = new Pair { First = 1, Second = -2, Third = -5 };
        ulong* array = stackalloc ulong[] { 10, 20, 30, 40 };

        using var attachment = new UsdtProgram(obj.Programs["ReadArgs"]).Attach(
            UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId, cookie: 0xC00C1E);
        using var theirs = libbpf.Programs["read_args"].AttachUsdt(
            UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId, cookie: 0xC00C1E);
        var (pairAt, arrayAt) = ((nint)(&pair), (nint)array);
        ProbeRuns.Count(
            () => fire(-3, 0x1234567890, pairAt, arrayAt, 2),
            ProbeCount.Exactly(obj.Programs["ReadArgs"], "hits", () => obj.Global<ulong>("Hits").Value, 1),
            ProbeCount.Exactly(libbpf.Programs["read_args"], "libbpf's hits", () => libbpf.Global<ulong>("hits").Value, 1));
        Assert.Equal(libbpf.Global<ulong>("cookie").Value, obj.Global<ulong>("Cookie").Value);
        Assert.Equal(0xC00C1Eul, obj.Global<ulong>("Cookie").Value);
        Assert.Equal(7, obj.Global<int>("Count").Value);

        var arguments = obj.Maps["arguments"].AsTyped<uint, long>();
        var read = obj.Maps["read"].AsTyped<uint, ulong>();
        var expected = libbpf.Global<Longs>("arguments").Value;
        var errors = libbpf.Global<Longs>("errors").Value;
        for (var i = 0; i < 8; i++)
        {
            Assert.Equal(errors[i] == 0 ? 1ul : 0ul, read[(uint)i]);
            Assert.Equal(expected[i], arguments[(uint)i]);
        }

        Assert.Equal(1ul, read[5u]);
        Assert.Equal(30, arguments[5u]);
        Assert.Equal(0ul, read[7u]);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public unsafe void A_USDT_programs_parameters_are_the_probes_arguments()
    {
        if (!OnX64)
            return;

        using var obj = Load("UsdtProbes");
        var fire = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args");
        var pair = new Pair { First = 1, Second = -2, Third = -5 };
        ulong* array = stackalloc ulong[] { 10, 20, 30, 40 };

        using var attachment = new UsdtProgram(obj.Programs["Typed"]).Attach(UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId);
        var (pairAt, arrayAt) = ((nint)(&pair), (nint)array);
        ProbeRuns.Count(
            () => fire(-3, 0x1234567890, pairAt, arrayAt, 2),
            ProbeCount.Ran(obj.Programs["Typed"], "the arguments read", () => obj.Global<int>("Number").Value == -3));

        Assert.Equal(-3, obj.Global<int>("Number").Value);
        Assert.Equal(0x1234567890ul, obj.Global<ulong>("Value").Value);
        Assert.Equal(42, obj.Global<int>("Constant").Value);
        Assert.Equal(-2, obj.Global<short>("Second").Value);
        Assert.Equal(-5, obj.Global<sbyte>("Third").Value);
        Assert.Equal(30ul, obj.Global<ulong>("Element").Value);
        Assert.Equal(-7, obj.Global<int>("Negative").Value);
        Assert.Equal(0ul, obj.Global<ulong>("Beyond").Value);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public void A_probe_at_two_places_is_read_at_each()
    {
        if (!OnX64)
            return;

        using var obj = Load("UsdtProbes");
        var fire = UsdtTarget.Function<UsdtTarget.Twice>("nbpf_usdt_twice");

        using var attachment = new UsdtProgram(obj.Programs["SumTwice"]).Attach(UsdtTarget.Path, "nbpf", "twice", processId: Environment.ProcessId);
        // A run at each of the two places, which adds 5 at one and 6 at the other.
        var program = obj.Programs["SumTwice"];
        ProbeRuns.Count(
            () => fire(5),
            ProbeCount.Exactly(program, "hits", () => obj.Global<ulong>("Hits").Value, 2),
            ProbeCount.Exactly(program, "sum", () => (ulong)obj.Global<long>("Sum").Value, 11, mostPerRun: 6),
            ProbeCount.Exactly(program, "sum again", () => (ulong)obj.Global<long>("SumAgain").Value, 11, mostPerRun: 6));
    }
}
