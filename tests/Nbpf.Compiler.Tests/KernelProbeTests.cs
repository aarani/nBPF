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
                Constants = new Dictionary<string, long> { ["ExpectedLow"] = (long)ProbeThread.CommLow, ["ExpectedHigh"] = (long)ProbeThread.CommHigh },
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
        ProbeThread.Run(() =>
        {
            for (var i = 0; i < Calls; i++)
            {
                getpgid(0);
                getsid(0);
            }
        });

        Assert.Equal((ulong)(2 * Calls), counts[0u]);
        Assert.Equal((ulong)(2 * Calls), counts[1u]);
        Assert.Equal((ulong)(1100 * Calls), counts[2u]);
    }

    [KernelFact(ProgType = BpfProgType.Kprobe, MinKernel = "5.15")]
    public void A_kprobe_multi_section_that_names_one_function_has_its_typed_arguments()
    {
        using var obj = Load("MultiProbes", filtered: true);
        using var attachment = new KprobeMultiProgram(obj.Programs["Open"]).Attach();

        ProbeThread.Run(() =>
        {
            for (var i = 0; i < Calls; i++)
                File.OpenHandle("/proc/self/status").Dispose();
        });

        // .NET opens an absolute path with AT_FDCWD, which the program reads as the int it is.
        var opened = obj.Maps["counts"].AsTyped<uint, ulong>()[11u];
        if (OnX64)
            Assert.True(opened >= Calls, $"{opened} opens of {Calls} with dfd == AT_FDCWD");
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
        ProbeThread.Run(() =>
        {
            for (var i = 0; i < Calls; i++)
                one(10);
        });

        Assert.Equal((ulong)Calls, counts[7u]);
        Assert.Equal((ulong)Calls, counts[8u]);
        Assert.Equal((ulong)(10 * Calls), counts[9u]);
        Assert.Equal((ulong)(11 * Calls), counts[10u]);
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
        ProbeThread.Run(() =>
        {
            for (var i = 0; i < Calls; i++)
            {
                foreach (var function in functions)
                    function(10);
            }
        });

        Assert.Equal((ulong)(3 * Calls), counts[3u]);
        Assert.Equal((ulong)(3 * Calls), counts[4u]);
        Assert.Equal((ulong)(30 * Calls), counts[5u]);
        Assert.Equal((ulong)(36 * Calls), counts[6u]);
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
        fire(-3, 0x1234567890, (nint)(&pair), (nint)array, 2);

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
        using var libbpf = BpfObject.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "usdt.bpf.o")));
        var fire = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args");
        var pair = new Pair { First = 1, Second = -2, Third = -5 };
        ulong* array = stackalloc ulong[] { 10, 20, 30, 40 };

        using var attachment = new UsdtProgram(obj.Programs["ReadArgs"]).Attach(
            UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId, cookie: 0xC00C1E);
        using var theirs = libbpf.Programs["read_args"].AttachUsdt(
            UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId, cookie: 0xC00C1E);
        fire(-3, 0x1234567890, (nint)(&pair), (nint)array, 2);

        Assert.Equal(1ul, obj.Global<ulong>("Hits").Value);
        Assert.Equal(libbpf.Global<ulong>("cookie").Value, obj.Global<ulong>("Cookie").Value);
        Assert.Equal(0xC00C1Eul, obj.Global<ulong>("Cookie").Value);
        Assert.Equal(7, obj.Global<int>("Count").Value);

        var arguments = obj.Maps["arguments"].AsTyped<uint, long>();
        var read = obj.Maps["read"].AsTyped<uint, ulong>();
        var expected = libbpf.Global<Longs>("arguments").Value;
        var errors = libbpf.Global<Longs>("errors").Value;
        for (var i = 0; i < 8; i++)
        {
            // libbpf 1.6's header does not read the indexed argument (the sixth): that one is compared with the array instead.
            if (i == 5)
                continue;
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
        fire(-3, 0x1234567890, (nint)(&pair), (nint)array, 2);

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
        fire(5);

        Assert.Equal(2ul, obj.Global<ulong>("Hits").Value);
        Assert.Equal(11, obj.Global<long>("Sum").Value);
        Assert.Equal(11, obj.Global<long>("SumAgain").Value);
    }
}
