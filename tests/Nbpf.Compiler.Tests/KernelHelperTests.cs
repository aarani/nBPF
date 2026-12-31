using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Nbpf.Compiler.Backend;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Object;
using Nbpf.Core;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Kernel;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>Helpers that take memory and kernel objects, called through their generated stubs.</summary>
public class KernelHelperTests
{
    [DllImport("libc", EntryPoint = "prctl")]
    private static extern int PrctlSetName(int option, string name, ulong a3, ulong a4, ulong a5);

    private static BpfObject Load()
    {
        Assert.Equal(0, PrctlSetName(15, "nbpf-helpers", 0, 0, 0)); // PR_SET_NAME
        var name = new byte[16];
        "nbpf-helpers"u8.CopyTo(name);
        return BpfObject.Load(
            ObjectWriterTests.WriteObject("TypedHelpers"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64(name, 0), ["ExpectedHigh"] = BitConverter.ToInt64(name, 8) } });
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_buffer_is_passed_with_its_size_and_a_value_is_written_back()
    {
        using var obj = Load();
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Rewrite"].TestRun(new byte[64]);

        Assert.Equal(0x1122334455667788ul, seen[0u]);
        Assert.Equal(65536ul, seen[1u]);
    }

    [KernelFact(ProgType = BpfProgType.Tracepoint, Tracefs = true)]
    public void The_path_a_system_call_is_given_is_read_from_user_memory()
    {
        const string Path = "/tmp/nbpf-helpers-file";
        File.WriteAllText(Path, "x");
        using var obj = Load();
        using var link = obj.Programs["OnOpen"].AttachTracepoint();

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        ProbeRuns.Count(
            () => File.OpenHandle(Path).Dispose(),
            ProbeCount.Ran(obj.Programs["OnOpen"], "the open seen", () => seen[2u] != 0));

        var path = obj.Maps["paths"].AsTyped<uint, PathBytes>()[0u];
        var bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<PathBytes>(ref path));
        Assert.Equal(Path, Encoding.UTF8.GetString(bytes[..bytes.IndexOf((byte)0)]));
        Assert.Equal((ulong)Path.Length + 1, seen[2u]);
        Assert.Equal(1ul, seen[3u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_callback_is_run_for_each_element_of_a_map()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TypedCallbacks"));
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Run"].TestRun(new byte[64]);

        Assert.Equal(2ul, seen[2u]);
        Assert.Equal(303ul, seen[3u]);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls)]
    public void A_socket_is_looked_up_read_and_released()
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        var port = ((IPEndPoint)listener.LocalEndPoint!).Port;
        using var obj = BpfObject.Load(
            ObjectWriterTests.WriteObject("TypedSockets"),
            new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ListenPort"] = port } });
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Find"].TestRun(new byte[64]);

        Assert.Equal((ulong)port, seen[0u]);
        Assert.Equal(10ul, seen[1u]); // BPF_TCP_LISTEN
        Assert.Equal(1ul, seen[2u]);
    }

    [DllImport("libc", EntryPoint = "getpgid")]
    private static extern int GetProcessGroup(int process);

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "5.10")]
    public void A_sleepable_program_copies_from_user_memory()
    {
        var memory = Marshal.AllocHGlobal(8);
        try
        {
            Assert.Equal(0, PrctlSetName(15, "nbpf-sleeps", 0, 0, 0)); // PR_SET_NAME
            Marshal.WriteInt64(memory, 0x0123456789ABCDEF);
            var fixture = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "SleepableArm64" : "SleepableX64";
            BpfObject loaded;
            try
            {
                loaded = BpfObject.Load(
                    ObjectWriterTests.WriteObject(fixture),
                    new BpfLoadOptions { Constants = new Dictionary<string, long> { ["ExpectedLow"] = BitConverter.ToInt64("nbpf-sle"u8), ["ExpectedHigh"] = BitConverter.ToInt64("eps\0\0\0\0\0"u8), ["Address"] = memory } });
            }
            catch (BpfVerifierException refused) when (refused.Message.Contains("is not sleepable", StringComparison.Ordinal))
            {
                // Before 7.1, a kernel without function error injection lets no fentry program sleep. It says so only to a program that asks to, which is what is checked here.
                Assert.True(Environment.OSVersion.Version < new Version(7, 1), "from 7.1 a system call needs no error injection to sleep");
                return;
            }

            using var obj = loaded;
            var program = obj.Programs["OnGetpgid"];
            Assert.Equal($"fentry.s/__{(fixture == "SleepableArm64" ? "arm64" : "x64")}_sys_getpgid", program.SectionName);
            using var link = program.AttachTracing();

            // -1 is a failure. 0 is a group like any other: the one the QEMU guest's processes are in.
            Assert.True(GetProcessGroup(0) >= 0);

            Assert.Equal(0x0123456789ABCDEFul, obj.Maps["seen"].AsTyped<uint, ulong>()[0u]);
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.15")]
    public void A_value_is_changed_under_its_lock_and_its_timer_fires()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TypedTimers"));
        var states = obj.Maps["states"].AsTyped<uint, TimerState>();

        obj.Programs["Start"].TestRun(new byte[64]);
        for (var i = 0; i < 100 && states[0u].Fired == 0; i++)
            Thread.Sleep(10);

        Assert.Equal(1ul, states[0u].Runs);
        Assert.Equal(1ul, states[0u].Fired);
    }

    internal static byte[] NewerKernel(string name = "NewerKernel")
    {
        var diagnostics = new DiagnosticBag();
        using var assemblies = new AssemblySet();
        var assembly = assemblies.Open(typeof(Nbpf.Compiler.NegativeFixtures.NewerKernel).Assembly.Location);
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { TargetKernel = new KernelVersion(6, 8) }).BuildModule();
        var bytes = ObjectWriter.Write(BackendCompiler.Compile(module, diagnostics), model, diagnostics);
        Assert.Empty(diagnostics);
        return bytes!;
    }

    [Fact]
    public void Helpers_newer_than_the_default_target_compile_for_a_newer_one() => Assert.NotEmpty(NewerKernel());

    [Fact]
    public void The_compiler_knows_every_register_of_the_shipped_stubs()
    {
        var registers = new[] { typeof(Bpf).Assembly, typeof(Vmlinux).Assembly }.Distinct()
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(method => (method.GetCustomAttribute<HelperStubAttribute>()?.Registers ?? method.GetCustomAttribute<KfuncStubAttribute>()?.Registers ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries))
            .Distinct()
            .ToList();

        Assert.Contains("sR", registers);
        Assert.All(registers, register => Assert.NotNull(HelperStubs.ParseRegister(register)));
    }

    [Fact]
    public void The_size_of_what_DynptrData_returns_is_its_third_argument()
    {
        var elf = ElfReader.Read(NewerKernel("NewerDynptr"));
        var insns = Assert.Single(BpfLinker.Link(elf, new Dictionary<string, int> { ["seen"] = 7, ["records"] = 8 })).Insns;

        // r3 as it is at each call of bpf_dynptr_data (helper 203).
        var sizes = Enumerable.Range(0, insns.Length)
            .Where(i => insns[i].OpCode == (byte)(Isa.JMP | Isa.CALL) && insns[i].Imm == 203)
            .Select(i => insns[..i].Last(insn => (byte)insn.Dst == 3).Imm);

        Assert.Equal([8, 16], sizes);
    }

    [KernelFact(ProgType = BpfProgType.SchedCls, MinKernel = "5.19")]
    public void A_dynptrs_data_is_written_through_the_pointer_it_gives()
    {
        using var obj = BpfObject.Load(NewerKernel("NewerDynptr"));
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        obj.Programs["Run"].TestRun(new byte[64]);

        Assert.Equal(0x1122334455667788ul, seen[0u]);
        Assert.Equal(42ul, seen[1u]);
    }

    [KernelFact(ProgType = BpfProgType.Tracing, MinKernel = "5.17")]
    public void A_loop_runs_its_callback_until_it_says_to_stop()
    {
        var name = new byte[16];
        "nbpf-newer"u8.CopyTo(name);
        Assert.Equal(0, PrctlSetName(15, "nbpf-newer", 0, 0, 0)); // PR_SET_NAME
        using var obj = BpfObject.Load(NewerKernel());
        var program = obj.Programs["Run"];
        using var link = program.AttachTracing();

        program.TestRunTracing();

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[2u]);
        Assert.Equal(10ul, seen[0u]);
        Assert.Equal(45ul, seen[1u]);
        Assert.Equal(1ul, seen[3u]);
    }

    [KernelFact(ProgType = BpfProgType.Tracing)]
    public void A_helper_returns_a_kernel_pointer_and_takes_the_context()
    {
        using var obj = Load();
        var program = obj.Programs["OnTest"];
        using var link = program.AttachTracing();

        program.TestRunTracing();

        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        Assert.Equal(1ul, seen[4u]);
        Assert.Equal(1ul, seen[5u]);
        Assert.Equal(1ul, seen[10u]);
        Assert.Equal("(struct ", Encoding.ASCII.GetString(BitConverter.GetBytes(seen[11u])));
        Assert.Equal(6ul, seen[6u]); // "40-2-" and the NUL: a null %s is the empty string
        Assert.Equal(12ul, seen[7u]);
        Assert.Equal(8ul, seen[8u]); // "helpers" and the NUL
        Assert.Equal(1ul, seen[9u]);
    }
}
